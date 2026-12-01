import type { CobroInput, Disponibilidad, NovedadInput, ReciboRegalia, SolicitudInput, TipoNovedad } from "./rrhhApi";
import { formatoFecha, formatoMonto, redondear } from "./nominaLogic";

// Lógica pura de RR. HH. (la API recalcula y valida siempre). Ver specs/migration/rrhh-spec.md.

/** Divisor del salario diario usado por la API (sueldo mensual / 23.83). */
export const DIVISOR_SALARIO_DIARIO = 23.83;

/** Proceso de disponibilidad (GET /availability) por pestaña. */
export const procesoPorNovedad: Record<TipoNovedad, string> = {
  licencias: "Licencias",
  permisos: "Permisos",
  ausencias: "Ausencias",
  capacitaciones: "Capacitación",
};

export const etiquetasNovedad: Record<TipoNovedad, { singular: string; plural: string }> = {
  licencias: { singular: "licencia", plural: "Licencias" },
  permisos: { singular: "permiso", plural: "Permisos" },
  ausencias: { singular: "ausencia", plural: "Ausencias" },
  capacitaciones: { singular: "capacitación", plural: "Capacitación" },
};

/**
 * Tipos sin catálogo en la base (Id_licencia, Id_permiso, Id_ausencia, Id_capacitacion son enteros libres en los SP).
 * Valores inferidos; la API solo exige que sean mayores que cero.
 */
export const opcionesTipoNovedad: Record<TipoNovedad, { valor: number; texto: string }[]> = {
  licencias: [
    { valor: 1, texto: "Médica" },
    { valor: 2, texto: "Maternidad" },
    { valor: 3, texto: "Paternidad" },
    { valor: 4, texto: "Otra" },
  ],
  permisos: [
    { valor: 1, texto: "Con disfrute de sueldo" },
    { valor: 2, texto: "Sin disfrute de sueldo" },
  ],
  ausencias: [
    { valor: 1, texto: "Justificada" },
    { valor: 2, texto: "Injustificada" },
  ],
  capacitaciones: [
    { valor: 1, texto: "Interna" },
    { valor: 2, texto: "Externa" },
  ],
};

export const opcionesMedioDia = [
  { valor: 1, texto: "Día completo" },
  { valor: 2, texto: "Mañana" },
  { valor: 3, texto: "Tarde" },
];

export function textoOpcion(opciones: { valor: number; texto: string }[], valor: number): string {
  return opciones.find((opcion) => opcion.valor === valor)?.texto ?? (valor ? String(valor) : "—");
}

function fechaLocal(iso: string): Date {
  const [anio, mes, dia] = iso.slice(0, 10).split("-").map(Number);
  return new Date(anio, (mes || 1) - 1, dia || 1);
}

/** Años y meses completos de servicio (mismo criterio que RrhhCalculos.Servicio). */
export function servicio(ingreso: string, corte: string): { anios: number; meses: number } {
  const inicio = fechaLocal(ingreso);
  const fin = fechaLocal(corte);
  if (fin < inicio) return { anios: 0, meses: 0 };
  let meses = (fin.getFullYear() - inicio.getFullYear()) * 12 + fin.getMonth() - inicio.getMonth();
  const ultimoDia = new Date(fin.getFullYear(), fin.getMonth() + 1, 0).getDate();
  if (fin.getDate() < inicio.getDate() && fin.getDate() !== ultimoDia) meses -= 1;
  meses = Math.max(0, meses);
  return { anios: Math.floor(meses / 12), meses };
}

/** Código de Trabajo: 14 días (1–4 años), 18 (5 o más); proporcional 6–12 días entre 5 y 11 meses. */
export function diasVacaciones(anios: number, meses: number): number {
  if (anios >= 5) return 18;
  if (anios >= 1) return 14;
  return meses >= 5 ? Math.min(meses, 11) + 1 : 0;
}

/** Días laborables lunes a viernes (sugerencia editable de la solicitud). */
export function diasLaborables(inicio: string, final: string): number {
  if (!inicio || !final) return 0;
  let dias = 0;
  for (let dia = fechaLocal(inicio); dia <= fechaLocal(final); dia = new Date(dia.getFullYear(), dia.getMonth(), dia.getDate() + 1)) {
    if (dia.getDay() !== 0 && dia.getDay() !== 6) dias += 1;
  }
  return dias;
}

export function diasCalendario(inicio: string, final: string): number {
  if (!inicio || !final) return 0;
  return Math.round((fechaLocal(final).getTime() - fechaLocal(inicio).getTime()) / 86_400_000) + 1;
}

export function sueldoDiario(mensual: number): number {
  return redondear(mensual / DIVISOR_SALARIO_DIARIO);
}

/** Salario de Navidad: 1/12 del salario ordinario devengado en el año. */
export function regalia(devengado: number): number {
  return redondear(Math.max(0, devengado) / 12);
}

export function errorSolicitud(valores: SolicitudInput): string | null {
  if (!valores.codigoEmpleado) return "Seleccione el empleado.";
  if (!valores.fechaSolicitud || !valores.fechaInicio || !valores.fechaFinal) return "Complete las fechas.";
  if (valores.fechaInicio > valores.fechaFinal) return "La fecha inicial no puede ser posterior a la final.";
  const calendario = diasCalendario(valores.fechaInicio, valores.fechaFinal);
  if (!(valores.diasSolicitados >= 1 && valores.diasSolicitados <= calendario)) return `Los días solicitados deben estar entre 1 y ${calendario}.`;
  if (!(valores.anoVacaciones >= 1950 && valores.anoVacaciones <= 2100)) return "El año de vacaciones no es válido.";
  return null;
}

export function errorNovedad(tipo: TipoNovedad, valores: NovedadInput): string | null {
  if (!valores.codigoEmpleado) return "Seleccione el empleado.";
  if (!valores.fechaInicio || !valores.fechaFinal) return "Complete las fechas.";
  if (valores.fechaInicio > valores.fechaFinal) return "La fecha inicial no puede ser posterior a la final.";
  if (!valores.idTipo) return "Seleccione el tipo.";
  if (tipo !== "ausencias" && !valores.descripcion.trim()) return "La descripción es obligatoria.";
  if ((tipo === "licencias" || tipo === "permisos") && !(valores.dias > 0)) return "Los días deben ser mayores que cero.";
  if (tipo === "capacitaciones" && !(valores.horas > 0)) return "Las horas deben ser mayores que cero.";
  if (tipo === "capacitaciones" && !valores.centroEstudios.trim()) return "El centro de estudios es obligatorio.";
  if (tipo === "ausencias" && !(valores.medioDia >= 1 && valores.medioDia <= 3)) return "Indique si es día completo, mañana o tarde.";
  return null;
}

export function totalCobro(lineas: CobroInput["lineas"]): number {
  return redondear(lineas.reduce((suma, linea) => suma + (linea.monto > 0 ? linea.monto : 0), 0));
}

export function errorCobro(valores: CobroInput, balances: Record<string, number>): string | null {
  if (!valores.codigoEmpleado) return "Seleccione el empleado.";
  if (!valores.fecha) return "La fecha es obligatoria.";
  const lineas = valores.lineas.filter((linea) => linea.monto > 0);
  if (!lineas.length) return "Indique el monto a cobrar de al menos un préstamo.";
  const excedido = lineas.find((linea) => linea.monto > (balances[linea.numeroPrestamo] ?? 0));
  if (excedido) return `El cobro del préstamo ${excedido.numeroPrestamo} excede su balance.`;
  const formas = valores.efectivo + valores.cheque + valores.tarjeta;
  if (formas !== 0 && redondear(formas) !== totalCobro(lineas)) return "La suma de efectivo, cheque y tarjeta debe ser igual al total.";
  if (valores.referencia.trim().length > 10) return "La referencia no puede exceder 10 caracteres.";
  return null;
}

export function disponible(lista: Disponibilidad[] | null, proceso: string): boolean | null {
  if (!lista) return null;
  return lista.find((item) => item.proceso === proceso)?.disponible ?? false;
}

/** Fecha vacía del legacy (1900-01-01) o nula. */
export function fechaVacia(valor: string | null | undefined): boolean {
  return !valor || valor.slice(0, 4) <= "1900";
}

/** Textos fijos de las cartas legacy nomrepdespidos001 (renuncia) y nomrepdespidos002 (despido). */
export const textoCartaRenuncia =
  "Por medio de la presente le comunico que por convenir así a mis intereses particulares, con esta fecha he resuelto dar por terminada voluntariamente la relación laboral y/o contrato individual de trabajo que me unía con usted(es).";

export const textoCartaDespido = [
  "Le saludo cordialmente, por motivos internos nos hemos visto en la necesidad de disminuir el personal de la empresa, por lo que nos hemos visto obligados a finalizar su contrato de trabajo.",
  "Apreciamos bastante su labor en el tiempo que ha desempeñado sus funciones y le deseamos éxito en su carrera profesional.",
  "Por favor entregue toda la documentación y los archivos que tiene a su cargo.",
];

/** Texto del descargo (la función legacy fun_descripcion_descargo no es legible: redacción inferida con sus mismos datos). */
export function textoDescargo(recibo: ReciboRegalia, anio: number): string {
  return `Yo, ${recibo.nombreEmpleado}, portador(a) de la cédula ${recibo.cedula || "________________"}, quien desempeña el cargo de ${recibo.cargo || "________"}, `
    + `con fecha de ingreso ${formatoFecha(recibo.fechaIngreso)} y sueldo mensual de RD$ ${formatoMonto(recibo.sueldo)}, declaro haber recibido la suma de `
    + `RD$ ${formatoMonto(recibo.monto)} por concepto de salario de Navidad correspondiente al año ${anio}, y otorgo formal recibo de descargo por dicho concepto.`;
}
