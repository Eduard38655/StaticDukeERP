import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import MockAdapter from 'axios-mock-adapter'
import { api, endClientSession } from '@/lib/http'
import { GetAllReportsAsync } from './Reports'

describe('authenticated report transport', () => {
  let mock: MockAdapter
  beforeEach(() => { endClientSession(); mock = new MockAdapter(api) })
  afterEach(() => { mock.restore(); endClientSession() })

  it('validates the report contract and sends the session cookie', async () => {
    const report = {
      items: [{ numfac: 'F1', reffac: null, fecfac: '2026-10-02T00:00:00', totfac: 118,
        estado: 0, itbis: 18, subtotal: 100, cliente: 'Customer', empleado: null }],
      calculos: { totalVendido: 118, totalFacturas: 1, ticketPromedio: 118, itbisRecaudado: 18 },
      chart: [{ label: 'Friday', total: 118, facturas: 1 }],
      totalItems: 1, totalPages: 1, page: 1, pageSize: 10,
    }
    mock.onGet('/api/reports').reply((request) => {
      expect(request.withCredentials).toBe(true)
      expect(request.params.search).toBe('F1')
      return [200, report]
    })
    expect(await GetAllReportsAsync({ period: 'day', search: ' F1 ' })).toEqual(report)
  })

  it('propagates access denial instead of accepting an error as report data', async () => {
    mock.onGet('/api/reports').reply(403, { title: 'CapabilityDenied' })
    await expect(GetAllReportsAsync({ period: 'all' })).rejects.toMatchObject({ status: 403 })
  })
})
