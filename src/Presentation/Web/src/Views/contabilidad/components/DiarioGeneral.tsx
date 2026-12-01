import { FiBookOpen } from 'react-icons/fi'
import type { AsientoConLineas, RangoFechas } from '../api/tipos'
import { formatearFecha, formatearMonto } from '../lib/formato'
import { SelectorRangoFechas } from './SelectorRangoFechas'
import { errorRangoFechas } from '../lib/fechas'

interface DiarioGeneralProps {
  asientos: AsientoConLineas[] | undefined
  cargando: boolean
  error: boolean
  rango: RangoFechas
  onCambiarRango: (rango: RangoFechas) => void
}

export function DiarioGeneral({ asientos, cargando, error, rango, onCambiarRango }: DiarioGeneralProps) {
  const rangoInvalido = Boolean(errorRangoFechas(rango))
  return (
    <article className="min-w-0 border border-border bg-card p-4 sm:p-5">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h2 className="flex items-center gap-2 font-semibold">
            <FiBookOpen className="size-4 text-primary" aria-hidden="true" />
            Diario general
          </h2>
          <p className="mt-1 text-sm text-muted-foreground">
            {rangoInvalido ? 'Revisa el rango de fechas.' : cargando ? 'Cargando…' : `${asientos?.length ?? 0} asientos en el rango seleccionado`}
          </p>
        </div>
        <div className="min-w-0 sm:max-w-full">
          <SelectorRangoFechas rango={rango} onCambiar={onCambiarRango} />
        </div>
      </div>

      <div className="mt-4 space-y-4">
        {error && !rangoInvalido ? <p role="alert" className="text-sm text-destructive">No se pudo cargar el diario general.</p> : null}
        {!rangoInvalido && asientos?.map(({ entry, lines }) => (
          <div key={entry.numero} className="min-w-0 border border-border/60 p-3">
            <div className="flex flex-wrap items-baseline justify-between gap-2 text-sm [overflow-wrap:anywhere] [&>span]:min-w-0 [&>span]:max-w-full">
              <span className="font-mono font-medium">{entry.numero}</span>
              <span className="text-muted-foreground">{formatearFecha(entry.fecha)}</span>
              <span className="text-muted-foreground">{entry.referencia}</span>
              <span>{entry.concepto}</span>
              <span className={entry.estado === 1 ? 'text-destructive' : 'text-emerald-600'}>
                {entry.estado === 0 ? 'Registrado' : 'Anulado'}
              </span>
            </div>
            <div className="mt-2 min-w-0 overflow-x-auto" role="region" aria-label={`Líneas del asiento ${entry.numero}`} tabIndex={0}>
              <table className="w-full min-w-[320px] text-[13px]">
                <thead className="text-left text-xs uppercase tracking-[0.1em] text-muted-foreground">
                  <tr>
                    <th className="pb-1 pr-3">Cuenta</th>
                    <th className="pb-1 pr-3">Débito</th>
                    <th className="pb-1">Crédito</th>
                  </tr>
                </thead>
                <tbody>
                  {lines.map((line) => (
                    <tr key={line.orden} className="border-t border-border/40">
                      <td className="py-1 pr-3 font-mono text-xs">{line.cuenta}</td>
                      <td className="py-1 pr-3">{formatearMonto(line.debito)}</td>
                      <td className="py-1">{formatearMonto(line.credito)}</td>
                    </tr>
                  ))}
                </tbody>
                <tfoot>
                  <tr className="border-t border-border font-medium">
                    <td className="py-1 pr-3">Total</td>
                    <td className="py-1 pr-3">{formatearMonto(entry.debitos)}</td>
                    <td className="py-1">{formatearMonto(entry.creditos)}</td>
                  </tr>
                </tfoot>
              </table>
            </div>
          </div>
        ))}
        {!rangoInvalido && asientos?.length === 0 ? (
          <p className="text-sm text-muted-foreground">
            No hay asientos registrados en el rango seleccionado.
          </p>
        ) : null}
      </div>
    </article>
  )
}
