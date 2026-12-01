import type { MensajeCola } from '../api/tipos'

interface TablaMensajesProps {
  mensajes: MensajeCola[] | undefined
  cargando: boolean
  error: boolean
  degradado: boolean
}

export function TablaMensajes({ mensajes, cargando, error, degradado }: TablaMensajesProps) {
  return (
    <article className="border border-border bg-card p-5">
      <h2 className="font-semibold">Cola de mensajería</h2>
      <p className="mt-1 text-sm text-muted-foreground">
        {cargando ? 'Cargando…' : `${mensajes?.length ?? 0} mensajes`}
      </p>
      <div className="mt-4 max-h-80 overflow-x-auto overflow-y-auto">
        <table className="w-full text-[13px]">
          <thead className="text-left text-xs uppercase tracking-[0.1em] text-muted-foreground">
            <tr>
              <th className="pb-2 pr-3">Destinatario</th>
              <th className="pb-2 pr-3">Asunto</th>
              <th className="pb-2 pr-3">Estado</th>
              <th className="pb-2 pr-3">Intentos</th>
              <th className="pb-2">Error</th>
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
                  No se pudo cargar la cola de mensajería.
                </td>
              </tr>
            ) : null}
            {mensajes?.map((mensaje, indice) => (
              <tr key={`${mensaje.destinatario}-${indice}`} className="border-t border-border/60">
                <td className="py-1.5 pr-3">{mensaje.destinatario}</td>
                <td className="py-1.5 pr-3">{mensaje.asunto}</td>
                <td className="py-1.5 pr-3">{mensaje.estado}</td>
                <td className="py-1.5 pr-3">{mensaje.intentos}</td>
                <td className="py-1.5 text-destructive">{mensaje.error ?? ''}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </article>
  )
}
