import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import MockAdapter from 'axios-mock-adapter'
import { api } from '@/lib/http'
import type { Sesion } from '@/Views/usuarios/tipos'
import { canVisit, routeAccess } from '@/modules/security/access'
import { centsText, lineTotals, toUpdateRequest, validateJournalEdit, type JournalEditInput } from './journalOperations'
import { accountFormError, entryTypeFormError, groupPeriods, monthActions, type PeriodMonth } from './accountingMaintenanceApi'
import { getWholeJournal, ledgerFilterError, ledgerFilterFromParams, ledgerFilterToParams } from './ledgerReportsApi'
import { formatCell, periodError, sequenceFormError, toPeriod } from './fiscalApi'

const edit = (patch: Partial<JournalEditInput> = {}): JournalEditInput => ({
  date: '2026-07-01', reference: 'R1', concept: 'Ajuste', concept2: '', concept3: '', ncf: '',
  lines: [{ account: '1101', debit: '10.50', credit: '' }, { account: '2101', debit: '', credit: '10.5' }], ...patch,
})

describe('626 modificar asiento', () => {
  it('suma en centavos y exige un solo lado por renglón', () => {
    expect(lineTotals(edit().lines)).toEqual({ debits: 1050n, credits: 1050n, invalid: false })
    expect(validateJournalEdit(edit())).toBeNull()
    expect(validateJournalEdit(edit({ lines: [{ account: '1101', debit: '5', credit: '5' }] }))).toMatch(/no ambos/)
    expect(validateJournalEdit(edit({ lines: [{ account: '1101', debit: '5.001', credit: '' }, { account: '2', debit: '', credit: '5.001' }] }))).toMatch(/dos decimales/)
    expect(validateJournalEdit(edit({ concept: ' ' }))).toMatch(/concepto/)
    expect(centsText(123456789n)).toBe('1,234,567.89')
  })
  it('envía las líneas con orden consecutivo y sin tipo ni número', () => {
    const request = toUpdateRequest(edit())
    expect(request.lineas.map((line) => line.orden)).toEqual([1, 2])
    expect(request).not.toHaveProperty('tipoEntrada')
    expect(request.fecha).toBe('2026-07-01T00:00:00')
  })
})

describe('600/601/602 mantenimiento', () => {
  it('valida código, cuenta control y saldos iniciales', () => {
    const form = { code: '111.01.09', description: 'Caja', parentCode: '111.01', type: 2 as const, nature: 1 as const, initialDebits: '', initialCredits: '' }
    expect(accountFormError(form)).toBeNull()
    expect(accountFormError({ ...form, parentCode: '112' })).toMatch(/comenzar/)
    expect(accountFormError({ ...form, code: 'A1' })).toMatch(/dígitos/)
    expect(accountFormError({ ...form, initialDebits: '1.234' })).toMatch(/decimales/)
    expect(entryTypeFormError({ code: 'E', description: 'x', allowEdit: true, order: '0' })).toMatch(/dos letras/)
  })
  it('agrupa períodos y propone cerrar en orden y reabrir el último', () => {
    const month = (order: number, status: number): PeriodMonth => ({ number: 4, order, description: `M${order}`, startDate: '', endDate: '', status })
    const months = [month(2, 1), month(1, 1), month(3, 0), month(4, 0)]
    const [group] = groupPeriods(months)
    expect(group.months.map((item) => item.order)).toEqual([1, 2, 3, 4])
    const actions = monthActions(group.months)
    expect(actions.nextToClose?.order).toBe(3)
    expect(actions.lastClosed?.order).toBe(2)
    expect(monthActions([month(1, 0), month(2, 1)]).nextToClose?.order).toBe(1)
  })
})

describe('652/653/655/654 reportes', () => {
  let mock: MockAdapter
  beforeEach(() => { mock = new MockAdapter(api) })
  afterEach(() => mock.restore())

  it('conserva filtros en la URL de impresión', () => {
    const filter = { from: '2026-01-01', to: '2026-06-30', accountFrom: '1', accountTo: '2', level: 3, includeZero: true, summary: true }
    expect(ledgerFilterFromParams(ledgerFilterToParams(filter), { from: '', to: '' })).toEqual(filter)
    expect(ledgerFilterError({ from: '2026-02-01', to: '2026-01-01' })).toMatch(/posterior/)
    expect(ledgerFilterError({ from: '2026-01-01', to: '2026-01-31', accountFrom: '5', accountTo: '1' })).toMatch(/mayor/)
  })
  it('recorre todas las páginas del diario sin tope de 50 y detecta cambios', async () => {
    const page = (number: number, total = 150) => ({ generatedAt: '2026-07-01T00:00:00Z', from: '2026-06-01', to: '2026-06-30', documents: [],
      page: number, pageSize: 100, totalItems: total, totalPages: 2, totalDebits: 10, totalCredits: 10 })
    mock.onGet('/api/accounting/reports/journal-pages', { params: { from: '2026-06-01', to: '2026-06-30', status: 'all', page: 1, pageSize: 100 } }).reply(200, page(1))
    mock.onGet('/api/accounting/reports/journal-pages', { params: { from: '2026-06-01', to: '2026-06-30', status: 'all', page: 2, pageSize: 100 } }).replyOnce(200, page(2))
    const seen: number[] = []
    await expect(getWholeJournal({ from: '2026-06-01', to: '2026-06-30', status: 'all' }, undefined, (_, total) => seen.push(total))).resolves.toMatchObject({ totalItems: 150 })
    expect(seen).toEqual([150, 150])
    mock.onGet('/api/accounting/reports/journal-pages', { params: { from: '2026-06-01', to: '2026-06-30', status: 'all', page: 2, pageSize: 100 } }).replyOnce(200, page(2, 151))
    await expect(getWholeJournal({ from: '2026-06-01', to: '2026-06-30', status: 'all' })).rejects.toThrow(/cambiaron/)
  })
})

describe('fiscal 800/606-608/851', () => {
  it('valida rangos e-CF y períodos AAAAMM', () => {
    const form = { fechaSolicitud: '2026-01-01', numeroSolicitud: '1', numeroAutorizacion: '2', tipoNcf: '31', serie: 'E', inicio: '1', fin: '100', fechaVencimiento: '2027-01-01' }
    expect(sequenceFormError(form)).toBeNull()
    expect(sequenceFormError({ ...form, fin: '0' })).toMatch(/menor/)
    expect(sequenceFormError({ ...form, numeroSolicitud: '12345678901' })).toMatch(/10/)
    expect(sequenceFormError({ ...form, numeroSolicitud: '12345678901' }, true)).toBeNull()
    expect(periodError('2026-13')).toMatch(/mes/)
    expect(toPeriod('2026-06')).toBe('202606')
    expect(formatCell('1900-01-01T00:00:00', { date: true })).toBe('—')
    expect(formatCell('2026-06-03T00:00:00', { date: true })).toBe('03/06/2026')
  })
})

describe('permisos de rutas del grupo', () => {
  const session = (code: number, grant: Partial<Record<'consult' | 'create' | 'modify' | 'cancel' | 'print', boolean>>): Sesion => ({
    employeeCode: 5, username: 'qa', displayName: 'QA', mustChangePassword: false, expiresAt: '2099-01-01T00:00:00Z',
    permissions: [{ code, description: 'QA', consult: true, create: false, modify: false, cancel: false, print: false, ...grant }],
  })
  it('exige imprimir con el código propio en cada reporte nuevo', () => {
    expect(routeAccess('/contabilidad/reportes/balanza/imprimir')).toEqual({ codes: [652], capability: 'print' })
    expect(canVisit(session(652, { print: true }), '/contabilidad/reportes/balanza/imprimir')).toBe(true)
    expect(canVisit(session(652, {}), '/contabilidad/reportes/balanza/imprimir')).toBe(false)
    expect(canVisit(session(651, { print: true }), '/contabilidad/reportes/balanza/imprimir')).toBe(false)
    expect(routeAccess('/NCF/reportes/607/imprimir')).toEqual({ codes: [852], capability: 'print' })
  })
  it('abre /NCF con cualquier código fiscal y /contabilidad con los procesos nuevos', () => {
    expect(canVisit(session(876, {}), '/NCF')).toBe(true)
    expect(canVisit(session(39, {}), '/NCF')).toBe(false)
    expect(canVisit(session(630, {}), '/contabilidad')).toBe(true)
    expect(canVisit(session(652, { print: true }), '/contabilidad')).toBe(true)
  })
})
