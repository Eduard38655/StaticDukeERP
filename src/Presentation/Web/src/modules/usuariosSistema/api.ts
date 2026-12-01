import { solicitar } from "@/lib/http";
import { z } from "zod";
import { paginaEventosSchema, usuarioSistemaSchema, type EstadoFiltro, type FiltroAuditoria } from "./contracts";
import { rangoUtc } from "./logic";

const base = "/api/system-users";

export const listarUsuariosSistema = (search: string, estado: EstadoFiltro, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: base, params: { search: search.trim() || undefined, estado }, signal }, z.array(usuarioSistemaSchema));

export const crearUsuarioSistema = (codigo: number, usuario: string, claveTemporal: string, confirmacion: string) =>
  solicitar({ method: "POST", url: base, data: { codigo, usuario: usuario.trim() || null, claveTemporal, confirmacion } }, usuarioSistemaSchema);

export const restablecerClave = (codigo: number, claveTemporal: string, confirmacion: string) =>
  solicitar({ method: "POST", url: `${base}/${codigo}/reset-password`, data: { claveTemporal, confirmacion } }, usuarioSistemaSchema);

export type AccionCuenta = "lock" | "unlock" | "revoke-sessions";

export const ejecutarAccionCuenta = (codigo: number, accion: AccionCuenta) =>
  solicitar({ method: "POST", url: `${base}/${codigo}/${accion}` }, usuarioSistemaSchema);

export const listarAuditoria = (filtro: FiltroAuditoria, pageSize: number, signal?: AbortSignal) => {
  const rango = rangoUtc(filtro.desde, filtro.hasta);
  return solicitar({
    method: "GET",
    url: `${base}/audit`,
    params: {
      codigo: filtro.codigo || undefined,
      evento: filtro.evento || undefined,
      desde: rango.desde,
      hasta: rango.hasta,
      page: filtro.page,
      pageSize,
    },
    signal,
  }, paginaEventosSchema);
};
