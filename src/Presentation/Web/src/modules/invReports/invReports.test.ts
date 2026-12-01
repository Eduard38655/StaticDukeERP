import { describe, expect, it } from 'vitest'
import { canVisit, routeAccess } from '@/modules/security/access'
import type { Sesion } from '@/Views/usuarios/tipos'
import { CODE128_PATTERNS, code128Bars, code128Values, code128Widths } from './code128'
import { labelError, labelQuery, labelSheets, type LabelFilters } from './invLabels'
import {
  defaultInvFilters, fieldsFor, formatCell, invFilterError, invQuery, invReportCodes, invReportCsv, invReports,
  type InvFilters, type InvReportKey,
} from './invReportCatalog'
import { invReportSchema, type InvReport } from './invReportsApi'

const today = new Date(2026, 10, 5)
const report = (key: InvReportKey) => invReports.find((item) => item.key === key)!
const filters = (patch: Partial<InvFilters> = {}): InvFilters => ({ ...defaultInvFilters(today), ...patch })
const withFormat = (key: InvReportKey, format: string, patch: Partial<InvFilters> = {}) => {
  const base = filters(patch)
  return { ...base, formats: { ...base.formats, [key]: format } }
}

describe('catálogo de reportes de inventario', () => {
  it('cubre los códigos legacy del menú invrep y cada formato apunta a un FRX', () => {
    expect(invReportCodes).toEqual([19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 33, 36])
    for (const item of invReports) {
      expect(item.formats.length).toBeGreaterThan(0)
      for (const format of item.formats) expect(format.frx).toMatch(/^INVREP[A-Z0-9]+$/)
    }
  })

  it('usa por defecto el mes en curso y el primer formato de cada reporte', () => {
    const value = defaultInvFilters(today)
    expect(value.from).toBe('2026-11-01')
    expect(value.to).toBe('2026-11-05')
    expect(value.asOf).toBe('2026-11-05')
    expect(value.formats.sales).toBe('list')
    expect(value.formats.movements).toBe('summary')
  })

  it('agrega o quita filtros según el formato', () => {
    expect(fieldsFor(report('products'), 'list')).not.toContain('range')
    expect(fieldsFor(report('products'), 'stockVsSold')).toContain('range')
    expect(fieldsFor(report('products'), 'listPrices')).toEqual(['list'])
    expect(fieldsFor(report('salesDetail'), 'topAmount')).toContain('top')
    expect(fieldsFor(report('salesDetail'), 'topAmount')).not.toContain('status')
    expect(fieldsFor(report('salesDetail'), 'lastSales')).toContain('asOf')
    expect(fieldsFor(report('sales'), 'byDay')).not.toContain('status')
  })

  it('valida rangos, fecha de corte, producto del kárdex y lista antes de llamar a la API', () => {
    expect(invFilterError(report('sales'), filters())).toBeNull()
    expect(invFilterError(report('sales'), filters({ from: '2026-11-06' }))).toMatch(/mayor/)
    expect(invFilterError(report('sales'), filters({ from: '2025-01-01', to: '2026-01-02' }))).toMatch(/366/)
    expect(invFilterError(report('sales'), withFormat('sales', 'byMonth', { from: '2022-01-01', to: '2026-11-05' }))).toBeNull()
    expect(invFilterError(report('stockAsOf'), filters({ asOf: '' }))).toMatch(/corte/)
    expect(invFilterError(report('movements'), filters())).toMatch(/producto/)
    expect(invFilterError(report('movements'), filters({ productId: '10', from: '2020-01-01' }))).toBeNull()
    expect(invFilterError(report('movements'), filters({ productId: '10', purchases: false, sales: false, salesReturns: false,
      purchaseReturns: false, adjustmentsIn: false, adjustmentsOut: false }))).toMatch(/tipo/)
    expect(invFilterError(report('products'), withFormat('products', 'listCost'))).toMatch(/lista/)
    expect(invFilterError(report('salesDetail'), withFormat('salesDetail', 'topQuantity', { top: '0' }))).toMatch(/1 y 1000/)
  })

  it('envía sólo los filtros visibles del formato y omite los vacíos', () => {
    const query = invQuery(report('sales'), filters({ customerId: '15', sellerId: '', productId: '99', saleType: 'credit' }))
    expect(query).toEqual({ format: 'list', from: '2026-11-01', to: '2026-11-05', customerId: '15', saleType: 'credit', status: 'all' })
    expect(invQuery(report('products'), withFormat('products', 'listPrices', { listId: '3', departmentId: '2' })))
      .toEqual({ format: 'listPrices', listId: '3' })
    expect(invQuery(report('stockAsOf'), filters({ stockOperator: 'gt', stockValue: '5' })))
      .toMatchObject({ format: 'total', asOf: '2026-11-05', stockOperator: 'gt', stockValue: '5', orderBy: 'description' })
    expect(invQuery(report('movements'), filters({ productId: '7', sales: false })))
      .toMatchObject({ productId: '7', sales: 'false', purchases: 'true', includeServices: 'false' })
    expect(invQuery(report('salesDetail'), withFormat('salesDetail', 'lastSales'))).not.toHaveProperty('to')
  })

  it('formatea celdas según el tipo de columna', () => {
    expect(formatCell({ kind: 'date' }, '2026-09-16T00:00:00')).toBe('16/09/2026')
    expect(formatCell({ kind: 'percent' }, 69.481)).toBe('69.48 %')
    expect(formatCell({ kind: 'text' }, null)).toBe('')
    expect(formatCell({ kind: 'integer' }, 1236)).toMatch(/1.?236/)
  })
})

const sampleReport: InvReport = invReportSchema.parse({
  report: 'sales', format: 'byCustomer', title: 'Listado de ventas por clientes', orientation: 'landscape',
  generatedAt: '2026-11-05T12:00:00Z', criteria: ['Desde 01/09/2026 hasta 30/09/2026'],
  columns: [
    { key: 'document', label: 'Documento', kind: 'text', total: false },
    { key: 'date', label: 'Fecha', kind: 'date', total: false },
    { key: 'total', label: 'Neto', kind: 'amount', total: true },
  ],
  groups: [
    { title: '[1] =CLIENTE', rows: [{ cancelled: false, document: 'A1', date: '2026-09-16T00:00:00', total: 10.5 }],
      totals: { total: 10.5 }, activeCount: 1, cancelledCount: 0, summary: [] },
    { title: '[2] OTRO', rows: [{ cancelled: true, document: 'A2', date: null, total: 4 }], totals: { total: 0 },
      activeCount: 0, cancelledCount: 1, summary: [] },
  ],
  totals: { total: 10.5 }, summary: [{ label: 'Facturas activas', value: 1, kind: 'integer' }],
  rowCount: 2, activeCount: 1, cancelledCount: 1,
})

describe('exportación CSV', () => {
  it('incluye el grupo, las columnas del FRX y el estado, neutralizando fórmulas', () => {
    const { fileName, csv } = invReportCsv(sampleReport)
    expect(fileName).toBe('inventario-sales-byCustomer-2026-11-05.csv')
    const lines = csv.replace('﻿', '').split('\r\n')
    expect(lines[0]).toBe('Grupo,Documento,Fecha,Neto,Estado')
    expect(lines[1]).toBe("[1] =CLIENTE,A1,16/09/2026,10.5,Activo")
    expect(lines[2]).toBe('[2] OTRO,A2,,4,Nulo')
  })
})

describe('Code 128', () => {
  it('tiene patrones de 11 módulos y parada de 13', () => {
    expect(CODE128_PATTERNS).toHaveLength(107)
    CODE128_PATTERNS.slice(0, 106).forEach((pattern) => expect([...pattern].reduce((sum, width) => sum + Number(width), 0)).toBe(11))
    expect([...CODE128_PATTERNS[106]].reduce((sum, width) => sum + Number(width), 0)).toBe(13)
  })

  it('calcula el dígito de control del subconjunto B', () => {
    // Inicio B (104) + 'A' (33) × 1 + 'B' (34) × 2 = 205 → 205 mod 103 = 102.
    expect(code128Values('AB')).toEqual([104, 33, 34, 102])
  })

  it('usa el subconjunto C para números de longitud par', () => {
    // Inicio C (105) + 12 × 1 + 34 × 2 = 185 → 82.
    expect(code128Values('1234')).toEqual([105, 12, 34, 82])
    expect(code128Values('123')[0]).toBe(104)
  })

  it('genera barras con zona silenciosa y descarta texto vacío', () => {
    const widths = code128Widths('AB')
    expect(widths.reduce((sum, width) => sum + width, 0)).toBe(4 * 11 + 13)
    const { bars, modules } = code128Bars('AB')
    expect(modules).toBe(4 * 11 + 13 + 20)
    expect(bars[0]).toEqual({ x: 10, width: 2 })
    expect(code128Bars('   ').modules).toBe(0)
  })
})

describe('etiquetas', () => {
  const base: LabelFilters = { source: 'products', purchaseNumber: '', productId: '', departmentId: '', brandId: '', supplierId: '', search: '', copies: '1', format: 'monarch', price: 'cash' }

  it('exige un filtro de productos o el número de compra', () => {
    expect(labelError(base)).toMatch(/producto/)
    expect(labelError({ ...base, departmentId: '4' })).toBeNull()
    expect(labelError({ ...base, departmentId: '4', copies: '0' })).toMatch(/copias/)
    expect(labelError({ ...base, source: 'purchase' })).toMatch(/compra/)
    expect(labelQuery({ ...base, source: 'purchase', purchaseNumber: ' 10560 ', departmentId: '4' }))
      .toEqual({ format: 'monarch', purchaseNumber: '10560' })
    expect(labelQuery({ ...base, brandId: '9', copies: '3' })).toEqual({ format: 'monarch', brandId: '9', copies: '3' })
  })

  it('expande las copias de cada producto', () => {
    const sheets = labelSheets([
      { productId: 1, description: 'A', reference: '', barcode: '1', cashPrice: 1, creditPrice: 1, unit: 'U', copies: 2 },
      { productId: 2, description: 'B', reference: '', barcode: '2', cashPrice: 1, creditPrice: 1, unit: 'U', copies: 1 },
    ])
    expect(sheets.map((sheet) => sheet.label.productId)).toEqual([1, 1, 2])
  })
})

describe('permisos de rutas', () => {
  const session = (codes: number[]): Sesion => ({
    username: 'qa', employeeCode: 1, name: 'QA', mustChangePassword: false,
    expiresAt: new Date(Date.now() + 60_000).toISOString(),
    permissions: codes.map((code) => ({ code, description: '', consult: true, create: false, modify: false, cancel: false, print: false })),
  } as unknown as Sesion)

  it('abre la página con cualquier código del menú invrep y etiquetas sólo con el 20', () => {
    expect(routeAccess('/inventario/reportes').codes).toContain(21)
    expect(canVisit(session([24]), '/inventario/reportes')).toBe(true)
    expect(canVisit(session([1]), '/inventario/reportes')).toBe(false)
    expect(canVisit(session([20]), '/inventario/reportes/etiquetas')).toBe(true)
    expect(canVisit(session([19]), '/inventario/reportes/etiquetas')).toBe(false)
  })
})
