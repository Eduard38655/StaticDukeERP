import type { Disponibilidad } from "./rrhhApi";
import { Aviso } from "./NominaUi";

/** Aviso cuando la tabla que usa el procedimiento legacy no existe: el formulario queda deshabilitado. */
export function AvisoNoDisponible({ lista, proceso }: { lista: Disponibilidad[] | null; proceso: string }) {
  const item = lista?.find((entrada) => entrada.proceso === proceso);
  if (!item || item.disponible) return null;
  return (
    <Aviso tono="warning">
      <strong>{item.proceso} no disponible en esta base.</strong> El procedimiento legacy <code>{item.procedimiento || "—"}</code> escribe en{" "}
      <code>dbo.{item.tabla || "(sin tabla)"}</code>, que no existe. DukeERP no modifica la estructura de la base: el administrador debe crear la tabla legacy
      para habilitar el registro. Las consultas se muestran vacías.
    </Aviso>
  );
}
