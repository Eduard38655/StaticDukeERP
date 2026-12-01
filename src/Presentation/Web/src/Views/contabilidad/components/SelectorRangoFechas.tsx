import type { RangoFechas } from '../api/tipos'
import { errorRangoFechas } from '../lib/fechas'

interface SelectorRangoFechasProps {
  rango: RangoFechas
  onCambiar: (rango: RangoFechas) => void
}

export function SelectorRangoFechas({ rango, onCambiar }: SelectorRangoFechasProps) {
  const error = errorRangoFechas(rango)
  return (
    <div className="min-w-0 w-full sm:w-auto">
      <div className="grid min-w-0 grid-cols-1 gap-3 min-[360px]:grid-cols-2">
        <label className="flex min-w-0 flex-col gap-1 text-sm">
          <span className="text-xs uppercase tracking-[0.1em] text-muted-foreground">Desde</span>
          <input
            type="date"
            value={rango.desde}
            onChange={(evento) => onCambiar({ ...rango, desde: evento.target.value })}
            aria-invalid={Boolean(error)}
            aria-describedby={error ? 'contabilidad-rango-error' : undefined}
            className="min-h-11 min-w-0 w-full border border-border bg-background px-2 py-1"
          />
        </label>
        <label className="flex min-w-0 flex-col gap-1 text-sm">
          <span className="text-xs uppercase tracking-[0.1em] text-muted-foreground">Hasta</span>
          <input
            type="date"
            value={rango.hasta}
            onChange={(evento) => onCambiar({ ...rango, hasta: evento.target.value })}
            aria-invalid={Boolean(error)}
            aria-describedby={error ? 'contabilidad-rango-error' : undefined}
            className="min-h-11 min-w-0 w-full border border-border bg-background px-2 py-1"
          />
        </label>
      </div>
      {error ? <p id="contabilidad-rango-error" role="alert" className="mt-2 text-sm text-destructive">{error}</p> : null}
    </div>
  )
}
