import { useEffect, useRef } from "react";
import { Access } from "@/modules/security/PermissionAccess";
import dayjs from "dayjs";
import { FiEdit2, FiTrash2 } from "react-icons/fi";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";
import { errorParaAviso } from "@/store/errorCarga";
import { useClientStore } from "@/store/useClientStore";

const money = new Intl.NumberFormat("es-DO", { style: "currency", currency: "DOP" });

/** El legacy guarda las fechas vacías como 01/01/1900: se muestran como «--» (QA-UI-017). */
function legacyDate(value: string | null | undefined): string {
  if (!value) return "--";
  const date = dayjs(value);
  return date.isValid() && date.year() > 1900 ? date.format("DD/MM/YYYY") : "--";
}

interface ViewClientTableProps {
  onOpen: (id: number) => void;
  onEdit: (id: number) => void;
  onRetry: () => void;
}

/**
 * QA-UI-003/042: si falla una recarga con datos ya cargados, las filas anteriores se conservan y se avisa
 * junto al paginador (donde está el usuario al cambiar de página), con Reintentar. Solo para el error de la
 * carga: los de crear o eliminar los muestra su diálogo.
 */
export function ViewClientTableReloadNotice({ onRetry }: { onRetry: () => void }) {
  const clientes = useClientStore((state) => state.clientes);
  const cargando = useClientStore((state) => state.cargando);
  const error = useClientStore((state) => state.error);
  const errorDetalle = useClientStore((state) => state.errorDetalle);
  const reloadFailed = Boolean(clientes && !cargando && error && errorDetalle && errorDetalle.texto === error);
  const ref = useRef<HTMLDivElement>(null);
  // Al aparecer, se lleva a la vista sin saltar: el usuario suele estar en el paginador.
  useEffect(() => {
    if (reloadFailed) ref.current?.scrollIntoView({ block: "nearest", behavior: "smooth" });
  }, [reloadFailed]);
  if (!reloadFailed) return null;
  return (
    <div ref={ref}>
    <ErrorNotice
      className="mx-4 mb-2 mt-3"
      error={errorParaAviso(error, errorDetalle)}
      title={`No se pudo actualizar el listado; se siguen mostrando los datos de la página ${clientes?.page ?? 1}.`}
      onRetry={onRetry}
      retrying={cargando}
    />
    </div>
  );
}

function ViewClientTable({ onOpen, onEdit, onRetry }: ViewClientTableProps) {
  const clientes = useClientStore((state) => state.clientes?.items);
  const cargando = useClientStore((state) => state.cargando);
  const error = useClientStore((state) => state.error);
  const errorDetalle = useClientStore((state) => state.errorDetalle);
  // Antes de la primera respuesta `clientes` es null: eso es «cargando», no «no hay clientes» (QA-UI-018).
  const loading = cargando || (clientes === undefined && !error);

  if (loading) return <ListSkeleton rows={6} label="Cargando clientes..." />;
  if (error && !clientes) return <ErrorNotice className="m-4" error={errorParaAviso(error, errorDetalle)} onRetry={onRetry} />;
  return (
    <ResponsiveTable cardsBelow="lg" wrapperClassName="" className="min-w-[1080px] text-[13px] [&_td]:py-2.5 [&_th]:py-2.5">
      <thead>
        <tr>
          <th scope="col">Nombre</th>
          <th scope="col">RNC / Cédula</th>
          <th scope="col">Teléfono</th>
          <th scope="col">Dirección</th>
          <th scope="col" className="text-right">Balance</th>
          <th scope="col">Crédito</th>
          <th scope="col">Fecha de inicio y pago</th>
          <th className="text-right" scope="col">Acciones</th>
        </tr>
      </thead>

      <tbody>
        {clientes && clientes.length > 0 ? (
          clientes.map((cliente) => (
            <tr key={cliente.codcli}>
              <td className="whitespace-nowrap font-medium text-foreground">
                {cliente.nomcli || "Nombre no asignado"}
              </td>
              <td className="whitespace-nowrap">
                {cliente.rnccli || "RNC no asignado"}
              </td>
              <td className="whitespace-nowrap">
                {cliente.telcli || "Teléfono no asignado"}
              </td>
              <td className="max-w-[300px] truncate">
                {cliente.dircli || "Dirección no asignada"}
              </td>
              <td className="num">{Number.isFinite(cliente.monpag) ? money.format(cliente.monpag) : "--"}</td>
              <td className="whitespace-nowrap">{cliente.limcre > 0 ? `Con crédito · ${money.format(cliente.limcre)}` : "Sin crédito"}</td>
              <td className="whitespace-nowrap text-xs text-muted-foreground">
                <div className="space-y-1">
                  <span className="block">Inicio: {legacyDate(cliente.fecing)}</span>
                  <span className="block">Pago: {legacyDate(cliente.fecpag)}</span>
                </div>
              </td>
              <td className="w-[110px] whitespace-nowrap">
                <div className="flex items-center justify-end gap-2">
                  <Access capability="modify"><button
                    type="button"
                    className="inline-flex size-9 items-center justify-center gap-2 rounded-lg border border-border text-muted-foreground transition hover:border-primary/30 hover:bg-primary/5 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary active:bg-primary/10 pointer-coarse:size-11"
                    onClick={() => onEdit(cliente.codcli)}
                    aria-label={`Editar ${cliente.nomcli || "cliente"}`}
                    title="Editar"
                  >
                    <FiEdit2 aria-hidden="true" />
                  </button></Access>
                  <Access capability="cancel"><button
                    type="button"
                    className="inline-grid size-9 place-items-center rounded-lg border border-border text-muted-foreground transition hover:border-red-200 hover:bg-red-50 hover:text-destructive focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-destructive active:bg-red-50 pointer-coarse:size-11"
                    onClick={() => onOpen(cliente.codcli)}
                    aria-label={`Eliminar ${cliente.nomcli || "cliente"}`}
                    title="Eliminar"
                  >
                    <FiTrash2 aria-hidden="true" />
                  </button></Access>
                </div>
              </td>
            </tr>
          ))
        ) : (
          <tr>
            <td colSpan={8} className="py-16 text-center text-muted-foreground">
              No hay clientes para mostrar
            </td>
          </tr>
        )}
      </tbody>
    </ResponsiveTable>
  );
}

export default ViewClientTable;
