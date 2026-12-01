import type { DraftLine } from "@/Views/facturas/components/facturacionShared";
import type { InvoiceDocumentLine } from "./facturacionApi";

export const roundMoney = (value: number) => Math.round((value + Number.EPSILON) * 100) / 100;
/** Representable con dos decimales (el servidor rechaza 0.125). */
export const hasScale = (value: number) => Number.isFinite(value) && Math.abs(roundMoney(value) - value) < 1e-9;

/** Líneas de una cotización/pedido/factura convertidas en borrador de la pantalla de facturación general. */
export function documentLinesToDraft(lines: InvoiceDocumentLine[]): DraftLine[] {
  const merged = new Map<number, DraftLine>();
  for (const line of lines) {
    const current = merged.get(line.productId);
    if (current) current.quantity = roundMoney(current.quantity + line.quantity);
    else merged.set(line.productId, {
      productId: line.productId, description: line.description, unit: line.unit, stock: line.stock, taxable: line.taxable,
      quantity: line.quantity, unitPrice: line.unitPrice, discountPercent: line.discountPercent,
    });
  }
  return [...merged.values()];
}

export type InvoicePageMode =
  | { kind: "create" }
  | { kind: "convert"; type: "cotizacion" | "pedido"; number: string }
  | { kind: "modify"; number: string };

/** Modo de la pantalla según la URL: ?origen=cotizacion|pedido&numero=… o ?modificar=…; cualquier otro valor es alta normal. */
export function invoicePageMode(params: URLSearchParams): InvoicePageMode {
  const valid = (value: string | null) => value !== null && /^[A-Za-z0-9]{1,10}$/.test(value.trim()) ? value.trim() : null;
  const modify = valid(params.get("modificar"));
  if (modify) return { kind: "modify", number: modify };
  const origin = params.get("origen");
  const number = valid(params.get("numero"));
  return (origin === "cotizacion" || origin === "pedido") && number ? { kind: "convert", type: origin, number } : { kind: "create" };
}

/** Tipo de comprobante de la pantalla para el NCF guardado ("none" = sin NCF). */
export const receiptFromNcfType = (ncfType: string) => (ncfType ? ncfType : "none");

// ---------- ProFormas ----------

export interface ProformaDraftLine { conceptId: number; description: string; quantity: number; price: number; discountPercent: number; taxable: boolean }

/** Igual que el servidor (registro de facturas CxC): importe = cantidad × precio − descuento; ITBIS 18 % sumado si es gravado. */
export function proformaLine(line: ProformaDraftLine) {
  const gross = roundMoney(line.quantity * line.price);
  const discount = roundMoney(gross * line.discountPercent / 100);
  const amount = roundMoney(gross - discount);
  const itbis = line.taxable ? roundMoney(amount * 0.18) : 0;
  return { gross, discount, amount, itbis, total: roundMoney(amount + itbis) };
}

export function proformaTotals(lines: ProformaDraftLine[]) {
  return lines.reduce((sum, line) => {
    const current = proformaLine(line);
    return {
      taxed: roundMoney(sum.taxed + (line.taxable ? current.amount : 0)),
      exempt: roundMoney(sum.exempt + (line.taxable ? 0 : current.amount)),
      discount: roundMoney(sum.discount + current.discount),
      itbis: roundMoney(sum.itbis + current.itbis),
      total: roundMoney(sum.total + current.total),
    };
  }, { taxed: 0, exempt: 0, discount: 0, itbis: 0, total: 0 });
}

export function proformaLineError(line: ProformaDraftLine): string | null {
  if (line.conceptId <= 0) return "Selecciona el concepto.";
  if (!line.description.trim() || line.description.length > 210) return "Escribe la descripción (máximo 210 caracteres).";
  if (!(line.quantity > 0) || !hasScale(line.quantity)) return "La cantidad debe ser mayor que cero, con dos decimales.";
  if (line.price < 0 || !hasScale(line.price)) return "El precio no puede ser negativo y admite dos decimales.";
  if (line.discountPercent < 0 || line.discountPercent > 100 || !hasScale(line.discountPercent)) return "El descuento debe estar entre 0 y 100.";
  return null;
}

// ---------- Comisiones ----------

export const COMMISSION_BUCKETS = ["0 a 30", "31 a 45", "46 a 60", "61 a 90", "Más de 90"] as const;

/** Porcentajes de comisión: uno igual para todos los tramos o uno por tramo; null si alguno no es válido. */
export function commissionRates(uniform: boolean, single: string, perBucket: string[]): number[] | null {
  const parse = (text: string) => {
    const value = Number(text.replace(",", ".").trim() || "0");
    return Number.isFinite(value) && value >= 0 && value <= 100 && hasScale(value) ? value : null;
  };
  if (uniform) {
    const value = parse(single);
    return value === null ? null : [value];
  }
  const values = perBucket.map(parse);
  return values.length === 5 && values.every((value): value is number => value !== null) ? values : null;
}

export function validRange(from: string, to: string): boolean {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(from) || !/^\d{4}-\d{2}-\d{2}$/.test(to) || from > to) return false;
  return (Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86_400_000 <= 370;
}

// ---------- Listas de precios ----------

export interface PriceListDraftLine { productId: number; unitId: number; price: number; productDescription: string; unitDescription: string }

export function priceListError(description: string, lines: PriceListDraftLine[]): string | null {
  if (!description.trim() || description.trim().length > 150) return "Escribe la descripción de la lista (máximo 150 caracteres).";
  if (lines.length === 0) return "Agrega al menos un producto.";
  if (lines.some(line => line.price < 0 || line.price > 999_999_999.99 || !hasScale(line.price))) return "Revisa los precios: deben ser positivos con dos decimales.";
  const keys = new Set(lines.map(line => `${line.productId}-${line.unitId}`));
  return keys.size === lines.length ? null : "Un producto con la misma unidad no puede repetirse.";
}
