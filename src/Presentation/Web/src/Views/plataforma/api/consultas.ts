import { useEffect } from "react";
import { usePlataformaStore } from "./store";
import type { RangoAuditoria } from "./tipos";

export function useContextoOperativo() {
  const estado = usePlataformaStore((s) => s.contexto);
  const cargar = usePlataformaStore((s) => s.cargarContexto);
  useEffect(() => {
    void cargar();
  }, [cargar]);
  return { ...estado, isError: Boolean(estado.error), refetch: cargar };
}
export function useConfiguracionGeneral() {
  const estado = usePlataformaStore((s) => s.configuracion);
  const cargar = usePlataformaStore((s) => s.cargarConfiguracion);
  useEffect(() => {
    void cargar();
  }, [cargar]);
  return { ...estado, isError: Boolean(estado.error), refetch: cargar };
}
export function usePermisos() {
  const estado = usePlataformaStore((s) => s.permisos);
  const cargar = usePlataformaStore((s) => s.cargarPermisos);
  useEffect(() => {
    void cargar();
  }, [cargar]);
  return { ...estado, isError: Boolean(estado.error), refetch: cargar };
}
export function useAuditoria(rango: RangoAuditoria) {
  const estado = usePlataformaStore((s) => s.auditoria);
  const cargar = usePlataformaStore((s) => s.cargarAuditoria);
  useEffect(() => {
    void cargar(rango);
  }, [cargar, rango]);
  return {
    ...estado,
    isError: Boolean(estado.error),
    refetch: () => cargar(rango),
  };
}
export function useMensajes() {
  const estado = usePlataformaStore((s) => s.mensajes);
  const cargar = usePlataformaStore((s) => s.cargarMensajes);
  useEffect(() => {
    void cargar();
  }, [cargar]);
  return { ...estado, isError: Boolean(estado.error), refetch: cargar };
}
