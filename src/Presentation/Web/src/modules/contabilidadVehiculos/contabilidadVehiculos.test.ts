import { describe, expect, it } from 'vitest'
import { routeAccess } from '@/modules/security/access'
import {
  alertCriterionText, alertFilterError, balanceFilterError, dueText, incomeFilterError, isPostableClass, postingSubmitError, statementParams,
} from './contabilidadVehiculos'
import { alertPageSchema } from './vehicleServiceApi'
import { postingPreviewSchema, type PostingPreview } from './postingApi'

const preview = (overrides: Partial<PostingPreview> = {}): PostingPreview => ({
  class: 'VE', description: 'Ventas', date: '2026-07-25', entryType: 'VE', concept: 'PASE DE VENTAS DEL DIA:25/07/2026', documents: 3,
  lines: [], totalDebits: 1580, totalCredits: 1580, hasInferredRules: true, blockers: [], notes: [], canPost: true, ...overrides,
})

describe('633 pase a contabilidad', () => {
  it('solo ventas, compras, cobros y devoluciones tienen regla de pase', () => {
    expect(['VE', 'cp', ' IG', 'DV'].every(isPostableClass)).toBe(true)
    expect(isPostableClass('CXC')).toBe(false)
  })

  it('exige vista previa sin bloqueos, cuadrada, reglas inferidas aceptadas y confirmación', () => {
    expect(postingSubmitError(null, true, true)).toMatch(/vista previa/)
    expect(postingSubmitError(preview({ blockers: ['La cuenta 51.01 está anulada'] }), true, true)).toMatch(/bloqueos/)
    expect(postingSubmitError(preview({ totalCredits: 1579.99 }), true, true)).toMatch(/no cuadra/)
    expect(postingSubmitError(preview(), false, true)).toMatch(/inferidas/)
    expect(postingSubmitError(preview(), true, false)).toMatch(/Confirme/)
    expect(postingSubmitError(preview(), true, true)).toBeNull()
    expect(postingSubmitError(preview({ hasInferredRules: false }), false, true)).toBeNull()
  })

  it('valida el contrato de la vista previa con etiquetas numéricas', () => {
    const parsed = postingPreviewSchema.parse({
      ...preview(), lines: [{ order: 1, configNumber: 10, accountCode: '111.01.01', accountDescription: null, description: 'Caja', debit: '1580.00', credit: 0, label: 0, evidence: null }],
    })
    expect(parsed.lines[0].debit).toBe(1580)
    expect(parsed.lines[0].accountDescription).toBe('')
    expect(() => postingPreviewSchema.parse({ ...preview(), lines: [{ ...parsed.lines[0], label: 2 }] })).toThrow()
  })
})

describe('estados financieros', () => {
  it('valida rangos y nivel', () => {
    expect(incomeFilterError('2025-01-01', '2025-12-31', 3)).toBeNull()
    expect(incomeFilterError('2025-12-31', '2025-01-01', 3)).toMatch(/posterior/)
    expect(incomeFilterError('2010-01-01', '2025-12-31', 3)).toMatch(/10 años/)
    expect(balanceFilterError('2025-12-31', 0)).toMatch(/nivel/)
    expect(balanceFilterError('', 3)).toMatch(/corte/)
  })

  it('lee los parámetros de impresión con valores por omisión', () => {
    expect(statementParams(new URLSearchParams('level=2&asOf=2025-06-30'), '2026-11-05')).toEqual({ from: '2026-01-01', to: '2026-11-05', asOf: '2025-06-30', level: 2 })
  })

  it('las rutas de impresión exigen imprimir en 652, 653 o 655', () => {
    expect(routeAccess('/contabilidad/reportes/balance-general/imprimir')).toEqual({ codes: [652, 653, 655], capability: 'print' })
    expect(routeAccess('/contabilidad/reportes/estado-resultados/imprimir').capability).toBe('print')
  })
})

describe('permisos revisados', () => {
  it('caja chica usa 72 y /transacciones (pre-facturas) el código abierto 0', () => {
    expect(routeAccess('/caja-chica').codes).toEqual([72])
    expect(routeAccess('/transacciones').codes).toEqual([0])
  })
})

describe('SPEC 15 alertas', () => {
  it('describe el vencimiento y el criterio', () => {
    expect(dueText(0)).toBe('Vence hoy')
    expect(dueText(1)).toBe('Vence en 1 día')
    expect(dueText(-11)).toBe('Vencido hace 11 días')
    expect(alertCriterionText(0)).toMatch(/factura/)
    expect(alertCriterionText(2)).toMatch(/inferido/)
  })

  it('valida filtros y contrato', () => {
    expect(alertFilterError(15, 90, '')).toBeNull()
    expect(alertFilterError(400, 90, '')).toMatch(/anticipación/)
    expect(alertFilterError(15, 800, '')).toMatch(/atraso/)
    const page = alertPageSchema.parse({
      today: '2026-11-05', daysAhead: 15, overdueDays: 90, cycle: null, overdue: 1, upcoming: 0,
      alerts: { items: [{ vehicleId: 1, plate: 'A000001', vehicle: 'COROLLA 2015', customerId: 9, customer: null, phone: '', lastInvoice: 'A1', lastServiceDate: '2026-07-27T00:00:00', nextChangeMileage: '105000.00', dueDate: '2026-10-25T00:00:00', daysRemaining: -11, status: 'Vencido', criterion: 0, criterionDetail: 'x' }], page: 1, pageSize: 20, totalItems: 1, totalPages: 1 },
    })
    expect(page.alerts.items[0].nextChangeMileage).toBe(105000)
    expect(page.alerts.items[0].customer).toBe('')
  })
})
