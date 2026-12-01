import { beforeEach, describe, expect, it, vi } from 'vitest'
import { endClientSession } from '@/lib/http'
import { obtenerAsientosContables, obtenerCuentas } from './servicios'
import { useContabilidadStore } from './store'
import type { AsientoConLineas } from './tipos'

vi.mock('./servicios', () => ({
  obtenerAsientosContables: vi.fn(), obtenerCuentas: vi.fn(), obtenerTiposAsiento: vi.fn(),
  obtenerPeriodosContables: vi.fn(), crearAsientoContable: vi.fn(), crearCierreFiscal: vi.fn(),
}))

function pendiente<T>() {
  let resolve!: (value: T) => void
  let reject!: (reason: Error) => void
  const promise = new Promise<T>((success, failure) => { resolve = success; reject = failure })
  return { promise, resolve, reject }
}

const rango = { desde: '2026-10-01', hasta: '2026-10-31' }
const asiento = (numero: string): AsientoConLineas => ({
  entry: { numero, fecha: '2026-10-10', referencia: 'Prueba', concepto: 'Prueba sintética', debitos: 1, creditos: 1, estado: 0 },
  lines: [],
})

describe('consultas contables vigentes', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    useContabilidadStore.setState(useContabilidadStore.getInitialState(), true)
  })

  it.each([
    { desde: '', hasta: '2026-10-31' },
    { desde: '2026-02-29', hasta: '2026-03-01' },
    { desde: '2026-10-31', hasta: '2026-10-01' },
  ])('no consulta un rango inválido %j', async (invalid) => {
    await useContabilidadStore.getState().cargarAsientos(invalid)
    expect(obtenerAsientosContables).not.toHaveBeenCalled()
    expect(useContabilidadStore.getState().asientos).toMatchObject({ data: undefined, isPending: false, error: expect.any(Error) })
  })

  it('conserva la respuesta del rango actual cuando el anterior llega después', async () => {
    const viejo = pendiente<AsientoConLineas[]>()
    const actual = pendiente<AsientoConLineas[]>()
    vi.mocked(obtenerAsientosContables).mockReturnValueOnce(viejo.promise).mockReturnValueOnce(actual.promise)
    const primera = useContabilidadStore.getState().cargarAsientos(rango)
    const segunda = useContabilidadStore.getState().cargarAsientos({ desde: '2026-09-01', hasta: '2026-09-30' })
    actual.resolve([asiento('ACTUAL')])
    await segunda
    viejo.resolve([asiento('VIEJO')])
    await primera
    expect(useContabilidadStore.getState().asientos.data?.[0].entry.numero).toBe('ACTUAL')
  })

  it('no deja que un error viejo sustituya el éxito actual', async () => {
    const viejo = pendiente<AsientoConLineas[]>()
    vi.mocked(obtenerAsientosContables).mockReturnValueOnce(viejo.promise).mockResolvedValueOnce([asiento('ACTUAL')])
    const primera = useContabilidadStore.getState().cargarAsientos(rango)
    await useContabilidadStore.getState().cargarAsientos(rango)
    viejo.reject(new Error('Fallo del rango anterior'))
    await primera
    expect(useContabilidadStore.getState().asientos).toMatchObject({ error: null, data: [asiento('ACTUAL')] })
  })

  it('un rango inválido invalida también la respuesta pendiente', async () => {
    const viejo = pendiente<AsientoConLineas[]>()
    vi.mocked(obtenerAsientosContables).mockReturnValue(viejo.promise)
    const primera = useContabilidadStore.getState().cargarAsientos(rango)
    await useContabilidadStore.getState().cargarAsientos({ ...rango, hasta: '' })
    viejo.resolve([asiento('VIEJO')])
    await primera
    expect(useContabilidadStore.getState().asientos.data).toBeUndefined()
    expect(useContabilidadStore.getState().asientos.error).toBeInstanceOf(Error)
  })

  it('un reset impide que la respuesta anterior repueble datos', async () => {
    const respuesta = pendiente<AsientoConLineas[]>()
    vi.mocked(obtenerAsientosContables).mockReturnValue(respuesta.promise)
    const carga = useContabilidadStore.getState().cargarAsientos(rango)
    useContabilidadStore.setState(useContabilidadStore.getInitialState(), true)
    respuesta.resolve([asiento('OTRA-SESION')])
    await carga
    expect(useContabilidadStore.getState().asientos).toEqual(useContabilidadStore.getInitialState().asientos)
  })

  it('un cambio de sesión descarta respuestas aun sin reset inmediato', async () => {
    const respuesta = pendiente<AsientoConLineas[]>()
    vi.mocked(obtenerAsientosContables).mockReturnValue(respuesta.promise)
    const carga = useContabilidadStore.getState().cargarAsientos(rango)
    endClientSession()
    respuesta.resolve([asiento('OTRA-SESION')])
    await carga
    expect(useContabilidadStore.getState().asientos.data).toBeUndefined()
  })

  it('un fallo anterior al reset tampoco modifica el estado reiniciado', async () => {
    const respuesta = pendiente<Awaited<ReturnType<typeof obtenerCuentas>>>()
    vi.mocked(obtenerCuentas).mockReturnValue(respuesta.promise)
    const carga = useContabilidadStore.getState().cargarCuentas()
    useContabilidadStore.setState(useContabilidadStore.getInitialState(), true)
    respuesta.reject(new Error('Sesión terminada'))
    await carga
    expect(useContabilidadStore.getState().cuentas).toEqual(useContabilidadStore.getInitialState().cuentas)
  })

  it('permite corregir fechas después del error sin perder la capacidad de consultar', async () => {
    await useContabilidadStore.getState().cargarAsientos({ ...rango, hasta: '' })
    vi.mocked(obtenerAsientosContables).mockResolvedValue([asiento('RECUPERADO')])
    await useContabilidadStore.getState().cargarAsientos(rango)
    expect(obtenerAsientosContables).toHaveBeenCalledWith(rango)
    expect(useContabilidadStore.getState().asientos).toEqual({ data: [asiento('RECUPERADO')], isPending: false, error: null })
  })
})
