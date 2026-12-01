import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import MockAdapter from 'axios-mock-adapter'
import { api } from '@/lib/http'
import { routeAccess } from '@/modules/security/access'
import { getCxcAdvances, getCxcBalance, getCxcMovements, getCxcNotes, searchCxcCustomers, type CxcBalanceReport, type CxcMovementsReport, type CxcAdvancesReport, type CxcReturnedChecksReport } from './cxcReportsApi'
import { cxcFilterError, cxcQuery, defaultCxcFilters, formatDate, toCsv } from './cxcReportFilters'
import { cxcReportCsv } from './cxcReportExport'
import { getCxcCustomerDirectory, getCxcPaymentAgreements, type CxcCustomerDirectoryReport, type CxcPaymentAgreementsReport } from './cxcReportsApi'

const aging = { upTo30: 0, days31To45: 0, days46To60: 0, days61To90: 0, days91To120: 100, over120: 50 }
const balance: CxcBalanceReport = {
  generatedAt: '2026-10-30T15:00:00Z', asOf: '2026-10-30', currencyAbbreviation: 'RD$', documentCount: 2, balance: 150, overdue: 150, notOverdue: 0, aging,
  customers: [{
    customerId: 31, name: 'CLIENTE, PRUEBA', phone: '809', cellphone: '', address: 'Calle 1', rnc: '', sellerName: 'VENDEDOR', routeName: 'RUTA 01',
    lastPaymentNumber: '', lastPaymentDate: null, lastPaymentAmount: 0, balance: 150, overdue: 150, notOverdue: 0, aging,
    documents: [
      { document: 'B1', date: '2026-06-01T00:00:00', dueDate: '2026-07-01T00:00:00', reference: '=CMD()', ncf: 'E31', recordType: 2, recordTypeDescription: 'Venta', days: 151, total: 50, balance: 50, futureCheck: 0, overdue: true },
      { document: 'B2', date: '2026-07-01T00:00:00', dueDate: null, reference: 'R2', ncf: '', recordType: 2, recordTypeDescription: 'Venta', days: 121, total: 120, balance: 100, futureCheck: 0, overdue: true },
    ],
  }],
}

describe('contratos de reportes de cuentas por cobrar', () => {
  let mock: MockAdapter
  beforeEach(() => { mock = new MockAdapter(api) })
  afterEach(() => mock.restore())

  it('consulta el balance a una fecha con los filtros como parámetros', async () => {
    const params = { asOf: '2026-10-30', currency: '1', balance: 'nonzero' }
    mock.onGet('/api/cxc/reports/balance', { params }).reply(200, balance)
    await expect(getCxcBalance(params)).resolves.toEqual(balance)
  })

  it('rechaza una respuesta de movimientos sin balance anterior', async () => {
    mock.onGet('/api/cxc/reports/movements').reply(200, { generatedAt: '', customer: { code: 1, name: 'A', rnc: '', rawStatus: 0 }, lines: [] })
    await expect(getCxcMovements({ customerId: '1', to: '2026-10-30' })).rejects.toMatchObject({ name: 'ErrorContratoApi' })
  })

  it.each([400, 403])('conserva el error %i del servidor', async (status) => {
    mock.onGet('/api/cxc/reports/customers').reply(status, { status, detail: 'Rechazado' })
    await expect(searchCxcCustomers('equi')).rejects.toMatchObject({ status })
  })
})

describe('filtros de reportes de cuentas por cobrar', () => {
  const filters = defaultCxcFilters(new Date(2026, 9, 30))

  it('usa los valores iniciales del legacy', () => {
    expect(filters.balance).toMatchObject({ asOf: '2026-10-30', balance: 'nonzero', currency: '1', format: 'detail' })
    expect(filters['invoice-records']).toMatchObject({ from: '2026-10-01', to: '2026-10-30', status: 'active' })
  })

  it('omite vacíos, el formato y el monto sin operador', () => {
    expect(cxcQuery('balance', { ...filters.balance, customerId: '31' })).toEqual({
      customerId: '31', uncollectible: 'all', currency: '1', includeCxcRecords: 'true', includeSales: 'true',
      includeReturnedChecks: 'true', asOf: '2026-10-30', maturity: 'all', balance: 'nonzero', orderBy: 'name',
    })
    expect(cxcQuery('invoice-records', { ...filters['invoice-records'], amount: '50' })).not.toHaveProperty('amount')
    expect(cxcQuery('invoice-records', { ...filters['invoice-records'], amountOperator: 'greater', amount: '50' })).toMatchObject({ amountOperator: 'greater', amount: '50' })
  })

  it('valida cliente, rangos y tipos de registro antes de consultar', () => {
    expect(cxcFilterError('balance', filters.balance)).toBeNull()
    expect(cxcFilterError('balance', { ...filters.balance, includeCxcRecords: false, includeSales: false, includeReturnedChecks: false })).toMatch(/tipo de registro/)
    expect(cxcFilterError('statement', filters.statement)).toMatch(/cliente/)
    expect(cxcFilterError('movements', { ...filters.movements, customerId: '31', from: '2026-11-01' })).toMatch(/posterior/)
    expect(cxcFilterError('collections', { ...filters.collections, from: '2025-01-01' })).toMatch(/366/)
    expect(cxcFilterError('invoice-records', { ...filters['invoice-records'], amountOperator: 'less', amount: '' })).toMatch(/monto/)
  })

  it('formatea fechas ISO sin desplazar el día por zona horaria', () => {
    expect(formatDate('2026-06-01T00:00:00')).toBe('01/06/2026')
    expect(formatDate(null)).toBe('')
  })

  it('protege la ruta con los códigos legacy de los reportes CxC', () => {
    expect(routeAccess('/cuentas-x-cobrar/reportes').codes).toEqual(expect.arrayContaining([49, 50, 51, 52, 53, 54, 55, 56, 57, 60, 63, 104, 106, 107, 108, 109, 110, 118]))
  })
})

describe('exportación a Excel', () => {
  it('escapa comas, comillas y fórmulas sin alterar montos negativos', () => {
    expect(toCsv(['A', 'B'], [['x,"y"', -12.5], ['=1+1', true]])).toBe('﻿A,B\r\n"x,""y""",-12.5\r\n\'=1+1,Sí')
  })

  it('exporta el detalle del balance con una fila por documento', () => {
    const { fileName, csv } = cxcReportCsv({ kind: 'balance', data: balance, format: 'detail' })
    expect(fileName).toBe('cxc-balance-2026-10-30.csv')
    const lines = csv.split('\r\n')
    expect(lines).toHaveLength(3)
    expect(lines[1]).toBe('31,"CLIENTE, PRUEBA",VENDEDOR,01/06/2026,B1,E31,\'=CMD(),01/07/2026,151,Venta,50,50,Sí')
  })

  it('exporta la antigüedad con una fila por cliente', () => {
    const { csv } = cxcReportCsv({ kind: 'balance', data: balance, format: 'aging' })
    expect(csv.split('\r\n')[1]).toBe('31,"CLIENTE, PRUEBA",0,0,0,0,100,50,150')
  })

  it('incluye el balance anterior al exportar movimientos', () => {
    const movements: CxcMovementsReport = {
      generatedAt: '', customer: { code: 31, name: 'A', rnc: '', rawStatus: 0 }, from: '2026-01-01', to: '2026-10-30', openingBalance: 10,
      totalDebits: 5, totalCredits: 0, totalPending: 5, closingBalance: 15,
      lines: [{ document: 'B1', date: '2026-02-01T00:00:00', typeDescription: 'Venta', paymentMethod: '', reference: '', debit: 5, credit: 0, pending: 5, futureCheck: 0, running: 15 }],
    }
    expect(cxcReportCsv({ kind: 'movements', data: movements }).csv.split('\r\n').slice(1)).toEqual([',,Balance anterior,,,,,,,10', '01/02/2026,B1,Venta,,,5,0,5,0,15'])
  })
})

describe('fase 2: notas, otros ingresos y cheques devueltos', () => {
  const filters = defaultCxcFilters(new Date(2026, 9, 30))
  let mock: MockAdapter
  beforeEach(() => { mock = new MockAdapter(api) })
  afterEach(() => mock.restore())

  it('usa crédito, créditos por devolución y cheques no cancelados sin fecha inicial como el legacy', () => {
    expect(filters.notes).toMatchObject({ noteType: 'credit', includeReturns: true, days: 'all', status: 'all' })
    expect(filters['returned-checks']).toMatchObject({ from: '', to: '2026-10-30', status: 'active' })
    expect(cxcFilterError('returned-checks', filters['returned-checks'])).toBeNull()
    expect(cxcQuery('returned-checks', filters['returned-checks'])).not.toHaveProperty('from')
  })

  it('recorta «A nombre de» y lo omite si queda vacío', () => {
    expect(cxcQuery('other-income', { ...filters['other-income'], name: '  cafe ' })).toMatchObject({ name: 'cafe' })
    expect(cxcQuery('other-income', { ...filters['other-income'], name: '   ' })).not.toHaveProperty('name')
    expect(cxcQuery('other-income', filters['other-income'])).not.toHaveProperty('format')
  })

  it('valida rangos de notas y otros ingresos', () => {
    expect(cxcFilterError('notes', { ...filters.notes, from: '2025-01-01' })).toMatch(/366/)
    expect(cxcFilterError('other-income', { ...filters['other-income'], from: '2026-11-01' })).toMatch(/posterior/)
    expect(cxcFilterError('returned-checks', { ...filters['returned-checks'], from: '2026-11-01' })).toMatch(/posterior/)
  })

  it('rechaza un tipo de nota desconocido en la respuesta', async () => {
    mock.onGet('/api/cxc/reports/notes').reply(200, { generatedAt: '', from: '2026-10-01', to: '2026-10-30', noteType: 'otro', activeCount: 0, taxed: 0, exempt: 0, itbis: 0, total: 0, lines: [] })
    await expect(getCxcNotes({ from: '2026-10-01', to: '2026-10-30' })).rejects.toMatchObject({ name: 'ErrorContratoApi' })
  })

  it('exporta cheques devueltos separando cheque y cargo', () => {
    const data: CxcReturnedChecksReport = {
      generatedAt: '', from: null, to: '2026-10-30', activeCount: 1, checkAmount: 100, charge: 10, total: 110, balance: 0,
      lines: [{ document: 'H1', date: '2025-05-17T00:00:00', checkNumber: '9176', customerId: 20, customerName: 'A', bankName: 'BANCO POPULAR', accountNumber: '733', concept: 'CK. DEV.', checkAmount: 100, charge: 10, total: 110, balance: 0, cancelled: false, currencyAbbreviation: 'RD$' }],
    }
    const { fileName, csv } = cxcReportCsv({ kind: 'returned-checks', data })
    expect(fileName).toBe('cxc-cheques-devueltos-2026-10-30.csv')
    expect(csv.split('\r\n')[1]).toBe('17/05/2025,H1,9176,20,A,BANCO POPULAR,733,CK. DEV.,100,10,110,0,RD$,Activo')
  })
})

describe('fase 3: anticipos, depósitos y cheques futuros', () => {
  const filters = defaultCxcFilters(new Date(2026, 9, 30))
  let mock: MockAdapter
  beforeEach(() => { mock = new MockAdapter(api) })
  afterEach(() => mock.restore())

  it('omite la moneda de depósitos cuando se piden todas y conserva la de anticipos', () => {
    expect(cxcQuery('deposits', filters.deposits)).not.toHaveProperty('currency')
    expect(cxcQuery('advances', { ...filters.advances, onlyWithBalance: true })).toMatchObject({ currency: '1', onlyWithBalance: 'true' })
    expect(cxcQuery('future-checks', filters['future-checks'])).toMatchObject({ dateField: 'registered', state: 'all', status: 'active', orderBy: 'deposit' })
  })

  it('valida el rango de las tres consultas', () => {
    expect(cxcFilterError('advances', { ...filters.advances, from: '2025-01-01' })).toMatch(/366/)
    expect(cxcFilterError('deposits', { ...filters.deposits, to: '' })).toMatch(/fecha/)
    expect(cxcFilterError('future-checks', filters['future-checks'])).toBeNull()
  })

  it('consulta anticipos y valida sus aplicaciones', async () => {
    const data: CxcAdvancesReport = {
      generatedAt: '', from: '2023-01-01', to: '2023-12-31', activeCount: 1, total: 25, applied: 25, balance: 0,
      lines: [{ document: 'J1', date: '2023-08-01T00:00:00', reference: 'EF', customerId: 5, name: 'A', concept: 'ANTICIPO', paymentMethod: 'Efectivo', total: 25, applied: 25, balance: 0, cancelled: false, currencyAbbreviation: 'RD$',
        applications: [{ document: 'T1', date: '2025-02-17T00:00:00', invoiceNumber: 'B8', amount: 25 }] }],
    }
    mock.onGet('/api/cxc/reports/advances').reply(200, data)
    await expect(getCxcAdvances({ from: '2023-01-01', to: '2023-12-31' })).resolves.toEqual(data)
    expect(cxcReportCsv({ kind: 'advances', data }).csv.split('\r\n')[1]).toBe('01/08/2023,J1,EF,5,A,ANTICIPO,Efectivo,RD$,25,25,0,Activo,T1 17/02/2025 B8 25')
  })
})

describe('fase 4: clientes y acuerdos de pago', () => {
  const filters = defaultCxcFilters(new Date(2026, 9, 30))
  const directory: CxcCustomerDirectoryReport = {
    generatedAt: '2026-10-30T15:00:00Z', groupBy: 'city', activeCount: 1, creditLimit: 500,
    lines: [{ customerId: 31, name: 'CLIENTE, PRUEBA', rnc: '', address: 'Calle 1', phone: '809', cellphone: '', email: '',
      customerType: '', city: 'CIUDAD', route: '', sector: '', condition: '', sellerName: '', creditLimit: 500,
      joinedDate: '2026-01-01T00:00:00', priceLevel: 1, ncfTypeId: 31, chargesItbis: true, uncollectible: false,
      cancelled: false, lastInvoiceDate: null, group: 'CIUDAD' }],
  }
  const agreements: CxcPaymentAgreementsReport = {
    generatedAt: '2026-10-30T15:00:00Z', from: '2026-10-01', to: '2026-10-30', activeCount: 1, amount: 100,
    lines: [{ number: 1, customerId: 31, customerName: 'PRUEBA', date: '2026-10-15T00:00:00', note: '=PROMESA',
      shift: 'Mañana', amount: 100, cancelled: false, rawSituation: null }],
  }
  let mock: MockAdapter
  beforeEach(() => { mock = new MockAdapter(api) })
  afterEach(() => mock.restore())

  it('inicia clientes sin rango obligatorio y acuerdos con situación Todos', () => {
    expect(filters['customer-directory']).toMatchObject({ codeFrom: '', codeTo: '', joinedFrom: '', joinedTo: '', status: 'all', itbis: 'all', groupBy: 'none' })
    expect(cxcFilterError('customer-directory', filters['customer-directory'])).toBeNull()
    expect(filters['payment-agreements']).toMatchObject({ from: '2026-10-01', to: '2026-10-30', situation: 'all', status: 'active', orderBy: 'customer' })
  })

  it('valida códigos, ingreso y nombre antes de consultar clientes', () => {
    const value = filters['customer-directory']
    expect(cxcFilterError('customer-directory', { ...value, codeFrom: '0' })).toMatch(/códigos/)
    expect(cxcFilterError('customer-directory', { ...value, codeFrom: '12', codeTo: '3' })).toMatch(/código inicial/)
    expect(cxcFilterError('customer-directory', { ...value, joinedFrom: '2026-11-01', joinedTo: '2026-10-30' })).toMatch(/posterior/)
    expect(cxcFilterError('customer-directory', { ...value, name: 'x'.repeat(101) })).toMatch(/100/)
    expect(cxcQuery('customer-directory', { ...value, name: '   PRUEBA  ', codeFrom: '31' })).toMatchObject({ name: 'PRUEBA', codeFrom: '31' })
    expect(cxcQuery('customer-directory', value)).not.toHaveProperty('currency')
  })

  it('valida el rango de acuerdos y conserva sus filtros', () => {
    const value = filters['payment-agreements']
    expect(cxcFilterError('payment-agreements', { ...value, from: '2025-01-01' })).toMatch(/366/)
    expect(cxcFilterError('payment-agreements', { ...value, from: '2026-11-01' })).toMatch(/posterior/)
    expect(cxcQuery('payment-agreements', { ...value, name: '   ' })).not.toHaveProperty('name')
    expect(cxcQuery('payment-agreements', value)).toMatchObject({ situation: 'all', status: 'active', orderBy: 'customer' })
  })

  it('consulta clientes con sus parámetros y admite catálogos vacíos y última venta ausente', async () => {
    const params = { codeFrom: '31', groupBy: 'city' }
    mock.onGet('/api/cxc/reports/customer-directory', { params }).reply(200, directory)
    await expect(getCxcCustomerDirectory(params)).resolves.toEqual(directory)
    mock.onGet('/api/cxc/reports/customer-directory').reply(200, { ...directory, groupBy: 'unknown' })
    await expect(getCxcCustomerDirectory({})).rejects.toMatchObject({ name: 'ErrorContratoApi' })
  })

  it('preserva situaciones desconocidas y rechaza montos textuales de acuerdos', async () => {
    mock.onGet('/api/cxc/reports/payment-agreements').reply(200, agreements)
    await expect(getCxcPaymentAgreements({ situation: 'all' })).resolves.toEqual(agreements)
    mock.onGet('/api/cxc/reports/payment-agreements').reply(200, { ...agreements, lines: [{ ...agreements.lines[0], rawSituation: 7 }] })
    await expect(getCxcPaymentAgreements({})).resolves.toMatchObject({ lines: [{ rawSituation: 7 }] })
    mock.onGet('/api/cxc/reports/payment-agreements').reply(200, { ...agreements, amount: '100' })
    await expect(getCxcPaymentAgreements({})).rejects.toMatchObject({ name: 'ErrorContratoApi' })
  })

  it('exporta clasificaciones de clientes y situación sin inventar Abierto/Cerrado', () => {
    const clients = cxcReportCsv({ kind: 'customer-directory', data: directory })
    expect(clients.fileName).toBe('cxc-clientes-2026-10-30.csv')
    expect(clients.csv.split('\r\n')[1]).toBe('31,"CLIENTE, PRUEBA",,Calle 1,809,,,,CIUDAD,,,,,500,01/01/2026,1,31,Sí,No,Activo,,CIUDAD')
    const payments = cxcReportCsv({ kind: 'payment-agreements', data: agreements })
    expect(payments.fileName).toBe('cxc-acuerdos-pagos-2026-10-01-2026-10-30.csv')
    expect(payments.csv.split('\r\n')[1]).toBe("1,31,PRUEBA,15/10/2026,'=PROMESA,Mañana,100,Activo,Desconocido")
  })
})
