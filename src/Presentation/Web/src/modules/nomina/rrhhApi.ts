import { z } from "zod";
import { solicitar } from "@/lib/http";

// Contratos de /api/payroll/hr (HumanResourcesController). Ver specs/migration/rrhh-spec.md.
const base = "/api/payroll/hr";
const fecha = z.string();

const lista = <T extends z.ZodTypeAny>(item: T) => z.object({ disponible: z.boolean(), tabla: z.string(), registros: z.array(item) });

export const disponibilidadSchema = z.object({ proceso: z.string(), procedimiento: z.string(), tabla: z.string(), disponible: z.boolean() });
export type Disponibilidad = z.infer<typeof disponibilidadSchema>;

export const derechoSchema = z.object({
  codigoEmpleado: z.number(),
  nombreEmpleado: z.string(),
  fechaIngreso: fecha,
  aLaFecha: fecha,
  aniosServicio: z.number(),
  mesesServicio: z.number(),
  diasCorrespondientes: z.number(),
  anoVacaciones: z.number(),
  inicioDevengado: fecha,
  finalDevengado: fecha,
  sueldoMensual: z.number(),
  sueldoDiario: z.number(),
  montoEstimado: z.number(),
  regla: z.string(),
});
export type DerechoVacaciones = z.infer<typeof derechoSchema>;

export const solicitudSchema = z.object({
  registro: z.number(),
  fechaSolicitud: fecha,
  codigoEmpleado: z.number(),
  nombreEmpleado: z.string(),
  anoVacaciones: z.number(),
  fechaInicio: fecha,
  fechaFinal: fecha,
  diasSolicitados: z.number(),
  trabajaVacaciones: z.string(),
  observaciones: z.string(),
  aprobada: z.number(),
  autorizadoPor: z.number(),
  nulo: z.number(),
});
export type SolicitudVacaciones = z.infer<typeof solicitudSchema>;

export interface SolicitudInput {
  fechaSolicitud: string;
  codigoEmpleado: number;
  anoVacaciones: number;
  fechaInicio: string;
  fechaFinal: string;
  diasSolicitados: number;
  trabajaVacaciones: string;
  observaciones: string;
}

export const registroVacacionesSchema = z.object({
  registro: z.number(),
  fecha,
  numeroSolicitud: z.number(),
  codigoEmpleado: z.number(),
  nombreEmpleado: z.string(),
  balanceAcumulado: z.number(),
  ultimoSalario: z.number(),
  inicioDevengado: fecha,
  finalDevengado: fecha,
  sueldoMensual: z.number(),
  sueldoDiario: z.number(),
  diasVacaciones: z.number(),
  montoVacaciones: z.number(),
  diasPrevios: z.number(),
  diasPosterior: z.number(),
  fechaPago: fecha,
  nulo: z.number(),
});
export type RegistroVacaciones = z.infer<typeof registroVacacionesSchema>;

export interface RegistroVacacionesInput {
  fecha: string;
  numeroSolicitud: number;
  fechaPago: string;
  diasPrevios: number;
  diasPosterior: number;
}

export const tiposNovedad = ["licencias", "permisos", "ausencias", "capacitaciones"] as const;
export type TipoNovedad = (typeof tiposNovedad)[number];

export const novedadSchema = z.object({
  registro: z.number(),
  tipo: z.union([z.string(), z.number()]),
  codigoEmpleado: z.number(),
  nombreEmpleado: z.string(),
  descripcion: z.string(),
  fechaInicio: fecha,
  fechaFinal: fecha,
  dias: z.number(),
  horas: z.number(),
  centroEstudios: z.string(),
  idTipo: z.number(),
  fechaAusencia: fecha.nullable(),
  medioDia: z.number(),
  notificadoPor: z.string(),
  nota: z.string(),
  nulo: z.number(),
});
export type Novedad = z.infer<typeof novedadSchema>;

export interface NovedadInput {
  codigoEmpleado: number;
  descripcion: string;
  fechaInicio: string;
  fechaFinal: string;
  dias: number;
  horas: number;
  centroEstudios: string;
  idTipo: number;
  fechaAusencia: string | null;
  medioDia: number;
  notificadoPor: string;
  nota: string;
}

export const cambioSueldoSchema = z.object({
  registro: z.number(),
  codigoEmpleado: z.number(),
  nombreEmpleado: z.string(),
  sueldoActual: z.number(),
  nuevoSueldo: z.number(),
  autorizadoPor: z.number(),
  motivo: z.string(),
  fechaRegistro: fecha,
  nulo: z.number(),
});
export type CambioSueldo = z.infer<typeof cambioSueldoSchema>;

export const salidaSchema = z.object({
  codigoEmpleado: z.number(),
  nombreEmpleado: z.string(),
  cedula: z.string(),
  cargo: z.string(),
  departamento: z.string(),
  telefono: z.string(),
  fechaIngreso: fecha,
  fechaSalida: fecha.nullable(),
  motivo: z.string(),
  sueldo: z.number(),
  nulo: z.number(),
});
export type SalidaEmpleado = z.infer<typeof salidaSchema>;

export const balanceEmpleadoSchema = z.object({
  codigoEmpleado: z.number(),
  nombreEmpleado: z.string(),
  balanceFicha: z.number(),
  balanceProcedimiento: z.number(),
  balancePrestamosActivos: z.number(),
  cuota: z.number(),
});
export type BalanceEmpleado = z.infer<typeof balanceEmpleadoSchema>;

export interface CobroInput {
  fecha: string;
  codigoEmpleado: number;
  referencia: string;
  efectivo: number;
  cheque: number;
  tarjeta: number;
  lineas: { numeroPrestamo: string; monto: number }[];
}

export const regaliaSchema = z.object({
  codigoEmpleado: z.number(),
  nombreEmpleado: z.string(),
  cedula: z.string(),
  cargo: z.string(),
  departamento: z.string(),
  fechaIngreso: fecha,
  sueldoActual: z.number(),
  nominas: z.number(),
  devengado: z.number(),
  regalia: z.number(),
  nulo: z.number(),
});
export type RegaliaEmpleado = z.infer<typeof regaliaSchema>;

export const reciboRegaliaSchema = z.object({
  numeroNomina: z.number(),
  fechaInicial: fecha,
  fechaFinal: fecha,
  nomreg: z.number(),
  codigoEmpleado: z.number(),
  nombreEmpleado: z.string(),
  cedula: z.string(),
  cargo: z.string(),
  departamento: z.string(),
  fechaIngreso: fecha,
  sueldo: z.number(),
  monto: z.number(),
});
export type ReciboRegalia = z.infer<typeof reciboRegaliaSchema>;

export const resultadoSchema = z.object({ registro: z.number(), numero: z.string() });

const limpio = <T extends Record<string, unknown>>(params: T) =>
  Object.fromEntries(Object.entries(params).filter(([, valor]) => valor !== undefined && valor !== null && valor !== ""));

export const rrhhApi = {
  disponibilidad: (signal?: AbortSignal) => solicitar({ method: "GET", url: `${base}/availability`, signal }, z.array(disponibilidadSchema)),

  derecho: (empleado: number, aLaFecha?: string, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/vacations/entitlement/${empleado}`, params: limpio({ aLaFecha }), signal }, derechoSchema),
  solicitudes: (filtro: { codigoEmpleado?: number; soloPendientes?: boolean }, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/vacations/requests`, params: limpio(filtro), signal }, lista(solicitudSchema)),
  guardarSolicitud: (registro: number | null, data: SolicitudInput) =>
    solicitar({ method: registro ? "PUT" : "POST", url: registro ? `${base}/vacations/requests/${registro}` : `${base}/vacations/requests`, data }, resultadoSchema),
  aprobar: (registro: number, data: { fechaAprobacion: string; autorizadoPor: number; observaciones: string }) =>
    solicitar({ method: "POST", url: `${base}/vacations/requests/${registro}/approve`, data }, resultadoSchema),
  registrosVacaciones: (filtro: { codigoEmpleado?: number }, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/vacations/records`, params: limpio(filtro), signal }, lista(registroVacacionesSchema)),
  guardarRegistroVacaciones: (registro: number | null, data: RegistroVacacionesInput) =>
    solicitar({ method: registro ? "PUT" : "POST", url: registro ? `${base}/vacations/records/${registro}` : `${base}/vacations/records`, data }, resultadoSchema),

  novedades: (tipo: TipoNovedad, filtro: { codigoEmpleado?: number }, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/leaves/${tipo}`, params: limpio(filtro), signal }, lista(novedadSchema)),
  guardarNovedad: (tipo: TipoNovedad, registro: number | null, data: NovedadInput) =>
    solicitar({ method: registro ? "PUT" : "POST", url: registro ? `${base}/leaves/${tipo}/${registro}` : `${base}/leaves/${tipo}`, data }, resultadoSchema),

  cambiosSueldo: (filtro: { codigoEmpleado?: number }, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/salary-changes`, params: limpio(filtro), signal }, lista(cambioSueldoSchema)),
  cambiarSueldo: (data: { codigoEmpleado: number; nuevoSueldo: number; autorizadoPor: number; motivo: string }) =>
    solicitar({ method: "POST", url: `${base}/salary-changes`, data }, resultadoSchema),

  salidas: (filtro: { desde?: string; hasta?: string; codigoEmpleado?: number }, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/separations`, params: limpio(filtro), signal }, z.array(salidaSchema)),
  registrarSalida: (empleado: number, data: { fechaSalida: string; motivo: string; inactivar: boolean }) =>
    solicitar({ method: "POST", url: `${base}/employees/${empleado}/separation`, data }, salidaSchema),

  balance: (empleado: number, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/employees/${empleado}/balance`, signal }, balanceEmpleadoSchema),
  registrarCobro: (data: CobroInput) => solicitar({ method: "POST", url: `${base}/loan-payments`, data }, resultadoSchema),

  regalia: (filtro: { anio: number; tipoNomina?: number; incluirInactivos?: boolean }, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/christmas-bonus`, params: limpio(filtro), signal }, z.array(regaliaSchema)),
  recibosRegalia: (numeroNomina: number, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/christmas-bonus/receipts/${numeroNomina}`, signal }, z.array(reciboRegaliaSchema)),
};
