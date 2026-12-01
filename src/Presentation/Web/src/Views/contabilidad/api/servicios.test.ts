import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import MockAdapter from 'axios-mock-adapter'
import { api } from '@/lib/http'
import { obtenerCuentas, obtenerAsientosContables } from './servicios'

describe('contratos de lectura contables', () => {
  let mock: MockAdapter
  const cuenta = { codigo: '1101', descripcion: 'Cuenta sintética', tipo: 1, naturaleza: 1, grupo: 1, nivel: 2 }
  beforeEach(() => { mock = new MockAdapter(api) })
  afterEach(() => mock.restore())

  it.each(['', ' ', 'NaN', 'Infinity', 'texto', '0x10', '1e999', Number.POSITIVE_INFINITY, null])('rechaza valor numérico inválido %j del API', async (nivel) => {
    mock.onGet('/api/accounting/accounts').reply(200, [{ ...cuenta, nivel }])
    await expect(obtenerCuentas()).rejects.toMatchObject({ name: 'ErrorContratoApi' })
  })
  it('normaliza números y strings decimales finitos', async () => {
    mock.onGet('/api/accounting/accounts').reply(200, [{ ...cuenta, nivel: ' 2 ', tipo: '1.0' }])
    await expect(obtenerCuentas()).resolves.toEqual([cuenta])
    expect(mock.history.post).toHaveLength(0)
  })
  it('conserva filtros y shape de lectura del diario', async () => {
    const rango = { desde: '2026-10-01', hasta: '2026-10-31' }
    mock.onGet('/api/accounting/journal-entries', { params: rango }).reply(200, [{
      entry: { numero: 'TEST', fecha: '2026-10-10', referencia: 'Sintética', concepto: 'Sin SQL', debitos: '1.25', creditos: 1.25, estado: 0 },
      lines: [{ cuenta: '1101', debito: '1.25', credito: '0.00', orden: '1' }],
    }])
    const respuesta = await obtenerAsientosContables(rango)
    expect(respuesta[0].entry.debitos).toBe(1.25)
    expect(respuesta[0].lines[0]).toEqual({ cuenta: '1101', debito: 1.25, credito: 0, orden: 1 })
  })
})
