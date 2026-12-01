import { solicitar } from "@/lib/http";
import { z } from "zod";
import {
  acercaDeSchema,
  catalogoItemSchema,
  componenteSchema,
  configuracionItemSchema,
  empresaSchema,
  fechaTasaSchema,
  nuevoPrecioSchema,
  opcionSchema,
  paginaCatalogoSchema,
  paginaSchema,
  permisosDeUsuarioSchema,
  productoPrecioSchema,
  resumenCambioPrecioSchema,
  tasaItbisSchema,
  usuarioPermisosSchema,
  type BanderaPermiso,
  type CambioConfiguracion,
  type CambioPrecioSolicitud,
  type EmpresaDatos,
  type Precios,
} from "./contracts";
import type { SolicitudCatalogo } from "./logic";

const vacio = z.unknown();

// ---------- Catálogos simples ----------
export const listarCatalogo = (clave: string, search: string, incluirAnulados: boolean, page: number, pageSize: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/catalogos/${clave}`, params: { search: search || undefined, incluirAnulados, page, pageSize }, signal }, paginaCatalogoSchema);

export const crearCatalogo = (clave: string, data: SolicitudCatalogo) =>
  solicitar({ method: "POST", url: `/api/catalogos/${clave}`, data }, catalogoItemSchema);

export const actualizarCatalogo = (clave: string, codigo: number, data: SolicitudCatalogo) =>
  solicitar({ method: "PUT", url: `/api/catalogos/${clave}/${codigo}`, data }, catalogoItemSchema);

export const anularCatalogo = (clave: string, codigo: number) =>
  solicitar({ method: "DELETE", url: `/api/catalogos/${clave}/${codigo}` }, vacio);

export const listarOpciones = (url: string, search?: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url, params: { search: search || undefined }, signal }, z.array(opcionSchema));

// ---------- 6 Componentes ----------
export const listarComponentes = (producto: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/catalogos/componentes/${producto}`, signal }, z.array(componenteSchema));

export const buscarProductosComponentes = (search: string, signal?: AbortSignal) =>
  listarOpciones("/api/catalogos/componentes/productos", search, signal);

export const crearComponente = (producto: number, componente: number, cantidad: number) =>
  solicitar({ method: "POST", url: "/api/catalogos/componentes", data: { producto, componente, cantidad } }, componenteSchema);

export const actualizarComponente = (producto: number, componente: number, cantidad: number) =>
  solicitar({ method: "PUT", url: `/api/catalogos/componentes/${producto}/${componente}`, data: { cantidad } }, componenteSchema);

export const eliminarComponente = (producto: number, componente: number) =>
  solicitar({ method: "DELETE", url: `/api/catalogos/componentes/${producto}/${componente}` }, vacio);

// ---------- 17 Configuración general ----------
export const listarConfiguracion = (signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/configuracion/general", signal }, z.array(configuracionItemSchema));

export const guardarConfiguracion = (cambios: CambioConfiguracion[]) =>
  solicitar({ method: "PUT", url: "/api/configuracion/general", data: { cambios } }, vacio);

// ---------- 16 Permisos ----------
export const listarUsuariosPermisos = (search?: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/permisos-usuarios", params: { search: search || undefined }, signal }, z.array(usuarioPermisosSchema));

export const obtenerPermisosUsuario = (codigo: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/permisos-usuarios/${codigo}`, signal }, permisosDeUsuarioSchema);

export const guardarPermisosUsuario = (
  codigo: number,
  programas: ({ codigo: number } & Record<BanderaPermiso, boolean>)[],
  otros: { numero: number; valor: boolean }[],
) => solicitar({ method: "PUT", url: `/api/permisos-usuarios/${codigo}`, data: { programas, otros } }, permisosDeUsuarioSchema);

// ---------- Utilitarios ----------
export const obtenerEmpresa = (signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/utilitarios/empresa", signal }, empresaSchema);

export const actualizarEmpresa = (datos: EmpresaDatos) =>
  solicitar({ method: "PUT", url: "/api/utilitarios/empresa", data: datos }, empresaSchema);

export const listarPrecios = (filtro: { departamento?: number; marca?: number; search?: string }, page: number, pageSize: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/utilitarios/cambio-precio/productos", params: { ...filtro, page, pageSize }, signal }, paginaSchema(productoPrecioSchema));

export const listarDepartamentosPrecio = (signal?: AbortSignal) => listarOpciones("/api/utilitarios/cambio-precio/departamentos", undefined, signal);
export const listarMarcasPrecio = (signal?: AbortSignal) => listarOpciones("/api/utilitarios/cambio-precio/marcas", undefined, signal);

export const previsualizarCambioPrecio = (data: CambioPrecioSolicitud) =>
  solicitar({ method: "POST", url: "/api/utilitarios/cambio-precio/vista-previa", data }, resumenCambioPrecioSchema);

export const aplicarCambioPrecio = (data: CambioPrecioSolicitud) =>
  solicitar({ method: "POST", url: "/api/utilitarios/cambio-precio/aplicar", data }, resumenCambioPrecioSchema);

export const actualizarPrecioProducto = (codigo: number, precios: Precios) =>
  solicitar({ method: "PUT", url: `/api/utilitarios/cambio-precio/productos/${codigo}`, data: precios }, nuevoPrecioSchema);

export const obtenerFechaTasa = (signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/utilitarios/fecha-tasa", signal }, fechaTasaSchema);

export const guardarFechaTasa = (fechaProcesos: string, tasaDolar: number) =>
  solicitar({ method: "PUT", url: "/api/utilitarios/fecha-tasa", data: { fechaProcesos, tasaDolar } }, fechaTasaSchema);

export const listarTasasItbis = (signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/utilitarios/tasas-itbis", signal }, z.array(tasaItbisSchema));

export const guardarTasaItbis = (numero: number | null, data: { desde: string; hasta: string; tasa1: number; tasa2: number }) =>
  solicitar(
    numero === null
      ? { method: "POST", url: "/api/utilitarios/tasas-itbis", data }
      : { method: "PUT", url: `/api/utilitarios/tasas-itbis/${numero}`, data },
    tasaItbisSchema,
  );

export const obtenerAcercaDe = (signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/utilitarios/acerca-de", signal }, acercaDeSchema);
