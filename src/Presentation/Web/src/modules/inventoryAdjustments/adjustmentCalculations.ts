import type { AdjustmentLineInput } from "./adjustmentApi";

export function roundMoney(value: number): number {
  return Math.round((value + Number.EPSILON * Math.abs(value)) * 100) / 100;
}

export function adjustmentTotal(lines: AdjustmentLineInput[]): number {
  return roundMoney(lines.reduce((total, line) => total + roundMoney(line.quantity * line.unitPrice), 0));
}

export function validAdjustmentLine(line: AdjustmentLineInput): boolean {
  return line.productId > 0 && line.unitId > 0 && Number.isFinite(line.quantity) && Number.isFinite(line.unitPrice) &&
    line.quantity > 0 && line.unitPrice >= 0 && Math.abs(line.quantity - roundMoney(line.quantity)) < 1e-9 &&
    Math.abs(line.unitPrice - roundMoney(line.unitPrice)) < 1e-9;
}

export function insufficientProducts(lines: AdjustmentLineInput[], stocks: Record<number, number>): number[] {
  const totals = new Map<number, number>();
  for (const line of lines) totals.set(line.productId, roundMoney((totals.get(line.productId) ?? 0) + line.quantity));
  return [...totals].filter(([id, quantity]) => stocks[id] !== undefined && quantity > stocks[id]).map(([id]) => id);
}

export function todayInSantoDomingo(date = new Date()): string {
  const parts = new Intl.DateTimeFormat("en-US", { timeZone: "America/Santo_Domingo", year: "numeric", month: "2-digit", day: "2-digit" }).formatToParts(date);
  const value = (name: string) => parts.find((part) => part.type === name)?.value ?? "";
  return `${value("year")}-${value("month")}-${value("day")}`;
}

export function formatDate(value: string): string {
  const [year, month, day] = value.slice(0, 10).split("-");
  return `${day}/${month}/${year}`;
}

export const money = new Intl.NumberFormat("es-DO", { style: "currency", currency: "DOP" });
export const quantities = new Intl.NumberFormat("es-DO", { maximumFractionDigits: 2 });
