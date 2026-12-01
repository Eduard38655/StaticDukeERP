import { beforeEach, afterEach, describe, expect, it } from 'vitest'
import MockAdapter from 'axios-mock-adapter'
import { api } from '@/lib/http'
import { getAccountCatalog, getAccountConfigurations, getEntryTypeCatalog, getJournalDetail, getJournalHistory, getFiscalCloses, getCatalogReport, getJournalReport, type JournalHeader } from './accountingReadApi'

const header: JournalHeader = { number: 'AB001', date: '2026-10-23', reference: 'Sintética', type: 'AB', concept: 'Prueba', debits: 5, credits: 5, rawCancellationStatus: 0, rawPostingStatus: 7 }
describe('contratos contables ampliados de solo lectura', () => {
  let mock: MockAdapter
  beforeEach(() => { mock = new MockAdapter(api) })
  afterEach(() => mock.restore())
  it('consulta configuración18 con estados, advertencias y cuentas sin perder ceros', async () => {
    const item = { code: 2, description: 'Prueba', inventoryAccountCode: '001', costAccountCode: '', rawStatus: 9, inventoryAccountDescription: null, costAccountDescription: null, warnings: ['Cuenta ausente'] }
    mock.onGet('/api/accounting/account-configurations', { params: { includeInactive: true } }).reply(200, [item])
    await expect(getAccountConfigurations(true)).resolves.toEqual([item])
    expect(mock.history.post).toHaveLength(0)
  })
  it('rechaza configuración incompleta sin sustituir descripciones o advertencias', async () => {
    mock.onGet('/api/accounting/account-configurations').reply(200, [{ code: 2, description: 'Prueba' }])
    await expect(getAccountConfigurations(false)).rejects.toMatchObject({ name: 'ErrorContratoApi' })
  })
  it.each([403, 409])('conserva error %i de configuración sin recurrir al permiso600', async (status) => {
    mock.onGet('/api/accounting/account-configurations').reply(status, { status, detail: 'Consulta rechazada' })
    await expect(getAccountConfigurations(false)).rejects.toMatchObject({ status })
    expect(mock.history.get.map((request) => request.url)).toEqual(['/api/accounting/account-configurations'])
  })

  it('usa el endpoint propio del catálogo impreso con filtros y no la consulta600', async () => {
    mock.onGet('/api/accounting/reports/catalog', { params: { search: 'caja', includeInactive: true } }).reply(200, [])
    await expect(getCatalogReport('caja', true)).resolves.toEqual([])
    expect(mock.history.get.map((request) => request.url)).toEqual(['/api/accounting/reports/catalog'])
  })
  it('conserva los totales de reporte provistos por API sin usar la suma de cabeceras', async () => {
    const filter = { from: '2026-10-01', to: '2026-10-31', status: 'all' as const }
    mock.onGet('/api/accounting/reports/journal', { params: filter }).reply(200, { generatedAt: '2026-10-23T12:00:00Z', from: filter.from, to: filter.to, documents: [], totalDebits: '123.45', totalCredits: '123.45' })
    await expect(getJournalReport(filter)).resolves.toMatchObject({ totalDebits: 123.45, totalCredits: 123.45, documents: [] })
    expect(mock.history.get[0].params).not.toHaveProperty('page')
  })
  it.each([400, 403, 409])('conserva error %i del reporte sin reintento o fallback de consulta', async (status) => {
    mock.onGet('/api/accounting/reports/journal').reply(status, { status, detail: 'Revisa el rango o tus permisos.' })
    await expect(getJournalReport({ from: '2026-10-01', to: '2026-10-31', status: 'all' })).rejects.toMatchObject({ status })
    expect(mock.history.get).toHaveLength(1)
    expect(mock.history.post).toHaveLength(0)
  })
  it('rechaza un reporte sin totales completos', async () => {
    mock.onGet('/api/accounting/reports/journal').reply(200, { generatedAt: '2026-10-23T12:00:00Z', from: '2026-10-01', to: '2026-10-31', documents: [] })
    await expect(getJournalReport({ from: '2026-10-01', to: '2026-10-31', status: 'all' })).rejects.toMatchObject({ name: 'ErrorContratoApi' })
  })

  it('consulta catálogo completo con búsqueda y estados sin calcular balances', async () => {
    mock.onGet('/api/accounting/catalog', { params: { search: 'caja', includeInactive: true } }).reply(200, [{ code: '1101', description: 'Caja sintética', parentCode: '11', type: '2', nature: 1, group: 1, level: 3, initialDebits: '15.20', initialCredits: '2.00', rawStatus: 8, createdAt: '2026-01-01' }])
    const result = await getAccountCatalog('caja', true)
    expect(result[0]).toMatchObject({ initialDebits: 15.2, initialCredits: 2, rawStatus: 8, parentCode: '11' })
    expect(mock.history.post).toHaveLength(0)
  })
  it('conserva secuencia y campos opcionales del tipo sin generar otro número', async () => {
    mock.onGet('/api/accounting/entry-type-catalog', { params: { includeInactive: false } }).reply(200, [{ code: 'AB', description: 'Prueba', rawStatus: 0, lastSequence: 120, version: null, displayOrder: null }])
    await expect(getEntryTypeCatalog(false)).resolves.toEqual([{ code: 'AB', description: 'Prueba', rawStatus: 0, lastSequence: 120, version: null, displayOrder: null }])
  })
  it('transmite paginación por cabeceras y todos los filtros', async () => {
    const filter = { from: '2026-10-01', to: '2026-10-31', number: '001', reference: 'R', type: 'AB', status: 'active' as const, page: 2, pageSize: 25 }
    mock.onGet('/api/accounting/journal-history', { params: filter }).reply(200, { items: [header], page: 2, pageSize: 25, totalItems: 26, totalPages: 2 })
    const result = await getJournalHistory(filter)
    expect(result).toMatchObject({ totalItems: 26, page: 2, items: [header] })
    expect(mock.history.get).toHaveLength(1)
  })
  it('codifica número y conserva renglones repetidos, advertencias y totales distintos', async () => {
    const line = { id: 1, order: 1, accountCode: '1101', accountDescription: null, debit: 2, credit: 0 }
    mock.onGet('/api/accounting/journal-entries/A%201%2F2').reply(200, { header, concept2: null, concept3: 'Texto', ncf: '', userId: 5, createdAt: null, cancelledAt: '1900-01-01', cancelledBy: 0, cancellationReason: '', typeDescription: null, lines: [line, { ...line, id: 2, order: 2 }], detailDebits: 4, detailCredits: 0, warnings: ['Totales diferentes'] })
    const result = await getJournalDetail('A 1/2')
    expect(result.lines).toHaveLength(2)
    expect(result.detailDebits).toBe(4)
    expect(result.header.debits).toBe(5)
    expect(result.warnings).toEqual(['Totales diferentes'])
    expect(mock.history.get.map((request) => request.url)).toEqual(['/api/accounting/journal-entries/A%201%2F2'])
  })
  it.each([403, 404, 409])('muestra error %i de detalle sin fallback ni impresión', async (status) => {
    mock.onGet('/api/accounting/journal-entries/AB001').reply(status, { status, detail: 'No se puede consultar la entrada.' })
    await expect(getJournalDetail('AB001')).rejects.toMatchObject({ status })
    expect(mock.history.get).toHaveLength(1)
  })
  it('rechaza detalles incompletos y números no finitos', async () => {
    mock.onGet('/api/accounting/journal-entries/AB001').reply(200, { header, lines: [] })
    await expect(getJournalDetail('AB001')).rejects.toMatchObject({ name: 'ErrorContratoApi' })
    mock.onGet('/api/accounting/entry-type-catalog').reply(200, [{ code: 'AB', description: 'Prueba', rawStatus: 0, lastSequence: '', version: null, displayOrder: 1 }])
    await expect(getEntryTypeCatalog(false)).rejects.toMatchObject({ name: 'ErrorContratoApi' })
  })
  it('consulta cierres guardados con importe y estado crudo sin ejecutar cierre', async () => {
    const filter = { year: 2026, includeCancelled: true, page: 1, pageSize: 25 }
    const close = { id: 1, year: 2026, userId: 5, entryNumber: 'CI0001', startDate: '2026-01-01', endDate: '2026-12-31', totalDebits: '25.50', totalCredits: '25.50', finalBalance: '-4.20', closingAccount: '3301', createdAt: '2026-10-23', observations: '', rawStatus: 3, cancelledAt: '1900-01-01', cancelledBy: 0, cancellationReason: '' }
    mock.onGet('/api/accounting/fiscal-closes', { params: filter }).reply(200, { items: [close], page: 1, pageSize: 25, totalItems: 1, totalPages: 1 })
    expect((await getFiscalCloses(filter)).items[0]).toMatchObject({ totalDebits: 25.5, finalBalance: -4.2, rawStatus: 3 })
    expect(mock.history.post).toHaveLength(0)
  })
})
