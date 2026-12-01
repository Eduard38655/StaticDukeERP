import { create } from 'zustand'
import { obtenerAuditoria, obtenerConfiguracion, obtenerContexto, obtenerMensajes, obtenerPermisos } from './servicios'
import type { ConfiguracionGeneral, ContextoOperativo, MensajeCola, Permiso, RegistroAuditoria, RangoAuditoria } from './tipos'

interface Estado<T> { data: T | undefined; isPending: boolean; error: Error | null }
interface PlataformaState {
  contexto: Estado<ContextoOperativo>; configuracion: Estado<ConfiguracionGeneral>; permisos: Estado<Permiso[]>; auditoria: Estado<RegistroAuditoria[]>; mensajes: Estado<MensajeCola[]>
  cargarContexto: () => Promise<void>; cargarConfiguracion: () => Promise<void>; cargarPermisos: () => Promise<void>; cargarAuditoria: (rango: RangoAuditoria) => Promise<void>; cargarMensajes: () => Promise<void>
}
const vacio = <T>(): Estado<T> => ({ data: undefined, isPending: true, error: null })
async function ejecutar<T>(set: (value: Partial<PlataformaState>) => void, key: keyof Pick<PlataformaState, 'contexto' | 'configuracion' | 'permisos' | 'auditoria' | 'mensajes'>, request: () => Promise<T>) {
  set({ [key]: { data: undefined, isPending: true, error: null } } as Partial<PlataformaState>)
  try { set({ [key]: { data: await request(), isPending: false, error: null } } as Partial<PlataformaState>) }
  catch (error) { set({ [key]: { data: undefined, isPending: false, error: error instanceof Error ? error : new Error('No se pudo cargar la plataforma.') } } as Partial<PlataformaState>) }
}

export const usePlataformaStore = create<PlataformaState>((set) => ({
  contexto: vacio(), configuracion: vacio(), permisos: vacio(), auditoria: vacio(), mensajes: vacio(),
  cargarContexto: () => ejecutar(set, 'contexto', obtenerContexto),
  cargarConfiguracion: () => ejecutar(set, 'configuracion', obtenerConfiguracion),
  cargarPermisos: () => ejecutar(set, 'permisos', obtenerPermisos),
  cargarAuditoria: (rango) => ejecutar(set, 'auditoria', () => obtenerAuditoria(rango)),
  cargarMensajes: () => ejecutar(set, 'mensajes', obtenerMensajes),
}))
