import { create } from 'zustand'
import { clientSessionEpoch } from '@/lib/http'
import { errorRangoFechas } from '../lib/fechas'
import { crearAsientoContable, crearCierreFiscal, obtenerAsientosContables, obtenerCuentas, obtenerPeriodosContables, obtenerTiposAsiento } from './servicios'
import type { AsientoConLineas, Cuenta, CierreFiscal, NuevoAsientoContable, NuevoCierreFiscal, PeriodoContable, TipoAsiento, RangoFechas } from './tipos'

interface Estado<T> { data: T | undefined; isPending: boolean; error: Error | null }
interface ContabilidadState {
  cuentas: Estado<Cuenta[]>
  tipos: Estado<TipoAsiento[]>
  periodos: Estado<PeriodoContable[]>
  asientos: Estado<AsientoConLineas[]>
  cargarCuentas: () => Promise<void>
  cargarTipos: () => Promise<void>
  cargarPeriodos: () => Promise<void>
  cargarAsientos: (rango: RangoFechas) => Promise<void>
  crearAsiento: (datos: NuevoAsientoContable) => Promise<void>
  cerrarPeriodo: (datos: NuevoCierreFiscal) => Promise<CierreFiscal>
}

const inicial = <T>(): Estado<T> => ({ data: undefined, isPending: true, error: null })

async function ejecutar<T>(
  set: (value: Partial<ContabilidadState>) => void,
  estadoActual: () => Estado<T>,
  key: 'cuentas' | 'tipos' | 'periodos' | 'asientos',
  request: () => Promise<T>,
) {
  const pending: Estado<T> = inicial()
  const epoch = clientSessionEpoch()
  const vigente = () => estadoActual() === pending && epoch === clientSessionEpoch()
  set({ [key]: pending } as Partial<ContabilidadState>)
  try {
    const data = await request()
    if (vigente()) set({ [key]: { data, isPending: false, error: null } } as Partial<ContabilidadState>)
  } catch (error) {
    if (vigente()) {
      set({ [key]: { data: undefined, isPending: false, error: error instanceof Error ? error : new Error('No se pudo cargar contabilidad.') } } as Partial<ContabilidadState>)
    }
  }
}

export const useContabilidadStore = create<ContabilidadState>((set, get) => ({
  cuentas: inicial(),
  tipos: inicial(),
  periodos: inicial(),
  asientos: inicial(),
  cargarCuentas: () => ejecutar(set, () => get().cuentas, 'cuentas', obtenerCuentas),
  cargarTipos: () => ejecutar(set, () => get().tipos, 'tipos', obtenerTiposAsiento),
  cargarPeriodos: () => ejecutar(set, () => get().periodos, 'periodos', obtenerPeriodosContables),
  cargarAsientos: async (rango) => {
    const error = errorRangoFechas(rango)
    if (error) {
      set({ asientos: { data: undefined, isPending: false, error: new Error(error) } })
      return
    }
    await ejecutar(set, () => get().asientos, 'asientos', () => obtenerAsientosContables(rango))
  },
  crearAsiento: async (datos) => { await crearAsientoContable(datos) },
  cerrarPeriodo: (datos) => crearCierreFiscal(datos),
}))
