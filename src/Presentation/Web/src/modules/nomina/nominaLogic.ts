import type { AjusteNomina, Desglose } from "./nominaApi";

// Lógica pura del área de nómina: formatos, columnas de los FRX legacy y utilidades de pantalla.

export const TIPO_SUELDO = 1;
export const TIPO_PRESTAMO = 2;
export const TIPO_AFP = 3;
export const TIPO_SFS = 4;
export const TIPO_ISR = 5;

export const tiposPago = [
  { value: 2, label: "Quincenal" },
  { value: 1, label: "Mensual (inferido)" },
  { value: 3, label: "Semanal (inferido)" },
] as const;

export const formasPago = [
  { value: 1, label: "Efectivo" },
  { value: 2, label: "Cheque" },
  { value: 3, label: "Transferencia" },
] as const;

export function etiquetaTipoPago(valor: number): string {
  return tiposPago.find((tipo) => tipo.value === valor)?.label ?? `Tipo ${valor}`;
}

export function etiquetaEstadoNomina(estado: number, nulo: number): string {
  if (nulo !== 0) return "Anulada";
  if (estado === 0) return "Abierta";
  const forma = formasPago.find((item) => item.value === estado)?.label;
  return forma ? `Cerrada · ${forma}` : `Cerrada (${estado})`;
}

export function formatoMonto(valor: number): string {
  return valor.toLocaleString("es-DO", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

/** Fechas de la API llegan como ISO; se muestran dd/mm/aaaa sin desfase de zona horaria. */
export function formatoFecha(valor: string | null | undefined): string {
  if (!valor) return "";
  const [anio, mes, dia] = valor.slice(0, 10).split("-");
  return anio && mes && dia ? `${dia}/${mes}/${anio}` : valor;
}

export function fechaIso(fecha: Date): string {
  const mes = String(fecha.getMonth() + 1).padStart(2, "0");
  const dia = String(fecha.getDate()).padStart(2, "0");
  return `${fecha.getFullYear()}-${mes}-${dia}`;
}

/** Quincena que contiene la fecha: 1–15 o 16–fin de mes. */
export function quincena(fecha: Date): { desde: string; hasta: string } {
  const anio = fecha.getFullYear();
  const mes = fecha.getMonth();
  if (fecha.getDate() <= 15) return { desde: fechaIso(new Date(anio, mes, 1)), hasta: fechaIso(new Date(anio, mes, 15)) };
  return { desde: fechaIso(new Date(anio, mes, 16)), hasta: fechaIso(new Date(anio, mes + 1, 0)) };
}

export interface ColumnasNomina {
  sueldo: number;
  extras: number;
  afp: number;
  sfs: number;
  isr: number;
  prestamos: number;
  otros: number;
  ingresos: number;
  deducciones: number;
  neto: number;
}

/**
 * Columnas de nomrepnomina001/004/007: Sueldo (codtip 1), Extras = demás ingresos, AFP, SFS (Ars), ISR,
 * Préstamos y Otros = demás deducciones. Neto = ingresos − deducciones.
 */
export function columnasNomina(desglose: Desglose[]): ColumnasNomina {
  const columnas: ColumnasNomina = { sueldo: 0, extras: 0, afp: 0, sfs: 0, isr: 0, prestamos: 0, otros: 0, ingresos: 0, deducciones: 0, neto: 0 };
  for (const linea of desglose) {
    if (linea.funcion === 1) {
      columnas.ingresos += linea.valor;
      if (linea.codigoTipo === TIPO_SUELDO) columnas.sueldo += linea.valor;
      else columnas.extras += linea.valor;
    } else {
      columnas.deducciones += linea.valor;
      if (linea.codigoTipo === TIPO_AFP) columnas.afp += linea.valor;
      else if (linea.codigoTipo === TIPO_SFS) columnas.sfs += linea.valor;
      else if (linea.codigoTipo === TIPO_ISR) columnas.isr += linea.valor;
      else if (linea.codigoTipo === TIPO_PRESTAMO) columnas.prestamos += linea.valor;
      else columnas.otros += linea.valor;
    }
  }
  columnas.neto = redondear(columnas.ingresos - columnas.deducciones);
  return columnas;
}

export function sumarColumnas(filas: ColumnasNomina[]): ColumnasNomina {
  const total = columnasNomina([]);
  for (const fila of filas) {
    (Object.keys(total) as (keyof ColumnasNomina)[]).forEach((clave) => {
      total[clave] = redondear(total[clave] + fila[clave]);
    });
  }
  return total;
}

export function redondear(valor: number): number {
  return Math.round((valor + Number.EPSILON) * 100) / 100;
}

export function valorDesglose(desglose: Desglose[], tipo: number): number {
  return desglose.filter((linea) => linea.codigoTipo === tipo).reduce((suma, linea) => suma + linea.valor, 0);
}

/** Reemplaza (o elimina con `null`) el ajuste manual de un empleado y tipo. */
export function aplicarAjuste(ajustes: AjusteNomina[], codigoEmpleado: number, codigoTipo: number, valor: number | null): AjusteNomina[] {
  const resto = ajustes.filter((ajuste) => !(ajuste.codigoEmpleado === codigoEmpleado && ajuste.codigoTipo === codigoTipo));
  return valor === null ? resto : [...resto, { codigoEmpleado, codigoTipo, valor: redondear(valor) }];
}

export const billetes = [2000, 1000, 500, 200, 100, 50, 25, 10, 5, 1] as const;
export const monedas = [0.5, 0.25, 0.1, 0.05, 0.01] as const;

/** nomrepnomina006 (distribución de monedas): desglose voraz por empleado, sumado para la nómina. */
export function distribucionMonedas(montos: number[]): { billetes: Record<number, number>; monedas: Record<number, number>; enteros: number; centavos: number } {
  const conteoBilletes = Object.fromEntries(billetes.map((valor) => [valor, 0])) as Record<number, number>;
  const conteoMonedas = Object.fromEntries(monedas.map((valor) => [valor, 0])) as Record<number, number>;
  for (const monto of montos) {
    if (monto <= 0) continue;
    let enteros = Math.floor(monto);
    let centavos = Math.round((monto - enteros) * 100);
    for (const billete of billetes) {
      const cantidad = Math.floor(enteros / billete);
      conteoBilletes[billete] += cantidad;
      enteros -= cantidad * billete;
    }
    for (const moneda of monedas) {
      const centavosMoneda = Math.round(moneda * 100);
      const cantidad = Math.floor(centavos / centavosMoneda);
      conteoMonedas[moneda] += cantidad;
      centavos -= cantidad * centavosMoneda;
    }
  }
  const enteros = billetes.reduce((suma, billete) => suma + conteoBilletes[billete] * billete, 0);
  const centavos = redondear(monedas.reduce((suma, moneda) => suma + conteoMonedas[moneda] * moneda, 0));
  return { billetes: conteoBilletes, monedas: conteoMonedas, enteros, centavos };
}

export interface MovimientoAcumulado {
  fecha: string;
  documento: string;
  nomina: string;
  tipo: string;
  debito: number;
  credito: number;
  balance: number;
}

/** nomrepestado001: balance anterior + débitos − créditos con acumulado por línea. */
export function estadoConAcumulado(
  balanceAnterior: number,
  movimientos: Omit<MovimientoAcumulado, "balance">[],
): { filas: MovimientoAcumulado[]; debitos: number; creditos: number; balance: number } {
  let balance = balanceAnterior;
  const filas = movimientos.map((movimiento) => {
    balance = redondear(balance + movimiento.debito - movimiento.credito);
    return { ...movimiento, balance };
  });
  return {
    filas,
    debitos: redondear(movimientos.reduce((suma, movimiento) => suma + movimiento.debito, 0)),
    creditos: redondear(movimientos.reduce((suma, movimiento) => suma + movimiento.credito, 0)),
    balance,
  };
}

const diasSemana = ["Domingo", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado"];
export const meses = ["Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio", "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre"];

/** nomrepempleados004: día de la semana del cumpleaños en el año indicado. */
export function diaCumpleanos(fechaNacimiento: string, anio: number): string {
  const [, mes, dia] = fechaNacimiento.slice(0, 10).split("-").map(Number);
  if (!mes || !dia) return "";
  return diasSemana[new Date(anio, mes - 1, dia).getDay()];
}

export interface LineaRegistroEdicion {
  codigoEmpleado: number;
  nombre: string;
  cantidad: number;
  monto: number;
}

export function totalRegistro(lineas: Pick<LineaRegistroEdicion, "cantidad" | "monto">[]): number {
  return redondear(lineas.reduce((suma, linea) => suma + linea.cantidad * linea.monto, 0));
}

export function errorRegistro(codigoTipo: number, fecha: string, lineas: LineaRegistroEdicion[]): string | null {
  if (!codigoTipo) return "Seleccione el tipo de ingreso/deducción.";
  if (!fecha) return "Indique la fecha del registro.";
  if (lineas.length === 0) return "Agregue al menos un empleado.";
  if (lineas.some((linea) => !(linea.cantidad > 0) || !(linea.monto > 0))) return "Cantidad y monto deben ser mayores que cero.";
  if (new Set(lineas.map((linea) => linea.codigoEmpleado)).size !== lineas.length) return "Un empleado no puede repetirse en el registro.";
  return null;
}

export function mensajeError(error: unknown, alternativo: string): string {
  return error instanceof Error && error.message ? error.message : alternativo;
}

/** Fila de nomrepprestamos003 (resumido por empleado): último préstamo del grupo y balance sumado de los activos. */
export interface PrestamoResumido {
  codigoEmpleado: number;
  nombreEmpleado: string;
  departamento: string;
  fecha: string;
  numero: string;
  prestamos: number;
  balance: number;
}

/**
 * nomrepprestamos003: el FRX solo imprime el pie del grupo `codemp` (fecha, documento, empleado, cargo y balpre) y suma
 * balpre en el resumen. Inferido: una línea por empleado con el último préstamo y Σ balance de los préstamos activos.
 */
export function prestamosResumidos(prestamos: { numero: string; fecha: string; codigoEmpleado: number; nombreEmpleado: string; departamento: string; balance: number; nulo: number }[]): PrestamoResumido[] {
  const grupos = new Map<number, PrestamoResumido>();
  for (const prestamo of prestamos) {
    if (prestamo.nulo !== 0) continue;
    const actual = grupos.get(prestamo.codigoEmpleado);
    if (!actual) {
      grupos.set(prestamo.codigoEmpleado, { codigoEmpleado: prestamo.codigoEmpleado, nombreEmpleado: prestamo.nombreEmpleado, departamento: prestamo.departamento, fecha: prestamo.fecha, numero: prestamo.numero, prestamos: 1, balance: redondear(prestamo.balance) });
      continue;
    }
    actual.prestamos += 1;
    actual.balance = redondear(actual.balance + prestamo.balance);
    if (prestamo.fecha > actual.fecha || (prestamo.fecha === actual.fecha && prestamo.numero > actual.numero)) {
      actual.fecha = prestamo.fecha;
      actual.numero = prestamo.numero;
    }
  }
  return [...grupos.values()].sort((a, b) => a.nombreEmpleado.localeCompare(b.nombreEmpleado, "es") || a.codigoEmpleado - b.codigoEmpleado);
}

/**
 * Trazabilidad FRX → impresión web (/nomina/imprimir/<reporte>). nomrepnomina002/010/011 figuran en invdbfreportes
 * pero no existen en Reports\Nomina; nomrepponches001-002 no tienen tabla de marcaciones (ver spec ola 3).
 */
export const formatosFrxNomina: Record<string, string> = {
  nomrepnomina001: "nominas",
  nomrepnomina003: "nomina?formato=firmas",
  nomrepnomina004: "nomina?formato=sobres",
  nomrepnomina005: "nomina?formato=volantes",
  nomrepnomina006: "nomina?formato=monedas",
  nomrepnomina007: "historial",
  nomrepnomina008: "nomina?formato=pagos",
  nomrepnomina009: "regalia (RegaliaNomina)",
  nomrepempleados001: "empleados-listado",
  nomrepempleados002: "empleados-sueldo",
  nomrepempleados003: "empleados-plantilla",
  nomrepempleados004: "empleados-cumpleanos",
  nomrepprestamos001: "prestamos?formato=listado",
  nomrepprestamos002: "prestamos?formato=empleado",
  nomrepprestamos003: "prestamos?formato=resumido",
  nomrepprestamo_balance_fecha001: "balances",
  nomrepcobros001: "cobros",
  nomrepestado001: "estado",
  nomrepdespidos001: "rrhh (carta de renuncia)",
  nomrepdespidos002: "rrhh (carta de despido)",
};

export function esCancelacion(error: unknown): boolean {
  return error instanceof Error && (error.name === "CanceledError" || error.name === "AbortError");
}
