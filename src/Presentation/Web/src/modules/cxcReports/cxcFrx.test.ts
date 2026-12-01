import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import MockAdapter from 'axios-mock-adapter'
import { api } from '@/lib/http'
import type { CxcBalanceReport, CxcCollectionsReport, CxcCustomerDirectoryReport, CxcInvoiceRecordsReport } from './cxcReportsApi'
import { getCxcCollectionDetails, getCxcSummary, type CxcCollectionDetailsReport, type CxcCustomerProfile } from './cxcFrxApi'
import {
  agingBucketSets, agingTable, balanceLetters, bucketIndex, collectionDetailTable, collectionSellerTable, collectionsBySellerTable, customerLabels,
  frxCsv, overdueCustomersTable, periodLabel, recordsByCustomerTable,
} from './cxcFrxFormats'
import { cxcFilterError, cxcQuery, defaultCxcFilters } from './cxcReportFilters'
import { balanceFormatCatalog } from './cxcFrxRun'

const aging = { upTo30: 0, days31To45: 0, days46To60: 0, days61To90: 0, days91To120: 0, over120: 0 }
const doc = (document: string, days: number, balance: number, extra: Partial<CxcBalanceReport['customers'][number]['documents'][number]> = {}) => ({
  document, date: '2026-06-01T00:00:00', dueDate: '2026-07-01T00:00:00', reference: `R${document}`, ncf: '', recordType: 2, recordTypeDescription: 'Venta',
  days, total: balance, balance, futureCheck: 0, overdue: true, ...extra,
})
const customer = (customerId: number, sellerId: number, sellerName: string, documents: ReturnType<typeof doc>[]) => ({
  customerId, name: `CLIENTE ${customerId}`, phone: '809', cellphone: '', address: 'Calle 1', rnc: '1-01', sellerName, routeName: 'RUTA 1',
  lastPaymentNumber: '', lastPaymentDate: null, lastPaymentAmount: 0, documents, balance: documents.reduce((total, item) => total + item.balance, 0),
  overdue: 0, notOverdue: documents.reduce((total, item) => total + item.balance, 0), aging, sellerId, routeId: 1,
})
const balance: CxcBalanceReport = {
  generatedAt: '2026-07-31T15:00:00Z', asOf: '2026-07-31', currencyAbbreviation: 'RD$', documentCount: 4, balance: 400, overdue: 0, notOverdue: 400, aging,
  customers: [customer(1, 7, 'ANA', [doc('B1', 10, 100), doc('B2', 61, 100)]), customer(2, 7, 'ANA', [doc('B3', 95, 150, { ncf: 'E31' })]), customer(3, 9, 'LUIS', [doc('B4', 31, 50)])],
}
const profile = (customerId: number, customerConditionDays: number): CxcCustomerProfile => ({
  customerId, name: '', reference: '', address: '', phone: '', cellphone: '', fax: '', rnc: '', representative: '', email: '', creditLimit: 1000,
  customerConditionDays, conditionDays: 0, conditionName: '', interestRate: 0, routeSellerId: 0, routeSellerName: '', routeId: 0, routeName: '',
  sellerId: 0, sellerName: '', ncfTypeId: 32, ncfTypeName: '', companyBalance: 0, lastInvoiceDate: null, city: 'SANTIAGO',
})
const detailLine = (collection: string, invoice: string, days: number, amount: number, cancelled = false, sellerId = 5) => ({
  collection, collectionDate: '2026-07-10T00:00:00', reference: '', customerId: 1, customerName: 'A', phone: '', sellerId, sellerName: `V${sellerId}`,
  invoice, invoiceReference: '', invoiceDate: '2026-06-10T00:00:00', days, period: '2026-07', amount, discount: 1, charge: 0, isrRetention: 0,
  itbisRetention: 0, net: amount - 1, commission: 0, collectionTotal: amount, cancelled, currencyAbbreviation: 'RD$',
})
const details: CxcCollectionDetailsReport = {
  generatedAt: '2026-07-31T15:00:00Z', from: '2026-07-01', to: '2026-07-31', collections: 2, activeCollections: 1, amount: 150, discount: 2, charge: 0, net: 148,
  lines: [detailLine('D1', 'B1', 8, 100), detailLine('D1', 'B2', 9, 50), detailLine('D2', 'B3', 200, 70, true)],
}

describe('tramos de antigüedad de los FRX', () => {
  it('asigna cada día a un solo tramo en los tres juegos de tramos', () => {
    expect([30, 31, 45, 46, 120, 121].map((days) => bucketIndex(days, agingBucketSets.standard.limits))).toEqual([0, 1, 1, 2, 4, 5])
    expect([-3, 30, 60, 61, 90, 91].map((days) => bucketIndex(days, agingBucketSets.quarter.limits))).toEqual([0, 0, 1, 2, 2, 3])
    expect([15, 16, 90, 91].map((days) => bucketIndex(days, agingBucketSets.fifteen.limits))).toEqual([0, 1, 4, 5])
  })

  it('resume la antigüedad por vendedor con porcentajes y el total del balance (CXCREPBALANCEFECHA007)', () => {
    const table = agingTable(balance, 'seller', true, 'quarter')
    expect(table.groups[0].rows).toEqual([[7, 'ANA', 100, 0, 100, 150, 350], [9, 'LUIS', 0, 50, 0, 0, 50]])
    expect(table.total).toEqual(['', 'Totales', 100, 50, 100, 150, 400])
    expect(table.percent?.slice(2)).toEqual(['25.00 %', '12.50 %', '25.00 %', '37.50 %', '100 %'])
  })

  it('agrupa clientes por vendedor con subtotales (CXCREPBALANCEFECHA006)', () => {
    const table = agingTable(balance, 'seller', false, 'standard')
    expect(table.groups.map((group) => group.heading)).toEqual(['Vendedor: ANA [7] · 2 clientes', 'Vendedor: LUIS [9] · 1 clientes'])
    expect(table.groups[0].subtotal?.at(-1)).toBe(350)
  })

  it('cada formato del balance cita su FRX legacy', () => {
    expect(balanceFormatCatalog.find((entry) => entry.format === 'aging')!.frx('fifteen')).toBe('CXCREPANTIGUEDA001')
    expect(balanceFormatCatalog.every((entry) => /CXC/.test(entry.frx('standard')))).toBe(true)
  })
})

describe('cartas y resúmenes del balance', () => {
  it('acumula el balance en la carta de cobro y usa la referencia cuando no hay NCF en la relación depositada', () => {
    const [letter] = balanceLetters(balance, 'collection')
    expect(letter.rows.map((row) => row[6])).toEqual([100, 200])
    const deposit = balanceLetters(balance, 'deposit', [profile(1, 0)])
    expect(deposit[0].rows[0][1]).toBe('RB1')
    expect(deposit[1].rows[0][1]).toBe('B3')
    expect(deposit[0].lines[1]).toContain('Ciudad: SANTIAGO')
  })

  it('calcula el monto en atraso con los días indicados más la condición del cliente (CXCREPBALANCEFECHA015)', () => {
    const table = overdueCustomersTable(balance, [profile(1, 30), profile(2, 0), profile(3, 10)], 30)
    expect(table.groups[0].rows.map((row) => [row[0], row[6], row[7]])).toEqual([[1, 100, 'A'], [2, 150, 'A'], [3, 0, 'N']])
  })
})

describe('cobros detallados', () => {
  it('suma el importe sin los anulados por recibo (CXCREPCOBROS010)', () => {
    const table = collectionDetailTable(details)
    expect(table.groups).toHaveLength(2)
    expect(table.groups[0].subtotal?.at(-1)).toBe(148)
    expect(table.groups[1].subtotal?.at(-1)).toBe(0)
    expect(table.groups[1].heading).toContain('N U L O')
  })

  it('usa los tramos 1-8 y 9-15 del vendedor (CXCREPCOBROS014)', () => {
    const table = collectionSellerTable(details)
    expect(table.groups[0].note).toContain('1 a 8 días: 100.00')
    expect(table.groups[0].note).toContain('9 a 15 días: 50.00')
    expect(table.groups[0].subtotal?.at(-1)).toBe(150)
  })

  it('nombra el período del cobro en español', () => {
    expect(periodLabel('2026-07')).toBe('Julio 2026')
  })
})

describe('listados reagrupados', () => {
  it('calcula el subtotal del cobro por vendedor como neto + descuento − cargo (CXCREPCOBROS002)', () => {
    const collections: CxcCollectionsReport = {
      generatedAt: '', from: '2026-07-01', to: '2026-07-31', activeCount: 1, subtotal: 0, discount: 0, isrRetention: 0, itbisRetention: 0, net: 90,
      cash: 0, check: 0, card: 0, transfer: 0,
      lines: [{ document: 'D1', date: '2026-07-01T00:00:00', reference: '', customerId: 1, customerName: 'A', sellerId: 5, sellerName: 'V', currencyAbbreviation: 'RD$',
        paymentMethod: '', subtotal: 100, discount: 10, isrRetention: 0, itbisRetention: 0, net: 90, returnedCheck: false, cancelled: false, paymentNote: 'Efectivo', charge: 2 }],
    }
    expect(collectionsBySellerTable(collections).groups[0].rows[0].slice(5)).toEqual([98, 2, 10, 90])
  })

  it('agrupa registros por cliente con días desde la fecha del registro (CXCREPREGISTROS002)', () => {
    const records: CxcInvoiceRecordsReport = {
      generatedAt: '2026-07-31T10:00:00Z', from: '2026-07-01', to: '2026-07-31', activeCount: 1, exempt: 0, taxed: 85, itbis: 15, total: 100,
      lines: [{ document: 'B1', date: '2026-07-01T00:00:00', reference: '', ncf: 'E32', customerId: 1, customerName: 'A', recordTypeDescription: 'Venta',
        exempt: 0, taxed: 85, itbis: 15, total: 100, balance: 100, cancelled: false, sellerName: '', currencyAbbreviation: 'RD$', dueDate: null }],
    }
    const table = recordsByCustomerTable(records)
    expect(table.groups[0].rows[0][2]).toBe(30)
    expect(table.groups[0].subtotal?.slice(5)).toEqual([0, 85, 15, 100])
  })

  it('repite la etiqueta por copia, parte el nombre en 26 caracteres y omite anulados (CXCREPETIQUETAS001)', () => {
    const line = { customerId: 31, name: 'FERRETERIA Y MATERIALES DE CONSTRUCCION DEL CIBAO', rnc: '', address: '', phone: '', cellphone: '', email: '', customerType: '',
      city: '', route: '', sector: '', condition: '', sellerName: '', creditLimit: 0, joinedDate: '', priceLevel: 0, ncfTypeId: 0, chargesItbis: true,
      uncollectible: false, cancelled: false, lastInvoiceDate: null, group: '' } satisfies CxcCustomerDirectoryReport['lines'][number]
    const labels = customerLabels([line, { ...line, customerId: 32, cancelled: true }], { name: 'EMPRESA', address: '', phone: '809-555-0000', rnc: '' }, 2)
    expect(labels).toHaveLength(2)
    expect(labels[0]).toMatchObject({ barcode: '31', line1: 'FERRETERIA Y MATERIALES DE', line2: 'CONSTRUCCION DEL CIBAO' })
  })

  it('exporta grupos, subtotales y porcentajes al CSV', () => {
    const csv = frxCsv({ type: 'table', frx: 'X', fileName: 'x.csv', landscape: true, table: agingTable(balance, 'seller', false, 'quarter') })
    expect(csv).toContain('Vendedor: ANA [7] · 2 clientes')
    expect(csv.split('\r\n').at(-1)).toContain('100 %')
  })
})

describe('filtros de los formatos FRX', () => {
  const filters = defaultCxcFilters(new Date(2026, 6, 31))

  it('no envía a la API las opciones de presentación', () => {
    const query = cxcQuery('balance', { ...filters.balance, format: 'overdueCustomers', buckets: 'fifteen', lateDays: '15' })
    expect(query).not.toHaveProperty('buckets'); expect(query).not.toHaveProperty('lateDays'); expect(query).not.toHaveProperty('format')
    expect(cxcQuery('customer-labels', { ...filters['customer-labels'], copies: '3' })).not.toHaveProperty('copies')
    expect(cxcQuery('collections', filters.collections)).not.toHaveProperty('layout')
  })

  it('valida copias, días de atraso, cliente del historial y rangos', () => {
    expect(cxcFilterError('customer-labels', { ...filters['customer-labels'], copies: '0' })).toMatch(/copias/)
    expect(cxcFilterError('balance', { ...filters.balance, format: 'overdueCustomers', lateDays: '-1' })).toMatch(/atraso/)
    expect(cxcFilterError('customer-history', filters['customer-history'])).toBe('Selecciona el cliente.')
    expect(cxcFilterError('collection-details', { ...filters['collection-details'], from: '2025-01-01' })).toMatch(/366/)
    expect(cxcFilterError('cxc-summary', filters['cxc-summary'])).toBeNull()
  })
})

describe('contratos de los formatos FRX', () => {
  let mock: MockAdapter
  beforeEach(() => { mock = new MockAdapter(api) })
  afterEach(() => mock.restore())

  it('consulta los cobros detallados y valida la respuesta', async () => {
    mock.onGet('/api/cxc/reports/collection-details').reply(200, details)
    await expect(getCxcCollectionDetails({ from: '2026-07-01', to: '2026-07-31' })).resolves.toMatchObject({ collections: 2 })
  })

  it('rechaza un resumen sin balance final', async () => {
    mock.onGet('/api/cxc/reports/summary').reply(200, { generatedAt: '', from: '', to: '', currencyAbbreviation: '', opening: 0, difference: 0, lines: [] })
    await expect(getCxcSummary({ from: '2026-07-01', to: '2026-07-31' })).rejects.toThrow()
  })
})
