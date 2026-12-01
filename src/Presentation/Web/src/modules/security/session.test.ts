import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import MockAdapter from 'axios-mock-adapter'
import { api, endClientSession } from '@/lib/http'
import { esperaReintentoSesion, useAppStore } from '@/store/useAppStore'
import { useClientStore } from '@/store/useClientStore'
import { sesionSchema } from '@/Views/usuarios/esquemas'
import { cambiarClave } from '@/api/usuarios'

const session = { employeeCode: 5, username: 'operator', displayName: 'Operator', mustChangePassword: false, expiresAt: '2099-01-01T00:00:00Z', permissions: [] }

describe('server session lifecycle', () => {
  let mock: MockAdapter
  beforeEach(() => {
    endClientSession()
    useAppStore.setState(useAppStore.getInitialState(), true)
    mock = new MockAdapter(api)
    mock.onGet('/api/users/csrf').reply(200, { token: 'csrf-token' })
  })
  afterEach(() => { mock.restore(); endClientSession() })
  it('loads only a verified server session', async () => {
    mock.onGet('/api/users/session').reply(200, session)
    await useAppStore.getState().validarSesion()
    expect(useAppStore.getState().sesion).toEqual(session)
    expect(sesionSchema.safeParse({ employeeCode: 1, username: 'Admin', role: 'Admin' }).success).toBe(false)
  })
  it.each(['1234', 'ab12', ' a! ', 'a'.repeat(128)])('submits an accepted new password without altering it: %s', async (newPassword) => {
    mock.onPost('/api/users/change-password').reply((request) => {
      expect(JSON.parse(request.data)).toEqual({ currentPassword: 'current password', newPassword, confirmation: newPassword })
      return [200, session]
    })
    await expect(cambiarClave({ currentPassword: 'current password', newPassword, confirmation: newPassword })).resolves.toEqual(session)
    expect(mock.history.post).toHaveLength(1)
  })
  it.each([
    ['abc', 'abc'],
    ['a'.repeat(129), 'a'.repeat(129)],
    ['    ', '    '],
    ['ab12', 'ab13'],
  ])('rejects an invalid password change before sending it: %s', async (newPassword, confirmation) => {
    await expect(cambiarClave({ currentPassword: 'current password', newPassword, confirmation })).rejects.toThrow()
    expect(mock.history.post).toHaveLength(0)
  })
  it('uses cookies and antiforgery without a spoofable user header', async () => {
    mock.onPost('/api/users/login').reply((request) => {
      expect(request.withCredentials).toBe(true)
      expect(request.headers?.['X-Duke-CSRF']).toBe('csrf-token')
      expect(request.headers?.['X-Duke-Usuario']).toBeUndefined()
      return [200, session]
    })
    await useAppStore.getState().iniciarSesion({ username: 'operator', password: 'current password' })
    expect(useAppStore.getState().sesion).toEqual(session)
  })
  it('clears session and business data when unauthorized', async () => {
    useAppStore.getState().establecerSesion(session)
    useClientStore.setState({ cargando: true })
    mock.onGet('/api/system/info').reply(401)
    await expect(api.get('/api/system/info')).rejects.toMatchObject({ status: 401 })
    expect(useAppStore.getState().sesion).toBeNull()
    expect(useClientStore.getState().cargando).toBe(useClientStore.getInitialState().cargando)
  })
  it('retains the session on permission denial and handles mandatory change separately', async () => {
    useAppStore.getState().establecerSesion(session)
    mock.onGet('/denied').reply(403, { title: 'CapabilityDenied' })
    await expect(api.get('/denied')).rejects.toMatchObject({ status: 403 })
    expect(useAppStore.getState().sesion).toEqual(session)
    mock.onGet('/forced').reply(403, { code: 'PasswordChangeRequired' })
    await expect(api.get('/forced')).rejects.toMatchObject({ status: 403 })
    expect(useAppStore.getState().sesion?.mustChangePassword).toBe(true)
  })
  it('fails closed when the first verification cannot reach the server', async () => {
    mock.onGet('/api/users/session').reply(503, { title: 'Unavailable' })
    await useAppStore.getState().validarSesion()
    expect(useAppStore.getState().sesion).toBeNull()
    expect(useAppStore.getState().errorSesion).not.toBeNull()
    expect(useAppStore.getState().avisoSesion).toBeNull()
  })
  // QA-UI-039: un fallo transitorio al revalidar no debe desmontar la app ni perder lo capturado.
  it.each([
    ['503', (m: MockAdapter) => m.onGet('/api/users/session').reply(503, { title: 'Unavailable', traceId: 't-1' })],
    ['500', (m: MockAdapter) => m.onGet('/api/users/session').reply(500)],
    ['red caída', (m: MockAdapter) => m.onGet('/api/users/session').networkError()],
    ['tiempo de espera', (m: MockAdapter) => m.onGet('/api/users/session').timeout()],
  ])('keeps an active session and retries with backoff on %s', async (_label, setup) => {
    vi.useFakeTimers()
    try {
      useAppStore.getState().establecerSesion(session)
      useClientStore.setState({ cargando: true })
      setup(mock)
      await useAppStore.getState().validarSesion()
      const state = useAppStore.getState()
      expect(state.sesion).toEqual(session)
      expect(state.errorSesion).toBeNull()
      expect(state.avisoSesion?.intentos).toBe(1)
      expect(state.avisoSesion?.proximoIntentoEn).toBeGreaterThan(Date.now())
      // Los datos de negocio no se limpian: la pantalla y lo capturado siguen.
      expect(useClientStore.getState().cargando).toBe(true)

      mock.resetHandlers()
      mock.onGet('/api/users/session').reply(200, session)
      await vi.advanceTimersByTimeAsync(esperaReintentoSesion(1))
      await vi.waitFor(() => expect(useAppStore.getState().avisoSesion).toBeNull())
      expect(useAppStore.getState().sesion).toEqual(session)
    } finally {
      vi.useRealTimers()
    }
  })
  it('grows the retry delay and only a real 401 ends the session', async () => {
    vi.useFakeTimers()
    try {
      useAppStore.getState().establecerSesion(session)
      mock.onGet('/api/users/session').reply(503)
      await useAppStore.getState().validarSesion()
      await vi.advanceTimersByTimeAsync(esperaReintentoSesion(1))
      await vi.waitFor(() => expect(useAppStore.getState().avisoSesion?.intentos).toBe(2))
      expect(useAppStore.getState().sesion).toEqual(session)

      mock.resetHandlers()
      mock.onGet('/api/users/session').reply(401)
      await vi.advanceTimersByTimeAsync(esperaReintentoSesion(2))
      await vi.waitFor(() => expect(useAppStore.getState().sesion).toBeNull())
      expect(useAppStore.getState().avisoSesion).toBeNull()
      expect(useAppStore.getState().motivoCierre).toBe('expirada')
    } finally {
      vi.useRealTimers()
    }
  })
  it('uses an increasing, capped backoff', () => {
    expect([1, 2, 3, 4, 5, 9].map(esperaReintentoSesion)).toEqual([5_000, 10_000, 20_000, 40_000, 60_000, 60_000])
  })
  it('cancels responses from a previous session', async () => {
    let finish!: (response: [number, object]) => void
    mock.onGet('/slow').reply(() => new Promise((resolve) => { finish = resolve }))
    const response = api.get('/slow')
    await new Promise((resolve) => setTimeout(resolve, 0))
    endClientSession()
    finish([200, { confidential: 'old data' }])
    await expect(response).rejects.toMatchObject({ code: 'ERR_CANCELED' })
  })
})
