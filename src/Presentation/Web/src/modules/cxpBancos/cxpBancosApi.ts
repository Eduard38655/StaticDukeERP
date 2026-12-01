import { z } from "zod";
import { solicitar } from "@/lib/http";

// Contratos de /api/cxp/procesos, /api/banks/procesos y reportes CxP/Bancos (DukeERP.Api).

const texto = z.string().nullable().optional().transform((value) => value ?? "");
const numero = z.number();
const fecha = z.string();

export const documentoGuardadoSchema = z.object({
  numero: z.string(),
  numeroEntrada: z.string().nullable().optional(),
  registroBanco: z.number().nullable().optional(),
  advertencia: z.string().nullable().optional(),
});
export type DocumentoGuardado = z.infer<typeof documentoGuardadoSchema>;

const catalogoSchema = z.object({ codigo: z.string(), descripcion: texto });
export type CatalogoItem = z.infer<typeof catalogoSchema>;

export const contextoSchema = z.object({
  sucursales: z.array(catalogoSchema),
  monedas: z.array(z.object({ codigo: numero, descripcion: texto, abreviatura: texto, tasa: numero })),
  gastos: z.array(catalogoSchema),
  conceptos: z.array(catalogoSchema),
  tiposRetencion: z.array(catalogoSchema),
  tiposEntrada: z.array(catalogoSchema),
  cuentasBanco: z.array(z.object({
    codigo: numero, numero: texto, banco: texto, descripcion: texto, cuentaContable: texto, ultimoCheque: numero,
  })),
  tiposMovimiento: z.array(z.object({
    codigo: numero, descripcion: texto, funcion: numero, abreviatura: texto, tipoEntrada: texto, cuentaContable: texto,
  })),
});
export type CxpContexto = z.infer<typeof contextoSchema>;

const cuentaContableSchema = z.object({ codigo: z.string(), descripcion: texto });
export type CuentaContable = z.infer<typeof cuentaContableSchema>;

export const suplidorResumenSchema = z.object({
  codigo: numero, nombre: texto, rnc: texto, direccion: texto, telefono: texto, cuentaContable: texto, cuentaGasto: texto,
  gasto: numero, balance: numero, balanceAdelantos: numero,
});
export type SuplidorResumen = z.infer<typeof suplidorResumenSchema>;

export const facturaPendienteSchema = z.object({
  registro: z.string(), fecha, vencimiento: fecha.nullable().optional(), referencia: texto, ncf: texto,
  total: numero, itbis: numero, balance: numero, moneda: numero,
});
export type FacturaPendiente = z.infer<typeof facturaPendienteSchema>;

export const adelantoSchema = z.object({ numero: z.string(), fecha, concepto: texto, total: numero, balance: numero, moneda: numero });
export type AdelantoPendiente = z.infer<typeof adelantoSchema>;

const montosSchema = z.object({ gravado: numero, exento: numero, isc: numero, otros: numero, propina: numero, itbis: numero });
export type MontosFiscales = z.infer<typeof montosSchema>;

export const registroDetalleSchema = z.object({
  numero: z.string(), fecha, vencimiento: fecha.nullable().optional(), referencia: texto, suplidor: numero, nombreSuplidor: texto,
  tipoGasto: numero, concepto: numero, ncf: texto, ncfInformal: z.boolean(), sucursal: numero, moneda: numero, tasa: numero,
  total: numero, itbis: numero, balance: numero, retencionIsr: numero, retencionItbis: numero, tipoRetencion: numero,
  itbisAlCosto: z.boolean(), itbisProporcionalidad: z.boolean(), servicios: montosSchema, bienes: montosSchema,
  nota1: texto, nota2: texto, nota3: texto, nulo: numero, numeroEntrada: texto, tieneAplicaciones: z.boolean(),
});
export type RegistroDetalle = z.infer<typeof registroDetalleSchema>;

export const pagoResumenSchema = z.object({
  numero: z.string(), fecha, suplidor: numero, nombreSuplidor: texto, total: numero, descuento: numero, retencionIsr: numero,
  retencionItbis: numero, efectivo: numero, cheque: numero, transferencia: numero, tarjeta: numero, numeroCheque: numero,
  registroBanco: numero, numeroEntrada: texto, moneda: texto, nulo: numero,
});
export type PagoResumen = z.infer<typeof pagoResumenSchema>;

export const pagoDetalleSchema = z.object({
  pago: pagoResumenSchema, nota: texto, cuenta: texto, banco: texto,
  lineas: z.array(z.object({
    registro: z.string(), fecha: fecha.nullable().optional(), referencia: texto, ncf: texto, totalFactura: numero, monto: numero,
    descuento: numero, retencionItbis: numero, retencionIsr: numero,
  })),
});
export type PagoDetalle = z.infer<typeof pagoDetalleSchema>;

const paginaPagosSchema = z.object({
  items: z.array(pagoResumenSchema), page: numero, pageSize: numero, totalItems: numero, totalPages: numero,
});

export const conciliacionSchema = z.object({
  cuenta: numero, numeroCuenta: texto, banco: texto, fechaAnterior: fecha.nullable().optional(), balanceAnterior: numero,
  balanceLibro: numero,
  movimientos: z.array(z.object({
    registro: numero, fecha, numeroCheque: numero, tipo: numero, abreviatura: texto, descripcion: texto, debito: numero,
    credito: numero, estado: texto,
  })),
});
export type ConciliacionPreparada = z.infer<typeof conciliacionSchema>;

const valorReporte = z.union([z.string(), z.number(), z.boolean(), z.null()]);
/** Pie de grupo o de reporte (bandas «group footer» / «summary» del FRX); tipo «moneda» o «porcentaje». */
const pieSchema = z.array(z.object({ etiqueta: z.string(), valor: z.number(), tipo: z.string().optional().default("moneda") })).optional().default([]);
const grupoReporteSchema = z.object({
  titulo: texto, subtitulo: texto, filas: z.array(z.record(z.string(), valorReporte)),
  totales: z.record(z.string(), z.number()), conteo: numero, pie: pieSchema,
});
export const reporteSchema = z.object({
  codigo: z.string(),
  titulo: z.string(),
  subtitulo: texto,
  /** FRX legacy que reproduce el formato (trazabilidad). */
  formato: texto,
  columnas: z.array(z.object({ clave: z.string(), titulo: z.string(), tipo: z.string(), total: z.boolean() })),
  grupos: z.array(grupoReporteSchema),
  totales: z.record(z.string(), z.number()),
  conteo: numero,
  resumen: z.array(grupoReporteSchema),
  pie: pieSchema,
});
export type ReporteTabular = z.infer<typeof reporteSchema>;

// ---------- Entradas ----------

export interface LineaContable { cuenta: string; debito: number; credito: number }
export interface AsientoContable { tipoEntrada: string; lineas: LineaContable[] }
export interface MovimientoPago { cuenta: number; tipoMovimiento: number; beneficiario: string; concepto: string }

export interface RegistroFacturaInput {
  fecha: string; vencimiento: string; referencia: string; suplidor: number; tipoGasto: number; concepto: number;
  ncf: string; tipoNcf: string; ncfInformal: boolean; ncfPagoExterior: boolean; sucursal: number; moneda: number; tasa: number;
  retencionIsr: number; retencionItbis: number; tipoRetencion: number; itbisAlCosto: boolean; itbisProporcionalidad: boolean;
  servicios: MontosFiscales; bienes: MontosFiscales; nota1: string; nota2: string; nota3: string; compras: string[];
  asiento: AsientoContable | null;
}

export interface PagoFacturasInput {
  fecha: string; suplidor: number; numeroSolicitud: string; sucursal: number; moneda: number; tasa: number;
  efectivo: number; cheque: number; tarjeta: number; transferencia: number; tipoRetencion: number; nota: string;
  facturas: { registro: string; monto: number; descuento: number; retencionItbis: number; retencionIsr: number }[];
  banco: MovimientoPago | null; asiento: AsientoContable | null;
}

export interface NotaDebCreInput {
  fecha: string; tipo: 1 | 2; suplidor: number; concepto: string; ncf: string; referencia: string; sucursal: number;
  moneda: number; tasa: number; facturas: { registro: string; monto: number; itbis: number }[]; asiento: AsientoContable | null;
}

export interface EgresoInput {
  fecha: string; beneficiario: string; concepto: string; comentario: string; referencia: string; sucursal: number; moneda: number;
  tasa: number; efectivo: number; cheque: number; tarjeta: number; transferencia: number; facturaCertificada: boolean;
  asiento: AsientoContable | null;
}

export interface SolicitudChequeInput {
  fecha: string; suplidor: number; beneficiario: string; concepto: string; cuenta: number; sucursal: number; total: number;
  retencionIsr: number; retencionItbis: number;
  facturas: { registro: string; referencia: string; monto: number; descuento: number; retencionItbis: number; retencionIsr: number }[];
  asiento: AsientoContable | null;
}

export interface MovimientoBancarioInput {
  fecha: string; cuenta: number; tipo: number; monto: number; descripcion: string; nota1: string; nota2: string; nota3: string;
  ncf: string; ncfModificado: string; suplidor: number; sucursal: number; tasa: number; retencionIsr: number; retencionItbis: number;
  capital: number; interes: number; comision: number; chequeEndosado: boolean; numeroSolicitud: string; conceptosCheque: string[];
  asiento: AsientoContable | null;
}

export interface ConciliacionInput {
  cuenta: number; fecha: string; balanceBanco: number; sucursal: number; lineas: { registro: number; conciliado: boolean }[];
}

export interface CancelacionInput { motivo: string; fecha?: string }

const cxp = "/api/cxp/procesos";
const bancos = "/api/banks/procesos";

export const obtenerContexto = (signal?: AbortSignal) => solicitar({ method: "GET", url: `${cxp}/contexto`, signal }, contextoSchema);
export const buscarCuentasContables = (search: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${cxp}/cuentas-contables`, params: { search }, signal }, z.array(cuentaContableSchema));
export const obtenerSuplidor = (codigo: number, moneda = 1, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${cxp}/suplidores/${codigo}`, params: { moneda }, signal }, suplidorResumenSchema);
export const obtenerFacturasPendientes = (codigo: number, moneda = 1, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${cxp}/suplidores/${codigo}/facturas-pendientes`, params: { moneda }, signal }, z.array(facturaPendienteSchema));
export const obtenerFacturasSuplidor = (codigo: number, moneda = 1, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${cxp}/suplidores/${codigo}/facturas`, params: { moneda }, signal }, z.array(facturaPendienteSchema));
export const obtenerAdelantos = (codigo: number, moneda = 1, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${cxp}/suplidores/${codigo}/adelantos`, params: { moneda }, signal }, z.array(adelantoSchema));
export const obtenerRegistro = (numeroRegistro: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${cxp}/registros/${encodeURIComponent(numeroRegistro)}`, signal }, registroDetalleSchema);

const guardar = (method: "POST" | "PUT", url: string, data: unknown) => solicitar({ method, url, data }, documentoGuardadoSchema);

export const crearRegistro = (data: RegistroFacturaInput) => guardar("POST", `${cxp}/registros`, data);
export const modificarRegistro = (numeroRegistro: string, data: RegistroFacturaInput) =>
  guardar("PUT", `${cxp}/registros/${encodeURIComponent(numeroRegistro)}`, data);
export const cancelarRegistro = (numeroRegistro: string, data: CancelacionInput) =>
  guardar("POST", `${cxp}/registros/${encodeURIComponent(numeroRegistro)}/cancel`, data);

export const obtenerPagos = (params: { search?: string; suplidor?: number; desde?: string; hasta?: string; page?: number; pageSize?: number }, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${cxp}/pagos`, params, signal }, paginaPagosSchema);
export const obtenerPago = (numeroPago: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${cxp}/pagos/${encodeURIComponent(numeroPago)}`, signal }, pagoDetalleSchema);
export const crearPago = (data: PagoFacturasInput) => guardar("POST", `${cxp}/pagos`, data);
export const cancelarPago = (numeroPago: string, data: CancelacionInput) =>
  guardar("POST", `${cxp}/pagos/${encodeURIComponent(numeroPago)}/cancel`, data);

export const crearNota = (data: NotaDebCreInput) => guardar("POST", `${cxp}/notas`, data);
export const cancelarNota = (numeroNota: string, data: CancelacionInput) =>
  guardar("POST", `${cxp}/notas/${encodeURIComponent(numeroNota)}/cancel`, data);

export const crearEgreso = (data: EgresoInput) => guardar("POST", `${cxp}/egresos`, data);
export const modificarEgreso = (numeroEgreso: string, data: EgresoInput) =>
  guardar("PUT", `${cxp}/egresos/${encodeURIComponent(numeroEgreso)}`, data);
export const cancelarEgreso = (numeroEgreso: string, data: CancelacionInput) =>
  guardar("POST", `${cxp}/egresos/${encodeURIComponent(numeroEgreso)}/cancel`, data);

export const crearMovimientoBancario = (data: MovimientoBancarioInput) => guardar("POST", `${bancos}/movimientos`, data);
export const modificarMovimientoBancario = (registro: number, data: MovimientoBancarioInput) => guardar("PUT", `${bancos}/movimientos/${registro}`, data);
export const cancelarMovimientoBancario = (registro: number, data: CancelacionInput) =>
  guardar("POST", `${bancos}/movimientos/${registro}/cancel`, data);
export const crearCheque = (data: MovimientoBancarioInput) => guardar("POST", `${bancos}/cheques`, data);

export const crearSolicitudCheque = (data: SolicitudChequeInput) => guardar("POST", `${bancos}/solicitudes`, data);
export const cancelarSolicitudCheque = (numeroSolicitud: string, data: CancelacionInput) =>
  guardar("POST", `${bancos}/solicitudes/${encodeURIComponent(numeroSolicitud)}/cancel`, data);

export const prepararConciliacion = (cuenta: number, fechaCorte: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${bancos}/conciliacion/preparar`, params: { cuenta, fecha: fechaCorte }, signal }, conciliacionSchema);
export const crearConciliacion = (data: ConciliacionInput) => guardar("POST", `${bancos}/conciliacion`, data);

export interface FiltroReporte {
  desde?: string; hasta?: string; suplidor?: number; tipoSuplidor?: number; gasto?: number; moneda?: number; cuenta?: number;
  tipo?: number; modo?: string; search?: string; incluirNulos?: boolean; orden?: string; numero?: string;
}

export const obtenerReporte = (ruta: string, filtro: FiltroReporte, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: ruta, params: limpiarFiltro(filtro), signal }, reporteSchema);

export function limpiarFiltro(filtro: FiltroReporte): Record<string, string | number | boolean> {
  return Object.fromEntries(
    Object.entries(filtro).filter(([, value]) => value !== undefined && value !== null && value !== "" && !(typeof value === "number" && Number.isNaN(value))),
  ) as Record<string, string | number | boolean>;
}
