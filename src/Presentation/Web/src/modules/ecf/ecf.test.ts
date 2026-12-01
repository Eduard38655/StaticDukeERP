import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import MockAdapter from 'axios-mock-adapter'
import { api, ErrorApi } from '@/lib/http'
import {
  defaultEcfFilters, ecfApi, ecfFilterError, ecfFilterParams, ecfRetryState, ecfStatusLabel, ecfStatusTone, findingSummary, prettyXml,
  type EcfFilters,
} from './ecfApi'

const filters = (patch: Partial<EcfFilters> = {}): EcfFilters => ({ ...defaultEcfFilters(new Date(2026, 6, 27)), ...patch })

const documento = {
  origen: 'ventas', proceso: 'FACTURAS', documento: 'B000000001', fecha: '2026-07-27T00:00:00', ncf: 'E310000000099', tipo: '31',
  rnc: '131000000', nombre: 'CLIENTE QA', moneda: 'RD$', total: 5130, estatus: '', trackId: '', codigoSeguridad: '', anulado: false, emitido: true,
}

describe('filtros e-CF', () => {
  it('propone el mes en curso y valida rango y e-NCF', () => {
    expect(filters()).toMatchObject({ desde: '2026-07-01', hasta: '2026-07-27' })
    expect(ecfFilterError(filters())).toBeNull()
    expect(ecfFilterError(filters({ desde: '2026-08-01' }))).toMatch(/posterior/)
    expect(ecfFilterError(filters({ desde: '2025-01-01' }))).toMatch(/un año/)
    expect(ecfFilterError(filters({ ncf: 'B0100000001' }))).toMatch(/13 caracteres/)
    expect(ecfFilterError(filters({ ncf: 'e310000000099' }))).toBeNull()
  })
  it('envía solo los filtros informados y normaliza el e-NCF', () => {
    expect(ecfFilterParams(filters({ ncf: ' e310000000099 ', tipo: '31' }), 2)).toEqual({
      desde: '2026-07-01', hasta: '2026-07-27', ncf: 'E310000000099', tipo: '31', estatus: undefined, origen: undefined, page: 2, pageSize: 25,
    })
  })
})

describe('estado y reintento', () => {
  it('clasifica los estados legacy', () => {
    expect(ecfStatusTone('Aceptado')).toBe('success')
    expect(ecfStatusTone('Aceptado Condicional')).toBe('warning')
    expect(ecfStatusTone('En Proceso')).toBe('warning')
    expect(ecfStatusTone('Rechazado')).toBe('danger')
    expect(ecfStatusTone('')).toBe('neutral')
    expect(ecfStatusLabel(' ')).toBe('Sin enviar')
  })
  it('deshabilita el reintento si e-CF está apagado, recibido, anulado o aceptado', () => {
    expect(ecfRetryState(documento, { habilitado: false })).toEqual({ enabled: false, reason: expect.stringMatching(/deshabilitado/) })
    expect(ecfRetryState(documento, null).enabled).toBe(false)
    expect(ecfRetryState({ ...documento, emitido: false }, { habilitado: true }).reason).toMatch(/suplidor/)
    expect(ecfRetryState({ ...documento, anulado: true }, { habilitado: true }).reason).toMatch(/anulado/)
    expect(ecfRetryState({ ...documento, estatus: 'Aceptado Condicional' }, { habilitado: true }).reason).toMatch(/aceptó/)
    expect(ecfRetryState({ ...documento, estatus: 'Rechazado' }, { habilitado: true })).toEqual({ enabled: true, reason: '' })
  })
  it('resume hallazgos y sangra el XML sin alterar valores', () => {
    expect(findingSummary([{ severidad: 'Error', ruta: 'a', mensaje: 'x' }, { severidad: 'Advertencia', ruta: 'b', mensaje: 'y' }])).toEqual({ errors: 1, warnings: 1 })
    expect(prettyXml('<ECF><Encabezado><Version>1.0</Version><X></X></Encabezado></ECF>')).toBe(
      '<ECF>\n  <Encabezado>\n    <Version>1.0</Version>\n    <X></X>\n  </Encabezado>\n</ECF>')
  })
})

describe('contratos API e-CF', () => {
  let mock: MockAdapter
  beforeEach(() => { mock = new MockAdapter(api); mock.onGet("/api/users/csrf").reply(200, { token: "qa-csrf" }) })
  afterEach(() => { mock.restore() })

  it('lee la página de documentos y el XML con severidades numéricas', async () => {
    mock.onGet('/api/tax/ecf/documents').reply(200, { items: [documento], page: 1, pageSize: 25, totalItems: 1, totalPages: 1 })
    const page = await ecfApi.list(filters(), 1)
    expect(page.items[0].ncf).toBe('E310000000099')
    mock.onGet('/api/tax/ecf/documents/ventas/B000000001/xml').reply(200, {
      tipo: '31', ncf: 'E310000000099', raiz: 'ECF', xml: '<ECF/>', xmlResumen: null, valido: true,
      hallazgos: [{ severidad: 1, ruta: 'Totales/MontoTotal', mensaje: 'No cuadra' }], notas: [],
    })
    const xml = await ecfApi.xml('ventas', 'B000000001')
    expect(xml.hallazgos[0].severidad).toBe('Advertencia')
  })

  it('propaga el 409 «e-CF deshabilitado» al reintentar', async () => {
    mock.onPost('/api/tax/ecf/documents/ventas/B000000001/send').reply(409, {
      title: 'e-CF deshabilitado', status: 409, detail: 'e-CF deshabilitado: el envío está apagado.', code: 'Ecf.Deshabilitado',
    })
    await expect(ecfApi.send('ventas', 'B000000001')).rejects.toSatisfy((error: unknown) =>
      error instanceof ErrorApi && error.status === 409 && /deshabilitado/.test(error.message))
  })
})
