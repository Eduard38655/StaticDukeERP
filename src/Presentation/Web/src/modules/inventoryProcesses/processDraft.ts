import type { PurchaseLineInput } from "./processApi";

/** Convierte texto decimal ("1,5" o "1.5") a número si respeta la escala máxima; null si es inválido. */
export function parseDecimal(text: string, decimals: number, { allowZero = true } = {}): number | null {
  const clean = text.trim().replace(/\s/g, "").replace(",", ".");
  if (!/^\d+(\.\d+)?$/.test(clean)) return null;
  const fraction = clean.split(".")[1] ?? "";
  if (fraction.length > decimals) return null;
  const value = Number(clean);
  if (!Number.isFinite(value) || value < 0 || (!allowZero && value === 0)) return null;
  return value;
}

export interface DraftLine {
  key: string;
  productId: number;
  productName: string;
  unitId: number;
  unitName: string;
  quantity: string;
  unitPrice: string;
  discount: string;
}

export interface LineValidation {
  lines: PurchaseLineInput[];
  errors: Record<string, string>;
}

/** Valida renglones de compra/orden con la precisión del procedimiento: cantidad 2, precio 5, descuento 2. */
export function validatePurchaseLines(lines: DraftLine[]): LineValidation {
  const errors: Record<string, string> = {};
  const result: PurchaseLineInput[] = [];
  const seen = new Set<number>();
  for (const line of lines) {
    const quantity = parseDecimal(line.quantity, 2, { allowZero: false });
    const unitPrice = parseDecimal(line.unitPrice, 5);
    const discount = line.discount.trim() === "" ? 0 : parseDecimal(line.discount, 2);
    if (seen.has(line.productId)) errors[line.key] = "Producto repetido: combine las cantidades en un solo renglón.";
    else if (quantity === null) errors[line.key] = "Cantidad positiva con hasta 2 decimales.";
    else if (unitPrice === null) errors[line.key] = "Precio con hasta 5 decimales.";
    else if (discount === null) errors[line.key] = "Descuento con hasta 2 decimales.";
    else if (discount > Math.round(quantity * unitPrice * 100) / 100) errors[line.key] = "El descuento supera el importe del renglón.";
    seen.add(line.productId);
    if (!errors[line.key] && quantity !== null && unitPrice !== null && discount !== null)
      result.push({ productId: line.productId, unitId: line.unitId, quantity, unitPrice, discount });
  }
  return { lines: result, errors };
}

export const taxModes = [
  { value: "3", text: "ITBIS sumado al precio" },
  { value: "2", text: "ITBIS incluido en el precio" },
  { value: "1", text: "Sin ITBIS" },
];

export function todayInSantoDomingo(now = new Date()): string {
  const parts = new Intl.DateTimeFormat("en", { timeZone: "America/Santo_Domingo", year: "numeric", month: "2-digit", day: "2-digit" }).formatToParts(now);
  return ["year", "month", "day"].map((type) => parts.find((part) => part.type === type)?.value).join("-");
}

export function addDays(date: string, days: number): string {
  const value = new Date(`${date}T12:00:00Z`);
  value.setUTCDate(value.getUTCDate() + days);
  return value.toISOString().slice(0, 10);
}

const money = new Intl.NumberFormat("es-DO", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const quantity = new Intl.NumberFormat("es-DO", { maximumFractionDigits: 4 });
export const formatMoney = (value: number) => money.format(value);
export const formatQuantity = (value: number) => quantity.format(value);
export const formatDate = (value: string) => {
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(value);
  return match ? `${match[3]}/${match[2]}/${match[1]}` : value;
};

export const denominations = [2000, 1000, 500, 200, 100, 50, 25, 20, 10, 5, 1] as const;

/** Réplica de CashClosingRules (API): solo vista previa; el total que se guarda lo calcula el servidor. */
export function cashDeclared(counts: Record<number, number>, amounts: { openingCash: number; checks: number; cards: number; dollars: number; dollarRate: number; deposits: number; other: number }) {
  const cash = denominations.reduce((sum, value) => sum + value * (counts[value] ?? 0), 0);
  const dollarTotal = Math.round(amounts.dollars * amounts.dollarRate * 100) / 100;
  const declared = Math.round((cash - amounts.openingCash + amounts.checks + amounts.cards + dollarTotal + amounts.deposits + amounts.other) * 100) / 100;
  return { cash, dollarTotal, declared };
}

export const statusLabel = (rawStatus: number) => rawStatus === 0 ? "Activo" : rawStatus === 1 ? "Anulado" : `Código ${rawStatus}`;

export const errorMessage = (error: unknown) => error instanceof Error ? error.message : "No se pudo completar la operación. Intenta de nuevo.";
