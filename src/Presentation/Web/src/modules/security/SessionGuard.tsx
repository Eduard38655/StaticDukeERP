import { useEffect, type ReactNode } from 'react'
import { Link, Navigate, Outlet, useLocation } from 'react-router-dom'
import { FiLock, FiRefreshCw } from 'react-icons/fi'
import MainLayout from '@/Layouts/MainLayout'
import { FullScreenStatus } from '@/components/ui/StatusViews'
import { useAppStore } from '@/store/useAppStore'
import { canVisit } from './access'

// Revalidar al volver a la pestaña o al enfocar la ventana, pero no más de una vez cada 15 s: al cargar
// llegan juntos el montaje, `focus` y `visibilitychange`, y cada uno pedía /api/users/session (QA-UI-026).
const MIN_REFRESH_MS = 15000
let lastRefresh = 0

export function SessionBootstrap() {
  const validate = useAppStore((state) => state.validarSesion)
  const expiresAt = useAppStore((state) => state.sesion?.expiresAt)
  useEffect(() => {
    lastRefresh = Date.now()
    void validate()
    const refresh = () => {
      if (document.visibilityState !== 'visible' || Date.now() - lastRefresh < MIN_REFRESH_MS) return
      lastRefresh = Date.now()
      void validate()
    }
    const interval = window.setInterval(refresh, 60000)
    window.addEventListener('focus', refresh)
    document.addEventListener('visibilitychange', refresh)
    return () => {
      window.clearInterval(interval)
      window.removeEventListener('focus', refresh)
      document.removeEventListener('visibilitychange', refresh)
    }
  }, [validate])
  useEffect(() => {
    if (!expiresAt) return
    const timeout = window.setTimeout(() => void validate(), Math.max(0, Date.parse(expiresAt) - Date.now()))
    return () => window.clearTimeout(timeout)
  }, [expiresAt, validate])
  return null
}

function VerifyingSession() {
  return (
    <FullScreenStatus>
      <p role="status" className="flex items-center gap-2 text-sm font-medium text-muted-foreground">
        <FiRefreshCw className="icon-spin size-4" aria-hidden="true" />
        Verificando sesión…
      </p>
    </FullScreenStatus>
  )
}

function SessionError({ message, onRetry }: { message: string; onRetry: () => void }) {
  return (
    <FullScreenStatus>
      <div role="alert" className="grid max-w-sm justify-items-center gap-3">
        <p className="text-base font-semibold">No se pudo verificar la sesión</p>
        <p className="text-sm text-muted-foreground">{message}</p>
        <button type="button" className="btn btn-primary" onClick={onRetry}>
          <FiRefreshCw className="size-4" aria-hidden="true" />
          Reintentar
        </button>
      </div>
    </FullScreenStatus>
  )
}

/** «Acceso denegado» dentro del shell: con menú y cabecera, para poder seguir navegando (QA-UI-005). */
function AccessDenied() {
  return (
    <section role="alert" aria-labelledby="acceso-denegado-titulo" className="mx-auto mt-6 grid max-w-md justify-items-center gap-3 rounded-2xl border border-border bg-card px-6 py-10 text-center shadow-sm">
      <span aria-hidden="true" className="grid size-12 place-items-center rounded-2xl bg-amber-50 text-amber-600">
        <FiLock className="size-5" />
      </span>
      <h1 id="acceso-denegado-titulo" className="text-xl font-semibold tracking-tight">Acceso denegado</h1>
      <p className="text-sm text-muted-foreground">No tienes permiso para esta página. Si lo necesitas, pide a un administrador que te lo asigne.</p>
      <Link to="/dashboard" className="btn btn-primary mt-2">Volver al inicio</Link>
    </section>
  )
}

export function SessionGuard() {
  const { sesion, sesionVerificada, errorSesion, validarSesion } = useAppStore()
  const location = useLocation()
  if (!sesionVerificada) return <VerifyingSession />
  if (!sesion) {
    if (errorSesion) return <SessionError message={errorSesion.message} onRetry={() => void validarSesion()} />
    return <Navigate to="/" replace state={{ returnTo: location.pathname + location.search }} />
  }
  if (sesion.mustChangePassword && location.pathname !== '/cambiar-clave') return <Navigate to="/cambiar-clave" replace />
  if (location.pathname === '/cambiar-clave') return <Outlet />
  if (!canVisit(sesion, location.pathname)) return <MainLayout><AccessDenied /></MainLayout>
  return <Outlet />
}

export function PublicLogin({ children }: { children: ReactNode }) {
  const session = useAppStore((state) => state.sesion)
  const ready = useAppStore((state) => state.sesionVerificada)
  if (!ready) return <VerifyingSession />
  if (session) return <Navigate to={session.mustChangePassword ? '/cambiar-clave' : '/inventario/prefactura'} replace />
  return children
}
