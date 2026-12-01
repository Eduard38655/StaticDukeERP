import type { FiltroReporte } from "./cxpBancosApi";

export type GrupoReportes = "cxp" | "bancos" | "caja";

export interface ModoReporte {
  valor: string;
  texto: string;
  /** FRX legacy (C:\Sistema_SPS\Reports) que reproduce este formato. */
  frx: string[];
  /** El formato exige el número de documento. */
  requiereNumero?: boolean;
}

export interface DefinicionReporte {
  id: string;
  grupo: GrupoReportes;
  codigo: number;
  /** Códigos legacy alternativos que también dan acceso (AlternativeCodes del API). */
  alternativos?: number[];
  titulo: string;
  ruta: string;
  modos: ModoReporte[];
  /** true: rango obligatorio; "opcional": fecha inicial opcional + fecha de corte; false: solo fecha de corte. */
  rango: boolean | "opcional";
  /** Oculta la fecha final / de corte (listados de maestros y documentos por número). */
  sinFecha?: boolean;
  suplidor?: boolean | "requerido";
  cuenta?: boolean;
  tipoNota?: boolean;
  orden?: boolean;
  /** Etiqueta del número de documento; «requerido» si todos los formatos lo exigen. */
  numero?: { etiqueta: string; requerido?: boolean };
}

/** Reportes legacy (FRX cxprep*, banrep* y cajrep*), cada uno con su código de permiso de invdbfprogramas. */
export const reportes: DefinicionReporte[] = [
  {
    id: "suplidores", grupo: "cxp", codigo: 119, titulo: "Suplidores", ruta: "/api/cxp/reports/suppliers", rango: false, sinFecha: true, orden: true,
    modos: [
      { valor: "listado", texto: "Listado de suplidores", frx: ["cxprepsuplidores001"] },
      { valor: "datos", texto: "Suplidores y datos generales", frx: ["cxprepsuplidores002"] },
      { valor: "plantilla", texto: "Plantilla de suplidores", frx: ["cxprepsuplidores003"] },
    ],
  },
  {
    id: "registros", grupo: "cxp", codigo: 73, titulo: "Registros de facturas", ruta: "/api/cxp/reports/invoice-records", rango: true, suplidor: true,
    modos: [
      { valor: "detalle", texto: "Listado con totales por tipo de gasto", frx: ["CXPREPREGISTROS001", "cxprepregistros001_02"] },
      { valor: "suplidor", texto: "Agrupado por suplidor", frx: ["CXPREPREGISTROS001"] },
    ],
  },
  {
    id: "pendientes", grupo: "cxp", codigo: 74, titulo: "Facturas pendientes / balance a fecha", ruta: "/api/cxp/reports/pending", rango: "opcional", suplidor: true,
    modos: [
      { valor: "detalle", texto: "Detallado por suplidor", frx: ["cxprepcxp001", "cxprepbalancefecha002"] },
      { valor: "resumen", texto: "Resumido por suplidor", frx: ["cxprepcxp003", "cxprepcxp004", "cxprepbalancefecha001"] },
      { valor: "antiguedad", texto: "Antigüedad de saldos (con %)", frx: ["cxprepcxp002", "cxprepbalancefecha003", "cxprepantigueda001"] },
      { valor: "estado", texto: "Estado de cuentas (monto y balance)", frx: ["cxprepantigueda002"] },
    ],
  },
  {
    id: "estado", grupo: "cxp", codigo: 74, alternativos: [119], titulo: "Estado de cuenta de suplidor", ruta: "/api/cxp/reports/statement", rango: true, suplidor: "requerido",
    modos: [{ valor: "estado", texto: "Estado de cuentas", frx: ["cxprepestado001"] }],
  },
  {
    id: "historial", grupo: "cxp", codigo: 74, alternativos: [119, 79, 80], titulo: "Historial de suplidor", ruta: "/api/cxp/reports/supplier-history", rango: true, suplidor: "requerido",
    modos: [
      { valor: "estado", texto: "Estado de cuentas", frx: ["cxprephistorialsuplidor001"] },
      { valor: "pendientes", texto: "Cuentas por pagar (al corte)", frx: ["cxprephistorialsuplidor002"] },
      { valor: "pagos", texto: "Pagos de facturas", frx: ["cxprephistorialsuplidor003"] },
      { valor: "registros", texto: "Registro de facturas", frx: ["cxprephistorialsuplidor004"] },
    ],
  },
  {
    id: "movimientosSuplidor", grupo: "cxp", codigo: 74, alternativos: [119], titulo: "Movimientos por suplidor", ruta: "/api/cxp/reports/supplier-movements", rango: true, suplidor: true,
    modos: [{ valor: "movimientos", texto: "Movimientos por suplidor", frx: ["cxprepmovimientos_suplidor001"] }],
  },
  {
    id: "movimientosFactura", grupo: "cxp", codigo: 74, alternativos: [79], titulo: "Movimientos por factura", ruta: "/api/cxp/reports/invoice-movements", rango: false, sinFecha: true,
    numero: { etiqueta: "Factura (registro CxP)", requerido: true },
    modos: [{ valor: "movimientos", texto: "Movimientos por factura CxP", frx: ["cxprepmovimientos001"], requiereNumero: true }],
  },
  {
    id: "pagos", grupo: "cxp", codigo: 75, titulo: "Pagos de facturas", ruta: "/api/cxp/reports/payments", rango: true, suplidor: true,
    modos: [
      { valor: "listado", texto: "Listado", frx: ["cxpreppagos001"] },
      { valor: "detallado", texto: "Detallado", frx: ["cxpreppagos002"] },
      { valor: "suplidor", texto: "Por suplidor", frx: ["cxpreppagos003"] },
    ],
  },
  {
    id: "notas", grupo: "cxp", codigo: 76, titulo: "Notas de débito / crédito", ruta: "/api/cxp/reports/notes", rango: true, suplidor: true, tipoNota: true,
    modos: [
      { valor: "listado", texto: "Listado", frx: ["cxprepdebcre001"] },
      { valor: "detallado", texto: "Detallado", frx: ["cxprepdebcre002"] },
    ],
  },
  {
    id: "egresos", grupo: "cxp", codigo: 82, alternativos: [71], titulo: "Egresos y pagos adelantados", ruta: "/api/cxp/reports/expenses", rango: true, suplidor: true,
    modos: [
      { valor: "egresos", texto: "Recibos de egresos", frx: ["cxprepEGRESOS001"] },
      { valor: "adelantos", texto: "Pagos adelantados", frx: ["cxpreppagoadelantado001"] },
    ],
  },
  {
    id: "movimientos", grupo: "bancos", codigo: 429, titulo: "Movimientos bancarios", ruta: "/api/banks/reports/movements", rango: true, cuenta: true,
    modos: [
      { valor: "detalle", texto: "Detallado con acumulado", frx: ["banrepregistros001", "banrepregistros005"] },
      { valor: "ncf", texto: "Por NCF", frx: ["banrepregistros002"] },
      { valor: "resumen", texto: "Resumen por tipo", frx: ["banrepregistros003"] },
      { valor: "cuentas", texto: "Resumen por cuenta", frx: ["banrepregistros004"] },
    ],
  },
  {
    id: "solicitudes", grupo: "bancos", codigo: 451, titulo: "Solicitudes de cheques", ruta: "/api/banks/reports/check-requests", rango: true, cuenta: true,
    modos: [
      { valor: "listado", texto: "Listado", frx: ["banrepsolicitud001"] },
      { valor: "cuenta", texto: "Por cuentas", frx: ["banrepsolicitud002"] },
    ],
  },
  {
    id: "cheques", grupo: "bancos", codigo: 452, titulo: "Cheques", ruta: "/api/banks/reports/checks", rango: true, cuenta: true,
    modos: [
      { valor: "listado", texto: "Listado", frx: ["banrepCHEQUES001"] },
      { valor: "cuenta", texto: "Por cuentas", frx: ["banrepcheques002"] },
      { valor: "conceptos", texto: "Cheques y conceptos", frx: ["banrepcheques003"] },
    ],
  },
  {
    id: "gastosCaja", grupo: "caja", codigo: 72, titulo: "Gastos de caja chica", ruta: "/api/petty-cash/reports/expenses", rango: true,
    modos: [
      { valor: "listado", texto: "Listado", frx: ["cajrepgastos001"] },
      { valor: "detallado", texto: "Detallado", frx: ["cajrepgastos002"] },
    ],
  },
  {
    id: "registrosCaja", grupo: "caja", codigo: 72, titulo: "Registros de facturas de caja chica", ruta: "/api/petty-cash/reports/invoices", rango: true, suplidor: true,
    modos: [
      { valor: "listado", texto: "Listado", frx: ["cajrepregistros001"] },
      { valor: "detallado", texto: "Detallado con totales por gasto", frx: ["cajrepregistros002"] },
      { valor: "retenciones", texto: "Con retenciones", frx: ["cajrepregistros003"] },
      { valor: "gastos", texto: "Gastos por factura", frx: ["cajrepregistros004"] },
    ],
  },
  {
    id: "reposiciones", grupo: "caja", codigo: 72, titulo: "Reposiciones de caja chica", ruta: "/api/petty-cash/reports/replenishments", rango: true, cuenta: true,
    modos: [
      { valor: "listado", texto: "Listado", frx: ["cajreprEPOSICION001"] },
      { valor: "detallado", texto: "Detallado", frx: ["cajreprEPOSICION002"] },
    ],
  },
  {
    id: "notasCaja", grupo: "caja", codigo: 72, titulo: "Notas de crédito de caja chica", ruta: "/api/petty-cash/reports/credit-notes", rango: true, suplidor: true,
    numero: { etiqueta: "Número de nota (opcional)" },
    modos: [{ valor: "nota", texto: "Nota de crédito", frx: ["cajrepdebcre01"] }],
  },
  {
    id: "gastosMenores", grupo: "caja", codigo: 72, titulo: "Gastos menores (CxP)", ruta: "/api/cxp/reports/minor-expenses", rango: true,
    numero: { etiqueta: "Número de gasto" },
    modos: [
      { valor: "listado", texto: "Listado de gastos menores", frx: ["cxprepmenores001"] },
      { valor: "comprobante", texto: "Comprobante de gasto menor", frx: ["cxprepmenores01"], requiereNumero: true },
    ],
  },
];

/** Todos los FRX cubiertos por la web (para trazabilidad y pruebas). */
export const frxCubiertos = (): string[] => [...new Set(reportes.flatMap((r) => r.modos.flatMap((m) => m.frx)))];

export const modoActual = (definicion: DefinicionReporte, modo?: string): ModoReporte =>
  definicion.modos.find((m) => m.valor === modo) ?? definicion.modos[0];

/** Valida los filtros antes de llamar al API; devuelve el mensaje o null. */
export function errorFiltroReporte(definicion: DefinicionReporte, filtro: FiltroReporte): string | null {
  const modo = modoActual(definicion, filtro.modo);
  if (definicion.suplidor === "requerido" && !filtro.suplidor) return "Seleccione el suplidor.";
  if ((definicion.numero?.requerido || modo.requiereNumero) && !filtro.numero?.trim()) return `Indique ${definicion.numero?.etiqueta.toLowerCase() ?? "el número"}.`;
  if (definicion.rango === true && modo.requiereNumero !== true && (!filtro.desde || !filtro.hasta)) return "Indique la fecha inicial y final.";
  if (filtro.desde && filtro.hasta && filtro.desde > filtro.hasta) return "La fecha inicial no puede ser posterior a la final.";
  return null;
}

/** Filtro que se envía: solo los campos que el reporte usa. */
export function filtroParaEnviar(definicion: DefinicionReporte, filtro: FiltroReporte, desdeOpcional: string): FiltroReporte {
  const modo = modoActual(definicion, filtro.modo);
  return {
    ...filtro,
    modo: modo.valor,
    desde: definicion.rango === true ? filtro.desde : definicion.rango === "opcional" && desdeOpcional ? desdeOpcional : undefined,
    hasta: definicion.sinFecha ? undefined : filtro.hasta,
    suplidor: definicion.suplidor ? filtro.suplidor : undefined,
    cuenta: definicion.cuenta ? filtro.cuenta : undefined,
    tipo: definicion.tipoNota ? filtro.tipo : undefined,
    orden: definicion.orden ? filtro.orden : undefined,
    numero: definicion.numero && filtro.numero?.trim() ? filtro.numero.trim().toUpperCase() : undefined,
  };
}
