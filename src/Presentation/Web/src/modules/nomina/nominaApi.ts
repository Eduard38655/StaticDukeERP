import { z } from "zod";
import { solicitar } from "@/lib/http";

// Contratos de /api/payroll (PayrollController). Ver specs/migration/nomina-spec.md.
const base = "/api/payroll";
const fecha = z.string();

export const catalogoSchema = z.object({ codigo: z.number(), descripcion: z.string(), nulo: z.number() });
export type Catalogo = z.infer<typeof catalogoSchema>;

export const horarioSchema = z.object({
  codigo: z.number(),
  descripcion: z.string(),
  entradaManana: z.string(),
  salidaManana: z.string(),
  entradaTarde: z.string(),
  salidaTarde: z.string(),
  nulo: z.number(),
});
export type Horario = z.infer<typeof horarioSchema>;

export const tipoSchema = z.object({
  codigo: z.number(),
  descripcion: z.string(),
  funcion: z.number(),
  porcentajeEmpleado: z.number(),
  porcentajeCompania: z.number(),
  tope: z.number(),
  cuentaContable: z.string(),
  representante: z.string(),
  telefonoRepresentante: z.string(),
  celularRepresentante: z.string(),
  cotizableIsr: z.number(),
  aplicaDeduccion: z.number(),
  nulo: z.number(),
});
export type TipoIngresoDeduccion = z.infer<typeof tipoSchema>;
export type TipoIngresoDeduccionInput = Omit<TipoIngresoDeduccion, "codigo">;

export const fijoSchema = z.object({
  codigoEmpleado: z.number(),
  codigoTipo: z.number(),
  descripcionTipo: z.string(),
  funcion: z.number(),
  valor: z.number(),
});
export type IngresoDeduccionFijo = z.infer<typeof fijoSchema>;

export const tramoIsrSchema = z.object({ registro: z.number(), desde: z.number(), hasta: z.number(), tasa: z.number() });
export type TramoIsr = z.infer<typeof tramoIsrSchema>;

export const empleadoResumenSchema = z.object({
  codigo: z.number(),
  nombre: z.string(),
  cedula: z.string(),
  cargo: z.string(),
  tipoNomina: z.number(),
  tipoPago: z.number(),
  nulo: z.number(),
});
export type EmpleadoResumen = z.infer<typeof empleadoResumenSchema>;

export interface EmpleadoInput {
  nombre: string;
  direccion: string;
  telefono: string;
  celular: string;
  cedula: string;
  correo: string;
  codigoDepartamento: number;
  codigoHorario: number;
  cargo: string;
  sueldo: number;
  vendedor: number;
  mecanico: number;
  tipoNomina: number;
  tipoPago: number;
  referencia: string;
  cuentaBanco: string;
  fechaIngreso: string;
  fechaNacimiento: string | null;
  fechaSalida: string | null;
  motivoSalida: string;
  sinAfp: number;
  sinArs: number;
  sinIsr: number;
  excluirNomina: number;
  nulo: number;
}

export const prestamoSchema = z.object({
  numero: z.string(),
  fecha,
  codigoEmpleado: z.number(),
  nombreEmpleado: z.string(),
  total: z.number(),
  balance: z.number(),
  cuotaEmpleado: z.number(),
  nulo: z.number(),
  transaccion: z.string(),
  nota: z.string(),
  tipo: z.number(),
  hora: z.string(),
  departamento: z.string(),
});
export type Prestamo = z.infer<typeof prestamoSchema>;

export interface PrestamoInput {
  fecha: string;
  codigoEmpleado: number;
  total: number;
  cuota: number;
  nota: string;
  tipo: number;
}

export const balanceSchema = z.object({ codigoEmpleado: z.number(), nombreEmpleado: z.string(), balance: z.number() });
export type BalancePrestamo = z.infer<typeof balanceSchema>;

export const cobroSchema = z.object({
  numero: z.number(),
  fecha,
  codigoEmpleado: z.number(),
  nombreEmpleado: z.string(),
  referencia: z.string(),
  total: z.number(),
  nulo: z.number(),
  transaccion: z.string(),
  balanceEmpleado: z.number(),
});
export type CobroPrestamo = z.infer<typeof cobroSchema>;

export const movimientoSchema = z.object({
  fecha,
  documento: z.string(),
  nomina: z.string(),
  tipo: z.string(),
  debito: z.number(),
  credito: z.number(),
});
export const estadoPrestamosSchema = z.object({
  codigoEmpleado: z.number(),
  nombreEmpleado: z.string(),
  balanceAnterior: z.number(),
  movimientos: z.array(movimientoSchema),
});
export type EstadoPrestamos = z.infer<typeof estadoPrestamosSchema>;

export const registroSchema = z.object({
  numero: z.number(),
  fecha,
  codigoTipo: z.number(),
  descripcionTipo: z.string(),
  funcion: z.number(),
  total: z.number(),
  cantidadEmpleados: z.number(),
  nulo: z.number(),
  hora: z.string(),
});
export type Registro = z.infer<typeof registroSchema>;

export const registroDetalleSchema = z.object({
  encabezado: registroSchema,
  lineas: z.array(
    z.object({
      codigoEmpleado: z.number(),
      nombreEmpleado: z.string(),
      cargo: z.string(),
      cantidad: z.number(),
      monto: z.number(),
      orden: z.number(),
    }),
  ),
});
export type RegistroDetalle = z.infer<typeof registroDetalleSchema>;

export interface RegistroInput {
  fecha: string;
  codigoTipo: number;
  lineas: { codigoEmpleado: number; cantidad: number; monto: number }[];
}

export const nominaResumenSchema = z.object({
  numero: z.number(),
  fechaInicial: fecha,
  fechaFinal: fecha,
  total: z.number(),
  cantidadEmpleados: z.number(),
  estado: z.number(),
  nulo: z.number(),
  nota: z.string(),
  tipoNomina: z.number(),
  transaccion: z.string(),
});
export type NominaResumen = z.infer<typeof nominaResumenSchema>;

export const desgloseSchema = z.object({ codigoTipo: z.number(), descripcion: z.string(), funcion: z.number(), valor: z.number() });
export type Desglose = z.infer<typeof desgloseSchema>;

export const nominaEmpleadoSchema = z.object({
  codigoEmpleado: z.number(),
  nombre: z.string(),
  cedula: z.string(),
  cargo: z.string(),
  departamento: z.string(),
  cuentaBanco: z.string(),
  ingresos: z.number(),
  deducciones: z.number(),
  neto: z.number(),
  desglose: z.array(desgloseSchema),
});
export type NominaEmpleado = z.infer<typeof nominaEmpleadoSchema>;

export const nominaDetalleSchema = z.object({ encabezado: nominaResumenSchema, empleados: z.array(nominaEmpleadoSchema) });
export type NominaDetalle = z.infer<typeof nominaDetalleSchema>;

export const nominaCalculadaSchema = z.object({
  fechaInicial: fecha,
  fechaFinal: fecha,
  tipoPago: z.number(),
  tipoNomina: z.number(),
  total: z.number(),
  totalIngresos: z.number(),
  totalDeducciones: z.number(),
  empleados: z.array(nominaEmpleadoSchema),
  advertencias: z.array(z.string()),
});
export type NominaCalculada = z.infer<typeof nominaCalculadaSchema>;

export interface AjusteNomina {
  codigoEmpleado: number;
  codigoTipo: number;
  valor: number;
}

export interface CalcularNominaInput {
  fechaInicial: string;
  fechaFinal: string;
  tipoPago: number;
  tipoNomina: number;
  descontarPrestamos: boolean;
  ajustes: AjusteNomina[];
  empleadosExcluidos: number[];
  nota: string;
}

export const asientoLineaSchema = z.object({
  cuenta: z.string(),
  descripcion: z.string(),
  debito: z.number(),
  credito: z.number(),
  orden: z.number(),
});
export const cierrePreviewSchema = z.object({
  nomina: nominaResumenSchema,
  lineas: z.array(asientoLineaSchema),
  prestamos: z.array(z.object({ codigoEmpleado: z.number(), nombre: z.string(), monto: z.number() })),
  faltantes: z.array(z.string()),
});
export type CierrePreview = z.infer<typeof cierrePreviewSchema>;

export const cuentaSchema = z.object({ codigo: z.string(), descripcion: z.string() });
export type CuentaContable = z.infer<typeof cuentaSchema>;

export const empleadoReporteSchema = z.object({
  codigo: z.number(),
  nombre: z.string(),
  cedula: z.string(),
  direccion: z.string(),
  telefono: z.string(),
  celular: z.string(),
  departamento: z.string(),
  cargo: z.string(),
  tipoNomina: z.string(),
  sueldo: z.number(),
  cuotaPrestamo: z.number(),
  balance: z.number(),
  cuentaBanco: z.string(),
  fechaNacimiento: fecha.nullable(),
  fechaIngreso: fecha.nullable(),
  nulo: z.number(),
});
export type EmpleadoReporte = z.infer<typeof empleadoReporteSchema>;

export const historialSchema = z.object({
  numero: z.number(),
  fechaInicial: fecha,
  fechaFinal: fecha,
  codigoEmpleado: z.number(),
  nombre: z.string(),
  neto: z.number(),
  desglose: z.array(desgloseSchema),
});
export type HistorialNomina = z.infer<typeof historialSchema>;

const codigoSchema = z.object({ codigo: z.number() });
const numeroSchema = z.object({ numero: z.number() });
const numeroTextoSchema = z.object({ numero: z.string() });

type Simple = "departments" | "loan-types" | "payroll-types";

const limpio = <T extends Record<string, unknown>>(params: T) =>
  Object.fromEntries(Object.entries(params).filter(([, valor]) => valor !== undefined && valor !== null && valor !== ""));

export const nominaApi = {
  catalogo: (tipo: Simple, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/${tipo}`, signal }, z.array(catalogoSchema)),
  guardarCatalogo: (tipo: Simple, codigo: number | null, data: { descripcion: string; nulo: number }) =>
    solicitar({ method: codigo ? "PUT" : "POST", url: codigo ? `${base}/${tipo}/${codigo}` : `${base}/${tipo}`, data }, catalogoSchema),

  horarios: (signal?: AbortSignal) => solicitar({ method: "GET", url: `${base}/schedules`, signal }, z.array(horarioSchema)),
  guardarHorario: (codigo: number | null, data: Omit<Horario, "codigo">) =>
    solicitar({ method: codigo ? "PUT" : "POST", url: codigo ? `${base}/schedules/${codigo}` : `${base}/schedules`, data }, horarioSchema),

  tipos: (signal?: AbortSignal) => solicitar({ method: "GET", url: `${base}/income-deduction-types`, signal }, z.array(tipoSchema)),
  guardarTipo: (codigo: number | null, data: TipoIngresoDeduccionInput) =>
    solicitar(
      { method: codigo ? "PUT" : "POST", url: codigo ? `${base}/income-deduction-types/${codigo}` : `${base}/income-deduction-types`, data },
      tipoSchema,
    ),

  fijos: (empleado: number, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/employees/${empleado}/fixed-items`, signal }, z.array(fijoSchema)),
  guardarFijos: (empleado: number, lineas: { codigoTipo: number; valor: number }[]) =>
    solicitar({ method: "PUT", url: `${base}/employees/${empleado}/fixed-items`, data: { lineas } }, z.array(fijoSchema)),

  isr: (signal?: AbortSignal) => solicitar({ method: "GET", url: `${base}/isr-table`, signal }, z.array(tramoIsrSchema)),
  guardarIsr: (tramos: TramoIsr[]) => solicitar({ method: "PUT", url: `${base}/isr-table`, data: { tramos } }, z.array(tramoIsrSchema)),

  empleados: (search: string, incluirInactivos = false, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/employees`, params: limpio({ search, incluirInactivos }), signal }, z.array(empleadoResumenSchema)),
  guardarEmpleado: (codigo: number | null, data: EmpleadoInput) =>
    solicitar({ method: codigo ? "PUT" : "POST", url: codigo ? `${base}/employees/${codigo}` : `${base}/employees`, data }, codigoSchema),

  prestamos: (filtro: { codigoEmpleado?: number; desde?: string; hasta?: string; incluirAnulados?: boolean; soloConBalance?: boolean }, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/loans`, params: limpio(filtro), signal }, z.array(prestamoSchema)),
  guardarPrestamo: (numero: string | null, data: PrestamoInput) =>
    solicitar(
      { method: numero ? "PUT" : "POST", url: numero ? `${base}/loans/${encodeURIComponent(numero)}` : `${base}/loans`, data },
      numeroTextoSchema,
    ),
  balances: (filtro: { aLaFecha?: string; codigoEmpleado?: number }, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/loans/balances`, params: limpio(filtro), signal }, z.array(balanceSchema)),
  cobros: (filtro: { codigoEmpleado?: number; desde?: string; hasta?: string }, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/loans/payments`, params: limpio(filtro), signal }, z.array(cobroSchema)),
  estadoPrestamos: (empleado: number, desde: string, hasta: string, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/loans/statement/${empleado}`, params: { desde, hasta }, signal }, estadoPrestamosSchema),

  registros: (filtro: { desde?: string; hasta?: string; codigoTipo?: number; incluirAnulados?: boolean }, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/records`, params: limpio(filtro), signal }, z.array(registroSchema)),
  registro: (numero: number, signal?: AbortSignal) => solicitar({ method: "GET", url: `${base}/records/${numero}`, signal }, registroDetalleSchema),
  guardarRegistro: (numero: number | null, data: RegistroInput) =>
    solicitar({ method: numero ? "PUT" : "POST", url: numero ? `${base}/records/${numero}` : `${base}/records`, data }, numeroSchema),

  nominas: (filtro: { desde?: string; hasta?: string }, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/runs`, params: limpio(filtro), signal }, z.array(nominaResumenSchema)),
  nomina: (numero: number, signal?: AbortSignal) => solicitar({ method: "GET", url: `${base}/runs/${numero}`, signal }, nominaDetalleSchema),
  calcular: (data: CalcularNominaInput, signal?: AbortSignal) =>
    solicitar({ method: "POST", url: `${base}/runs/calculate`, data, signal }, nominaCalculadaSchema),
  guardarNomina: (numero: number | null, data: CalcularNominaInput) =>
    solicitar({ method: numero ? "PUT" : "POST", url: numero ? `${base}/runs/${numero}` : `${base}/runs`, data }, numeroSchema),
  cuentas: (signal?: AbortSignal) => solicitar({ method: "GET", url: `${base}/accounts`, signal }, z.array(cuentaSchema)),
  previewCierre: (numero: number, cuentaPago: string, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/runs/${numero}/closing-preview`, params: limpio({ cuentaPago }), signal }, cierrePreviewSchema),
  cerrar: (numero: number, data: { formaPago: number; generarAsiento: boolean; cuentaPago: string | null }) =>
    solicitar({ method: "POST", url: `${base}/runs/${numero}/close`, data }, z.object({ numero: z.number(), transaccion: z.string() })),

  reporteEmpleados: (filtro: { nulo?: number; departamento?: number; tipoNomina?: number; mesNacimiento?: number }, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/reports/employees`, params: limpio(filtro), signal }, z.array(empleadoReporteSchema)),
  historial: (filtro: { codigoEmpleado?: number; desde: string; hasta: string }, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/reports/payroll-history`, params: limpio(filtro), signal }, z.array(historialSchema)),
};
