import { create } from 'zustand'
import { iniciarSesion, obtenerSesion, salir } from '@/api/usuarios'
import { obtenerEmpleados, type PaginaEmpleados } from '@/api/Empleados'
import type { Credenciales, Sesion } from '@/Views/usuarios/tipos'
import { clientSessionEpoch, configureSecurityHandlers, endClientSession, ErrorApi } from '@/lib/http'
import { resetBusinessStores } from '@/modules/security/resetStores'

interface AppState {
  sesion: Sesion | null
  sesionVerificada: boolean
  cargandoSesion: boolean
  errorSesion: Error | null
  /**
   * La revalidación falló por red, 5xx o tiempo de espera con una sesión activa: la app sigue montada
   * (no se pierde lo capturado) y se reintenta con espera creciente. null cuando no hay problema (QA-UI-039).
   */
  avisoSesion: { error: Error; intentos: number; proximoIntentoEn: number } | null
  /** Por qué terminó la última sesión, para explicarlo en el login ('expirada' tras un 401). */
  motivoCierre: 'expirada' | null
  empleados: { datos: PaginaEmpleados | null; cargando: boolean; error: Error | null }
  iniciarSesion: (credentials: Credenciales) => Promise<Sesion>
  validarSesion: () => Promise<void>
  establecerSesion: (session: Sesion) => void
  cerrarSesion: () => Promise<void>
  cargarEmpleados: (search: string, page: number, pageSize: number) => Promise<void>
}

let employeeRequest = 0
let validation: Promise<void> | null = null
let retryTimer: ReturnType<typeof setTimeout> | null = null
const emptyEmployees = () => ({ datos: null, cargando: false, error: null })

/** Espera antes del reintento n (1, 2, 3…): 5 s, 10 s, 20 s, 40 s y luego cada 60 s. */
export function esperaReintentoSesion(intento: number): number {
  return Math.min(60_000, 5_000 * 2 ** Math.max(0, intento - 1))
}

function cancelRetry() {
  if (retryTimer !== null) clearTimeout(retryTimer)
  retryTimer = null
}

function clearData() {
  cancelRetry()
  endClientSession()
  employeeRequest++
  resetBusinessStores()
}

export const useAppStore = create<AppState>((set, get) => ({
  sesion: null, sesionVerificada: false, cargandoSesion: false, errorSesion: null, avisoSesion: null, motivoCierre: null, empleados: emptyEmployees(),
  establecerSesion: (session) => {
    const previous = get().sesion
    if (previous && (previous.employeeCode !== session.employeeCode || previous.mustChangePassword !== session.mustChangePassword || JSON.stringify(previous.permissions) !== JSON.stringify(session.permissions))) clearData()
    cancelRetry()
    set({ sesion: session, sesionVerificada: true, errorSesion: null, avisoSesion: null, motivoCierre: null, empleados: previous?.employeeCode === session.employeeCode ? get().empleados : emptyEmployees() })
  },
  iniciarSesion: async (credentials) => {
    clearData()
    set({ cargandoSesion: true, errorSesion: null, sesion: null, empleados: emptyEmployees() })
    try {
      const session = await iniciarSesion(credentials)
      get().establecerSesion(session)
      return session
    } catch (failure) {
      const error = failure instanceof Error ? failure : new Error('No se pudo iniciar sesión.')
      set({ errorSesion: error })
      throw error
    } finally { set({ cargandoSesion: false }) }
  },
  validarSesion: () => {
    if (validation) return validation
    const started = clientSessionEpoch()
    validation = (async () => {
      try { const session = await obtenerSesion(); if (started === clientSessionEpoch()) get().establecerSesion(session) }
      catch (failure) {
        if (started !== clientSessionEpoch()) return
        if (failure instanceof ErrorApi && failure.status === 401) {
          // Solo un 401 real termina la sesión: el servidor dice que la cookie ya no vale.
          const hadSession = get().sesion !== null
          clearData()
          set({ sesion: null, errorSesion: null, avisoSesion: null, motivoCierre: hadSession ? 'expirada' : null, empleados: emptyEmployees() })
        } else if (get().sesion) {
          // Red caída, 5xx o tiempo de espera con una sesión ya verificada: no se sabe si sigue vigente,
          // pero el servidor la vuelve a exigir en cada petición, así que conservarla no abre nada. Se
          // mantiene la app montada (y lo que el usuario está capturando) y se reintenta con espera creciente.
          const error = failure instanceof Error ? failure : new Error('No se pudo verificar la sesión.')
          const intentos = (get().avisoSesion?.intentos ?? 0) + 1
          const espera = esperaReintentoSesion(intentos)
          cancelRetry()
          retryTimer = setTimeout(() => {
            retryTimer = null
            if (get().sesion && get().avisoSesion) void get().validarSesion()
          }, espera)
          set({ avisoSesion: { error, intentos, proximoIntentoEn: Date.now() + espera } })
        } else {
          // Arranque sin sesión verificada: no hay nada que conservar; se cierra de forma segura.
          clearData()
          set({ sesion: null, errorSesion: failure instanceof Error ? failure : new Error('No se pudo verificar la sesión.'), avisoSesion: null, empleados: emptyEmployees() })
        }
      } finally { set({ sesionVerificada: true }); validation = null }
    })()
    return validation
  },
  cerrarSesion: async () => {
    try { await salir() }
    catch (failure) {
      if (!(failure instanceof ErrorApi && failure.status === 401)) throw failure
    }
    clearData()
    set({ sesion: null, sesionVerificada: true, errorSesion: null, avisoSesion: null, motivoCierre: null, empleados: emptyEmployees() })
  },
  cargarEmpleados: async (search, page, pageSize) => {
    const id = ++employeeRequest
    set({ empleados: { ...get().empleados, cargando: true, error: null } })
    try {
      const data = await obtenerEmpleados(search, page, pageSize)
      if (id === employeeRequest) set({ empleados: { datos: data, cargando: false, error: null } })
    } catch (failure) {
      if (id === employeeRequest) set({ empleados: { ...get().empleados, cargando: false, error: failure instanceof Error ? failure : new Error('No se pudieron cargar empleados.') } })
    }
  },
}))

configureSecurityHandlers(() => {
  // 401 en cualquier petición: la cookie ya no vale. Se limpian sesión y datos de negocio (regla de
  // seguridad con prueba propia); el login explica que la sesión expiró.
  const hadSession = useAppStore.getState().sesion !== null
  clearData()
  useAppStore.setState({ sesion: null, sesionVerificada: true, errorSesion: null, avisoSesion: null, motivoCierre: hadSession ? 'expirada' : useAppStore.getState().motivoCierre, empleados: emptyEmployees() })
}, () => {
  const session = useAppStore.getState().sesion
  if (session) useAppStore.getState().establecerSesion({ ...session, mustChangePassword: true })
})

if (typeof window !== 'undefined') localStorage.removeItem('dukeerp-app-v1')
