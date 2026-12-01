import { useEffect, useState } from 'react'
import { FiAlertTriangle, FiRefreshCw, FiWifiOff } from 'react-icons/fi'
import { ErrorApi } from '@/lib/http'
import { useAppStore } from '@/store/useAppStore'

// Aviso no bloqueante cuando la revalidación de la sesión falla por red, 5xx o tiempo de espera
// (QA-UI-039): la pantalla sigue montada, así que lo capturado no se pierde. Desaparece solo
// cuando la sesión se vuelve a verificar; un 401 real lleva al login.
//
// QA-UI-040: va superpuesto (absolute en la columna de contenido, que no se desplaza: el que se desplaza
// es <main>) bajo la cabecera móvil, o arriba del contenido en escritorio,
// así se ve aunque el usuario esté al final de la página y no empuja el layout al aparecer o
// desaparecer. «Reintentar ahora» queda siempre a la vista.

function readOnline() {
  return typeof navigator === 'undefined' || navigator.onLine
}

export function SessionNotice() {
  const aviso = useAppStore((state) => state.avisoSesion)
  const validarSesion = useAppStore((state) => state.validarSesion)
  const [now, setNow] = useState(() => Date.now())
  const [online, setOnline] = useState(readOnline)
  const [retrying, setRetrying] = useState(false)

  useEffect(() => {
    if (!aviso) return
    // El estado de la red se relee en cada tic: el evento offline no siempre llega (p. ej. al
    // suspender la pestaña), y así el texto no se queda en «El servidor no responde» sin red.
    const tick = window.setInterval(() => {
      setNow(Date.now())
      setOnline(readOnline())
    }, 1000)
    const up = () => { setOnline(true); void validarSesion() }
    const down = () => setOnline(false)
    window.addEventListener('online', up)
    window.addEventListener('offline', down)
    return () => {
      window.clearInterval(tick)
      window.removeEventListener('online', up)
      window.removeEventListener('offline', down)
    }
  }, [aviso, validarSesion])

  if (!aviso) return null
  const seconds = Math.max(0, Math.ceil((aviso.proximoIntentoEn - now) / 1000))
  const noResponse = aviso.error instanceof ErrorApi && aviso.error.status === 0
  const title = !online ? 'Sin conexión.' : noResponse ? 'No se pudo conectar con el servidor.' : 'El servidor no responde.'
  const Icon = !online || noResponse ? FiWifiOff : FiAlertTriangle
  const retry = () => {
    setRetrying(true)
    void validarSesion().finally(() => setRetrying(false))
  }

  return (
    <div
      role="status"
      aria-live="polite"
      className="session-notice pointer-events-none absolute inset-x-0 z-30 flex justify-center px-3 print:hidden"
    >
      <div className="pointer-events-auto flex w-full max-w-2xl items-center gap-3 rounded-2xl border border-amber-200 bg-amber-50/95 py-2.5 pl-4 pr-2.5 text-sm text-amber-900 shadow-[0_12px_32px_rgb(23_32_51/18%)] backdrop-blur">
        <Icon className="size-4 shrink-0" aria-hidden="true" />
        <p className="min-w-0 flex-1 leading-5">
          <strong className="font-semibold">{title}</strong>{' '}
          <span>Lo capturado se conserva; no cierres esta pantalla.</span>{' '}
          <span className="whitespace-nowrap text-amber-800/80">
            {retrying ? 'Reintentando…' : seconds > 0 ? `Reintento en ${seconds} s.` : 'Reintentando…'}
          </span>
        </p>
        <button type="button" onClick={retry} disabled={retrying} className="btn btn-secondary btn-sm shrink-0 text-foreground">
          <FiRefreshCw className={`size-4 ${retrying ? 'icon-spin' : ''}`} aria-hidden="true" />
          Reintentar ahora
        </button>
      </div>
    </div>
  )
}
