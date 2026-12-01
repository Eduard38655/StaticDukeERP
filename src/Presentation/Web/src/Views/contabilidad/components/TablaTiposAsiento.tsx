import type { TipoAsiento } from '../api/tipos'

interface TablaTiposAsientoProps {
  tipos: TipoAsiento[] | undefined
  cargando: boolean
  error: boolean
}

export function TablaTiposAsiento({ tipos, cargando, error }: TablaTiposAsientoProps) {
  return (
    <article className="min-w-0 border border-border bg-card p-4 sm:p-5">
      <h2 className="font-semibold">Tipos de asiento</h2>
      <p className="mt-1 text-sm text-muted-foreground">
        {cargando ? 'Cargando…' : `${tipos?.length ?? 0} tipos configurados`}
      </p>
      <div className="mt-4 max-h-80 min-w-0 overflow-x-auto overflow-y-auto" role="region" aria-label="Tipos de asiento" tabIndex={0}>
        <table className="w-full text-[13px]">
          <thead className="text-left text-xs uppercase tracking-[0.1em] text-muted-foreground">
            <tr>
              <th className="pb-2 pr-3">Código</th>
              <th className="pb-2">Descripción</th>
            </tr>
          </thead>
          <tbody>
            {error ? (
              <tr>
                <td colSpan={2} className="py-3 text-destructive">
                  No se pudo cargar los tipos de asiento.
                </td>
              </tr>
            ) : null}
            {tipos?.map((tipo) => (
              <tr key={tipo.codigo} className="border-t border-border/60">
                <td className="py-1.5 pr-3 font-mono text-xs">{tipo.codigo}</td>
                <td className="py-1.5">{tipo.descripcion}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </article>
  )
}
