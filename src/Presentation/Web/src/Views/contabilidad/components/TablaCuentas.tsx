import type { Cuenta } from '../api/tipos'

interface TablaCuentasProps {
  cuentas: Cuenta[] | undefined
  cargando: boolean
  error: boolean
}

export function TablaCuentas({ cuentas, cargando, error }: TablaCuentasProps) {
  return (
    <article className="min-w-0 border border-border bg-card p-4 sm:p-5">
      <h2 className="font-semibold">Catálogo de cuentas</h2>
      <p className="mt-1 text-sm text-muted-foreground">
        {cargando ? 'Cargando…' : `${cuentas?.length ?? 0} cuentas activas`}
      </p>
      <div className="mt-4 max-h-80 min-w-0 overflow-x-auto overflow-y-auto" role="region" aria-label="Catálogo de cuentas" tabIndex={0}>
        <table className="w-full text-[13px]">
          <thead className="text-left text-xs uppercase tracking-[0.1em] text-muted-foreground">
            <tr>
              <th className="pb-2 pr-3">Código</th>
              <th className="pb-2 pr-3">Descripción</th>
              <th className="pb-2">Nivel</th>
            </tr>
          </thead>
          <tbody>
            {error ? (
              <tr>
                <td colSpan={3} className="py-3 text-destructive">
                  No se pudo cargar el catálogo de cuentas.
                </td>
              </tr>
            ) : null}
            {cuentas?.map((cuenta) => (
              <tr key={cuenta.codigo} className="border-t border-border/60">
                <td className="py-1.5 pr-3 font-mono text-xs">{cuenta.codigo}</td>
                <td className="py-1.5 pr-3">{cuenta.descripcion}</td>
                <td className="py-1.5">{cuenta.nivel}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </article>
  )
}
