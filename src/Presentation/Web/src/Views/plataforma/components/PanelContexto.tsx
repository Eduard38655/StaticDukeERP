import { FiCheckCircle, FiXCircle } from 'react-icons/fi'
import type { ContextoOperativo } from '../api/tipos'

interface PanelContextoProps {
  contexto: ContextoOperativo | undefined
  cargando: boolean
  error: boolean
  degradado: boolean
}

export function PanelContexto({ contexto, cargando, error, degradado }: PanelContextoProps) {
  return (
    <article className="border border-border bg-card p-5">
      <div className="flex items-start justify-between gap-4">
        <div>
          <p className="text-sm text-muted-foreground">Contexto operativo</p>
          <p className="mt-2 text-2xl font-semibold tracking-tight">
            {cargando
              ? 'Cargando…'
              : contexto
                ? `Sucursal ${contexto.sucursal} · Terminal ${contexto.terminal}`
                : '—'}
          </p>
        </div>
        {contexto?.validado ? (
          <FiCheckCircle className="size-6 text-emerald-600" aria-label="Validado" />
        ) : (
          <FiXCircle className="size-6 text-muted-foreground" aria-hidden="true" />
        )}
      </div>
      <p className="mt-6 text-xs uppercase tracking-[0.16em] text-muted-foreground">
        Usuario {contexto?.usuario ?? '—'} · Moneda {contexto?.moneda ?? '—'}
      </p>
      {degradado ? (
        <p className="mt-3 text-sm text-amber-600">
          Servicio no disponible: falta la base Duke_Comun.
        </p>
      ) : error ? (
        <p className="mt-3 text-sm text-destructive">No se pudo validar el contexto operativo.</p>
      ) : null}
    </article>
  )
}
