import { useCallback, useEffect, useRef, useState } from "react";
import { consultarRnc, type RncLookup } from "@/api/Customer";

/**
 * Validación de RNC compartida entre el modal de cliente (CustomerDialog), el alta de
 * propietario (CustomerCreationDialog en PreFacturaView/FacturaView) y el campo RNC de
 * facturación: consulta si el RNC ya pertenece a un cliente existente (evitar duplicados)
 * y el padrón DGII (Utilitarios..dgii_rnc) para traer la razón social oficial. Solo advierte
 * cuando el RNC no aparece en el padrón — nunca bloquea el guardado.
 */

export type EstadoRncLookup = "idle" | "buscando" | "listo" | "error";
export type TipoMensajeRncLookup = "duplicado" | "info" | "advertencia" | null;

function esCancelado(error: unknown) {
  return (
    (error instanceof DOMException && error.name === "AbortError") ||
    (error instanceof Error && (error.name === "CanceledError" || error.message.toLowerCase() === "canceled"))
  );
}

export function useRncLookup() {
  const [estado, setEstado] = useState<EstadoRncLookup>("idle");
  const [resultado, setResultado] = useState<RncLookup | null>(null);
  const [currentCustomerId, setCurrentCustomerId] = useState<number | undefined>(undefined);
  const abortRef = useRef<AbortController | null>(null);
  const activeLookupKeyRef = useRef<string | null>(null);
  const completedLookupKeyRef = useRef<string | null>(null);

  useEffect(() => () => abortRef.current?.abort(), []);

  const validar = useCallback((rnc: string, currentCustomerId?: number) => {
    const normalizedRnc = rnc.replace(/[-\s]/g, "");
    const lookupKey = `${normalizedRnc}:${currentCustomerId ?? ""}`;

    if (!normalizedRnc) {
      abortRef.current?.abort();
      activeLookupKeyRef.current = null;
      completedLookupKeyRef.current = null;
      setCurrentCustomerId(currentCustomerId);
      setEstado("idle");
      setResultado(null);
      return;
    }

    // Enter and blur can fire close together for the same field. Reuse that request
    // instead of aborting it and starting a second SQL lookup for the same RNC.
    if (activeLookupKeyRef.current === lookupKey || completedLookupKeyRef.current === lookupKey) {
      setCurrentCustomerId(currentCustomerId);
      return;
    }

    abortRef.current?.abort();
    setCurrentCustomerId(currentCustomerId);
    setResultado(null);
    activeLookupKeyRef.current = null;
    completedLookupKeyRef.current = null;

    const controller = new AbortController();
    abortRef.current = controller;
    activeLookupKeyRef.current = lookupKey;
    setEstado("buscando");

    consultarRnc(rnc, controller.signal)
      .then((found) => {
        if (controller.signal.aborted) return;
        activeLookupKeyRef.current = null;
        completedLookupKeyRef.current = lookupKey;
        setResultado(found);
        setEstado("listo");
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted || activeLookupKeyRef.current !== lookupKey) return;
        if (esCancelado(error)) {
          if (activeLookupKeyRef.current === lookupKey) activeLookupKeyRef.current = null;
          return;
        }
        activeLookupKeyRef.current = null;
        setResultado(null);
        setEstado("error");
      });
  }, []);

  const reiniciar = useCallback(() => {
    abortRef.current?.abort();
    activeLookupKeyRef.current = null;
    completedLookupKeyRef.current = null;
    setCurrentCustomerId(undefined);
    setEstado("idle");
    setResultado(null);
  }, []);

  const sugerirNombre = useCallback(() => {
    const nombre = resultado?.dgii?.nombreEmpresa.trim();
    return nombre ? nombre : null;
  }, [resultado]);

  let mensaje: string | null = null;
  let tipoMensaje: TipoMensajeRncLookup = null;

  if (estado === "listo" && resultado) {
    if (resultado.clienteExistente) {
      const existente = resultado.clienteExistente;
      const esClienteActual = existente.codcli === currentCustomerId;
      const credito = existente.limcre > 0
        ? `Con crédito · Límite ${new Intl.NumberFormat("es-DO", { style: "currency", currency: "DOP" }).format(existente.limcre)}`
        : "Sin crédito";
      const razonSocial = resultado.dgii ? ` Razón social DGII: ${resultado.dgii.nombreEmpresa}.` : "";
      const otrasFuentes = resultado.clientesEncontrados.filter((cliente) => cliente.fuente !== "Duke_comun").map((cliente) => cliente.fuente);
      const otrosRegistros = otrasFuentes.length > 0 ? ` También aparece en ${otrasFuentes.join(", ")}.` : "";
      mensaje = `${esClienteActual ? "Cliente registrado" : "Ya existe un cliente con este RNC"}: ${existente.nomcli} (#${existente.codcli}).${razonSocial} ${credito}.${otrosRegistros}`;
      tipoMensaje = esClienteActual ? "info" : "duplicado";
    } else if (resultado.clientesEncontrados.length > 0) {
      const fuentes = [...new Set(resultado.clientesEncontrados.map((cliente) => cliente.fuente))];
      const coincidencia = resultado.clientesEncontrados[0];
      mensaje = `RNC encontrado en ${fuentes.join(", ")}: ${coincidencia.nomcli} (#${coincidencia.codcli}).${resultado.dgii ? ` Razón social DGII: ${resultado.dgii.nombreEmpresa}.` : ""}`;
      tipoMensaje = "duplicado";
    } else if (resultado.dgii) {
      mensaje = `Razón social DGII: ${resultado.dgii.nombreEmpresa}${resultado.dgii.estatus ? ` · ${resultado.dgii.estatus}` : ""}`;
      tipoMensaje = "info";
    } else {
      mensaje = "RNC no encontrado en el padrón DGII.";
      tipoMensaje = "advertencia";
    }
  } else if (estado === "error") {
    mensaje = "No se pudo validar el RNC.";
    tipoMensaje = "advertencia";
  }

  return {
    estado,
    resultado,
    mensaje,
    tipoMensaje,
    validar,
    reiniciar,
    sugerirNombre,
  };
}
