import { describe, expect, it, beforeEach, afterEach, vi } from 'vitest'
import MockAdapter from 'axios-mock-adapter'
import { api, ErrorApi, ErrorContratoApi, solicitar } from './http'
import { healthSchema } from '@/Views/technical/api'

describe('cliente HTTP', () => {
  let mock: MockAdapter
  beforeEach(() => { mock = new MockAdapter(api); mock.onGet("/api/users/csrf").reply(200, { token: "test-csrf" }) })
  afterEach(() => { mock.restore() })

  it('valida respuestas exitosas con Zod', async () => {
    mock.onGet('/health/live').reply(200, { status: 'ok' })
    await expect(solicitar({ method: 'get', url: '/health/live' }, healthSchema)).resolves.toEqual({ status: 'ok' })
  })

  it('rechaza respuestas que no cumplen el contrato', async () => {
    mock.onGet('/health/live').reply(200, { invalid: true })
    await expect(solicitar({ method: 'get', url: '/health/live' }, healthSchema)).rejects.toBeInstanceOf(ErrorContratoApi)
  })

  it('normaliza ProblemDetails HTTP', async () => {
    mock.onGet('/health/live').reply(503, { title: 'Unavailable', detail: 'Base no disponible', status: 503 })
    const resultado = solicitar({ method: 'get', url: '/health/live' }, healthSchema)
    await expect(resultado).rejects.toMatchObject({ status: 503, message: 'Base no disponible' } satisfies Partial<ErrorApi>)
  })
})

describe('API connection from the browser', () => {
  beforeEach(() => {
    vi.resetModules()
  })
  afterEach(() => {
    vi.unstubAllGlobals()
    vi.unstubAllEnvs()
    vi.resetModules()
  })

  it.each(['http://localhost:5173', 'http://192.168.18.7:5173', 'http://26.143.19.76:5173', 'https://erp.example.com'])
    ('uses the page origin for %s', async (origin) => {
      vi.stubGlobal('window', { location: { origin, hostname: new URL(origin).hostname } })
      const { api: browserApi } = await import('./http')
      expect(browserApi.defaults.baseURL).toBe(origin)
      expect(browserApi.getUri({ url: '/api/users/session' })).toBe(`${origin}/api/users/session`)
      expect(browserApi.defaults.withCredentials).toBe(true)
    })

})
