import type { AsientoContable, LineaContable, MontosFiscales } from "./cxpBancosApi";

// Reglas puras compartidas con la API (CxpProcesosRules / BancosProcesosRules). La API vuelve a validarlas.

export const redondear = (valor: number) => Math.round((valor + Number.EPSILON) * 100) / 100;

export const montosVacios = (): MontosFiscales => ({ gravado: 0, exento: 0, isc: 0, otros: 0, propina: 0, itbis: 0 });

export const totalMontos = (montos: MontosFiscales) =>
  redondear(montos.gravado + montos.exento + montos.isc + montos.otros + montos.propina + montos.itbis);

/** Totreg = suma de los 12 importes 606; Totitb = ITBIS servicios + bienes (regla confirmada en cxpdbfregistros). */
export function totalesRegistro(servicios: MontosFiscales, bienes: MontosFiscales) {
  return {
    total: redondear(totalMontos(servicios) + totalMontos(bienes)),
    itbis: redondear(servicios.itbis + bienes.itbis),
    exento: redondear(servicios.exento + bienes.exento),
  };
}

export const ncfValido = (ncf: string) => /^(B\d{10}|E\d{12})$/.test(ncf.trim().toUpperCase());

export interface LineaPago {
  registro: string;
  referencia: string;
  balance: number;
  monto: number;
  descuento: number;
  retencionIsr: number;
  retencionItbis: number;
}

/** Neto del pago: Σmonto aplicado − descuentos − retenciones (cxpdbfpagos.totpag). */
export const netoPago = (lineas: Pick<LineaPago, "monto" | "descuento" | "retencionIsr" | "retencionItbis">[]) =>
  redondear(lineas.reduce((suma, l) => suma + l.monto - l.descuento - l.retencionIsr - l.retencionItbis, 0));

export const brutoPago = (lineas: Pick<LineaPago, "monto">[]) => redondear(lineas.reduce((suma, l) => suma + l.monto, 0));

export interface FormasPago { efectivo: number; cheque: number; tarjeta: number; transferencia: number }

export const totalFormas = (formas: FormasPago) => redondear(formas.efectivo + formas.cheque + formas.tarjeta + formas.transferencia);

export function erroresPago(lineas: LineaPago[], formas: FormasPago): string[] {
  const errores: string[] = [];
  if (lineas.length === 0) errores.push("Seleccione al menos una factura.");
  for (const linea of lineas) {
    if (!(linea.monto > 0)) errores.push(`El monto de ${linea.registro} debe ser mayor que cero.`);
    if (redondear(linea.monto) > redondear(linea.balance)) errores.push(`El monto de ${linea.registro} supera su balance.`);
    if (linea.descuento + linea.retencionIsr + linea.retencionItbis >= linea.monto && linea.monto > 0)
      errores.push(`Descuentos y retenciones de ${linea.registro} deben ser menores que el monto.`);
  }
  const neto = netoPago(lineas);
  if (lineas.length > 0 && totalFormas(formas) !== neto)
    errores.push(`El desglose (${totalFormas(formas).toFixed(2)}) no coincide con el neto (${neto.toFixed(2)}).`);
  if (formas.cheque > 0 && formas.transferencia > 0) errores.push("Un pago solo puede tener cheque o transferencia.");
  return errores;
}

/** Concepto bancario (bandbfregistros.notre1): «Saldo Fac. X» al liquidar y «Abono Fac. X Por Y» si es parcial. */
export function conceptoPago(lineas: Pick<LineaPago, "referencia" | "registro" | "monto" | "balance">[]) {
  return lineas
    .map((l) => {
      const ref = (l.referencia || l.registro).trim();
      return redondear(l.monto) >= redondear(l.balance) ? `Saldo Fac. ${ref}` : `Abono Fac. ${ref} Por ${l.monto.toFixed(2)}`;
    })
    .join(", ")
    .slice(0, 500);
}

export function totalesAsiento(lineas: LineaContable[]) {
  return {
    debitos: redondear(lineas.reduce((s, l) => s + (Number(l.debito) || 0), 0)),
    creditos: redondear(lineas.reduce((s, l) => s + (Number(l.credito) || 0), 0)),
  };
}

/** Mismas reglas que CxpProcesosRules.ValidarAsiento. */
export function errorAsiento(asiento: AsientoContable | null, importe: number): string | null {
  if (!asiento) return null;
  if (!asiento.tipoEntrada.trim() || asiento.tipoEntrada.trim().length > 2) return "Seleccione el tipo de entrada contable.";
  if (asiento.lineas.length < 2) return "La codificación contable requiere al menos dos líneas.";
  for (const linea of asiento.lineas) {
    if (!linea.cuenta.trim()) return "Cada línea contable requiere una cuenta.";
    if (linea.debito < 0 || linea.credito < 0 || (linea.debito > 0) === (linea.credito > 0))
      return "Cada línea debe tener débito o crédito (no ambos).";
  }
  const { debitos, creditos } = totalesAsiento(asiento.lineas);
  if (debitos !== creditos) return "La codificación contable no está cuadrada.";
  if (importe > 0 && debitos !== redondear(importe)) return "La codificación debe cuadrar con el importe del documento.";
  return null;
}

/**
 * Sugerencia de asiento para el registro de facturas (patrón observado en las entradas FT del legacy):
 * débito ITBIS por adelantar, débito cuenta de gasto del suplidor por el neto y crédito a la cuenta del suplidor.
 */
export function sugerirAsientoRegistro(total: number, itbis: number, cuentaGasto: string, cuentaSuplidor: string, cuentaItbis = "213.01.01"): AsientoContable {
  const lineas: LineaContable[] = [];
  if (itbis > 0) lineas.push({ cuenta: cuentaItbis, debito: redondear(itbis), credito: 0 });
  lineas.push({ cuenta: cuentaGasto, debito: redondear(total - itbis), credito: 0 });
  lineas.push({ cuenta: cuentaSuplidor, debito: 0, credito: redondear(total) });
  return { tipoEntrada: "FT", lineas };
}

/** Sugerencia para pagos (entradas CK del legacy): débito al suplidor por lo aplicado y crédito al banco por el neto. */
export function sugerirAsientoPago(bruto: number, neto: number, cuentaSuplidor: string, cuentaBanco: string, tipoEntrada = "CK"): AsientoContable {
  const lineas: LineaContable[] = [{ cuenta: cuentaSuplidor, debito: redondear(bruto), credito: 0 }, { cuenta: cuentaBanco, debito: 0, credito: redondear(neto) }];
  return { tipoEntrada, lineas };
}

/** Totcon = balance anterior + Σdébitos conciliados − Σcréditos conciliados (confirmado con numcon 1). */
export function balanceConciliado(balanceAnterior: number, movimientos: { debito: number; credito: number }[]) {
  return redondear(balanceAnterior + movimientos.reduce((s, m) => s + m.debito - m.credito, 0));
}

export const hoyIso = () => {
  const now = new Date();
  const offset = now.getTimezoneOffset() * 60000;
  return new Date(now.getTime() - offset).toISOString().slice(0, 10);
};

export const dinero = new Intl.NumberFormat("es-DO", { minimumFractionDigits: 2, maximumFractionDigits: 2 });

export const fechaCorta = (valor: string | null | undefined) => {
  if (!valor) return "";
  const [y, m, d] = valor.slice(0, 10).split("-");
  return y && m && d ? `${d}/${m}/${y}` : valor;
};

/** Convierte una celda de reporte a texto para CSV/impresión según el tipo de columna. */
export function celdaReporte(valor: unknown, tipo: string): string {
  if (valor === null || valor === undefined || valor === "") return "";
  if (tipo === "moneda" && typeof valor === "number") return dinero.format(valor);
  if (tipo === "fecha" && typeof valor === "string") return fechaCorta(valor);
  return String(valor);
}

interface LineaPie {
  etiqueta: string;
  valor: number;
  tipo?: string;
}

/** Valor de una línea de pie del FRX: importe o porcentaje («13.05 %» de cxprepantigueda001). */
export function valorPie(linea: LineaPie): string {
  return linea.tipo === "porcentaje" ? `${dinero.format(linea.valor)} %` : dinero.format(linea.valor);
}

export function reporteCsv(reporte: {
  columnas: { clave: string; titulo: string; tipo: string }[];
  grupos: { titulo: string; filas: Record<string, unknown>[]; pie?: LineaPie[] }[];
  pie?: LineaPie[];
}): string {
  const escapar = (texto: string) => (/[",\n;]/.test(texto) ? `"${texto.replace(/"/g, '""')}"` : texto);
  const lineas = [["Grupo", ...reporte.columnas.map((c) => c.titulo), "Estado"].map(escapar).join(",")];
  // Las líneas de pie van al final de cada grupo (o del reporte): grupo, etiqueta y valor numérico.
  const agregarPie = (titulo: string, pie: LineaPie[] | undefined) => {
    for (const linea of pie ?? []) lineas.push([titulo, linea.etiqueta, String(linea.valor)].map((c) => escapar(c)).join(","));
  };
  for (const grupo of reporte.grupos) {
    for (const fila of grupo.filas) {
      const celdas = reporte.columnas.map((c) => {
        const valor = fila[c.clave];
        return typeof valor === "number" ? String(valor) : celdaReporte(valor, c.tipo);
      });
      lineas.push([grupo.titulo, ...celdas, fila._nulo === true ? "NULO" : ""].map((c) => escapar(String(c))).join(","));
    }
    agregarPie(grupo.titulo, grupo.pie);
  }
  agregarPie("Total", reporte.pie);
  return lineas.join("\n");
}
