import type { Permiso } from '../api/tipos'

interface TablaPermisosProps {
  permisos: Permiso[] | undefined
  cargando: boolean
  error: boolean
  degradado: boolean
}

export function TablaPermisos({ permisos, cargando, error, degradado }: TablaPermisosProps) {
  return (
    <article className="border border-border bg-card p-5">
      <h2 className="font-semibold">Permisos del usuario</h2>
      <p className="mt-1 text-sm text-muted-foreground">
        {cargando ? 'Cargando…' : `${permisos?.length ?? 0} programas`}
      </p>
      <div className="mt-4 max-h-80 overflow-x-auto overflow-y-auto">
        <table className="w-full text-[13px]">
          <thead className="text-left text-xs uppercase tracking-[0.1em] text-muted-foreground">
            <tr>
              <th className="pb-2 pr-3">Programa</th>
              <th className="pb-2 pr-2 text-center">Consultar</th>
              <th className="pb-2 pr-2 text-center">Crear</th>
              <th className="pb-2 pr-2 text-center">Modificar</th>
              <th className="pb-2 pr-2 text-center">Cancelar</th>
              <th className="pb-2 text-center">Imprimir</th>
            </tr>
          </thead>
          <tbody>
            {degradado ? (
              <tr>
                <td colSpan={6} className="py-3 text-amber-600">
                  Servicio no disponible: falta la fuente de permisos (Duke_Comun).
                </td>
              </tr>
            ) : error ? (
              <tr>
                <td colSpan={6} className="py-3 text-destructive">
                  No se pudieron cargar los permisos.
                </td>
              </tr>
            ) : null}
            {permisos?.map((permiso, indice) => (
              <tr key={`${permiso.programa}-${indice}`} className="border-t border-border/60">
                <td className="py-1.5 pr-3">{permiso.programa}</td>
                <td className="py-1.5 pr-2 text-center">{permiso.consultar ? '✓' : ''}</td>
                <td className="py-1.5 pr-2 text-center">{permiso.crear ? '✓' : ''}</td>
                <td className="py-1.5 pr-2 text-center">{permiso.modificar ? '✓' : ''}</td>
                <td className="py-1.5 pr-2 text-center">{permiso.cancelar ? '✓' : ''}</td>
                <td className="py-1.5 text-center">{permiso.imprimir ? '✓' : ''}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </article>
  )
}
