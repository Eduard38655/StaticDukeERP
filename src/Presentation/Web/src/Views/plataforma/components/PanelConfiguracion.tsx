import { FiHome } from 'react-icons/fi'
import type { ConfiguracionGeneral } from '../api/tipos'

interface PanelConfiguracionProps {
  configuracion: ConfiguracionGeneral | undefined
  cargando: boolean
  error: boolean
  degradado: boolean
}

export function PanelConfiguracion({
  configuracion,
  cargando,
  error,
  degradado,
}: PanelConfiguracionProps) {
  return (
    <article className="border border-border bg-card p-5">
      <div className="flex items-start justify-between gap-4">
        <div>
          <p className="text-sm text-muted-foreground">Configuración general</p>
          <p className="mt-2 text-2xl font-semibold tracking-tight">
            {cargando ? 'Cargando…' : configuracion?.empresa || '—'}
          </p>
        </div>
        <FiHome className="size-6 text-muted-foreground" aria-hidden="true" />
      </div>
      <p className="mt-6 text-xs uppercase tracking-[0.16em] text-muted-foreground">
        Moneda base {configuracion?.monedaBase ?? '—'} · Tasa USD{' '}
        {configuracion?.tasaDolar ?? '—'}
      </p>
      {degradado ? (
        <p className="mt-3 text-sm text-amber-600">
          Servicio no disponible: falta la base Duke_Comun.
        </p>
      ) : error ? (
        <p className="mt-3 text-sm text-destructive">
          No se pudo cargar la configuración general.
        </p>
      ) : null}
    </article>
  )
}
