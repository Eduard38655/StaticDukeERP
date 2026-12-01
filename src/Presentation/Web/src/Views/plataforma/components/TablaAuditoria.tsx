import type { RegistroAuditoria } from '../api/tipos'

interface TablaAuditoriaProps {
  registros: RegistroAuditoria[] | undefined
  cargando: boolean
  error: boolean
  degradado: boolean
}

function formatearFecha(fecha: string): string {
  const valor = new Date(fecha)
  return Number.isNaN(valor.getTime())
    ? fecha
    : valor.toLocaleDateString('es-DO', { dateStyle: 'medium' })
}

export function TablaAuditoria({ registros, cargando, error, degradado }: TablaAuditoriaProps) {
  return (
    <article className="border border-border bg-card p-5">
      <h2 className="font-semibold">Auditoría</h2>
      <p className="mt-1 text-sm text-muted-foreground">
        {cargando ? 'Cargando…' : `${registros?.length ?? 0} registros`}
      </p>
      <div className="mt-4 max-h-80 overflow-x-auto overflow-y-auto">
        <table className="w-full text-[13px]">
          <thead className="text-left text-xs uppercase tracking-[0.1em] text-muted-foreground">
            <tr>
              <th className="pb-2 pr-3">Usuario</th>
              <th className="pb-2 pr-3">Operación</th>
              <th className="pb-2 pr-3">Entidad</th>
              <th className="pb-2 pr-3">Fecha</th>
              <th className="pb-2">Resultado</th>
            </tr>
          </thead>
          <tbody>
            {degradado ? (
              <tr>
                <td colSpan={5} className="py-3 text-amber-600">
                  Servicio no disponible: falta la base Duke_Comun.
                </td>
              </tr>
            ) : error ? (
              <tr>
                <td colSpan={5} className="py-3 text-destructive">
                  No se pudo cargar la auditoría.
                </td>
              </tr>
            ) : null}
            {registros?.map((registro, indice) => (
              <tr
                key={`${registro.usuario}-${registro.fecha}-${indice}`}
                className="border-t border-border/60"
              >
                <td className="py-1.5 pr-3">{registro.usuario}</td>
                <td className="py-1.5 pr-3">{registro.operacion}</td>
                <td className="py-1.5 pr-3">{registro.entidad}</td>
                <td className="py-1.5 pr-3">{formatearFecha(registro.fecha)}</td>
                <td className="py-1.5">{registro.resultado}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </article>
  )
}
