import type { PeriodoContable } from '../api/tipos'
import { formatearFecha } from '../lib/formato'

interface TablaPeriodosProps {
  periodos: PeriodoContable[] | undefined
  cargando: boolean
  error: boolean
}

export function TablaPeriodos({ periodos, cargando, error }: TablaPeriodosProps) {
  return (
    <article className="min-w-0 border border-border bg-card p-4 sm:p-5">
      <h2 className="font-semibold">Períodos contables</h2>
      <p className="mt-1 text-sm text-muted-foreground">
        {cargando ? 'Cargando…' : `${periodos?.length ?? 0} períodos registrados`}
      </p>
      <div className="mt-4 max-h-64 min-w-0 overflow-x-auto overflow-y-auto" role="region" aria-label="Períodos contables" tabIndex={0}>
        <table className="w-full text-[13px]">
          <thead className="text-left text-xs uppercase tracking-[0.1em] text-muted-foreground">
            <tr>
              <th className="pb-2 pr-3">Período</th>
              <th className="pb-2 pr-3">Mes</th>
              <th className="pb-2 pr-3">Desde</th>
              <th className="pb-2 pr-3">Hasta</th>
              <th className="pb-2">Estado</th>
            </tr>
          </thead>
          <tbody>
            {error ? (
              <tr>
                <td colSpan={5} className="py-3 text-destructive">
                  No se pudo cargar los períodos contables.
                </td>
              </tr>
            ) : null}
            {periodos?.map((periodo) => (
              <tr key={`${periodo.anio}-${periodo.mes}`} className="border-t border-border/60">
                {/* El alias anio del contrato heredado contiene numper, no el año calendario. */}
                <td className="py-1.5 pr-3">{periodo.anio}</td>
                <td className="py-1.5 pr-3">{periodo.descripcion}</td>
                <td className="py-1.5 pr-3">{formatearFecha(periodo.fechaInicio)}</td>
                <td className="py-1.5 pr-3">{formatearFecha(periodo.fechaFin)}</td>
                <td className="py-1.5">{periodo.estado === 0 ? 'Activo' : periodo.estado === 1 ? 'Cerrado' : `Estado desconocido (${periodo.estado})`}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </article>
  )
}
