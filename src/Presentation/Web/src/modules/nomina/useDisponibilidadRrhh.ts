import { useCallback } from "react";
import { rrhhApi, type Disponibilidad } from "./rrhhApi";
import { useCarga } from "./useCarga";

/** Disponibilidad de las tablas legacy de RR. HH. (GET /api/payroll/hr/availability). */
export function useDisponibilidadRrhh() {
  const cargar = useCallback((signal: AbortSignal) => rrhhApi.disponibilidad(signal), []);
  return useCarga<Disponibilidad[]>(cargar);
}
