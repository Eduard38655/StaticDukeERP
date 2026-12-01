/**
 * INVREPVENTAS01 (factura 1/2 página, Reports\invrepventas01.FRX): reglas de impresión del formato legacy.
 * - Descripción del comprobante (fun_descripcion_ncf): por el tipo del NCF (posiciones 2-3, p. ej. E31, B02).
 * - «Fecha Vencimiento» del e-NCF solo si el tipo no es 32 (consumo); «Moneda» solo si el tipo no es 02.
 * - «Vence» solo en crédito; «Tasa» solo si es mayor que 1; «CANCELADO» si la factura está anulada.
 */
const ncfTypes: Record<string, string> = {
  "01": "Factura de crédito fiscal",
  "02": "Factura de consumo",
  "03": "Nota de débito",
  "04": "Nota de crédito",
  "11": "Comprobante de compras",
  "12": "Registro único de ingresos",
  "13": "Comprobante para gastos menores",
  "14": "Comprobante de regímenes especiales",
  "15": "Comprobante gubernamental",
  "16": "Comprobante para exportaciones",
  "17": "Comprobante para pagos al exterior",
  "31": "Factura de crédito fiscal electrónica",
  "32": "Factura de consumo electrónica",
  "33": "Nota de débito electrónica",
  "34": "Nota de crédito electrónica",
  "41": "Compras electrónico",
  "43": "Gastos menores electrónico",
  "44": "Regímenes especiales electrónica",
  "45": "Gubernamental electrónico",
  "46": "Exportaciones electrónico",
  "47": "Pagos al exterior electrónico",
};

/** Tipo del comprobante (fun_tipo_ncf): dos dígitos tras la serie (B/E). */
export function ncfType(ncf: string): string {
  const value = ncf.trim().toUpperCase();
  return /^[A-Z]\d{2}/.test(value) ? value.slice(1, 3) : "";
}

export function ncfTypeDescription(ncf: string): string {
  return ncfTypes[ncfType(ncf)] ?? "";
}

export const isElectronicNcf = (ncf: string) => ncf.trim().toUpperCase().startsWith("E");

/** printwhen de la fecha de vencimiento del e-NCF y de la moneda en INVREPVENTAS01. */
export function legacyHeaderVisibility(ncf: string, exchangeRate: number) {
  const type = ncfType(ncf);
  const hasNcf = ncf.trim().length > 0;
  return { ncfDueDate: hasNcf && type !== "32", currency: hasNcf && type !== "02", exchangeRate: exchangeRate > 1 };
}
