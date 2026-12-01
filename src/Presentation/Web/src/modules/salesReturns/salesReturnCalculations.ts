import type { SalesReturnInvoice } from "./salesReturnApi";

export function calculateSalesReturn(invoice: SalesReturnInvoice | null, quantities: Record<number, string>, returnTax: boolean) {
  let subtotal = 0;
  let tax = 0;
  let selected = 0;
  for (const line of invoice?.lines ?? []) {
    const amount = Number(quantities[line.order] ?? 0);
    if (!Number.isFinite(amount) || amount <= 0 || line.soldQuantity <= 0) continue;
    selected += 1;
    const previous = line.returnedQuantity / line.soldQuantity;
    const current = (line.returnedQuantity + amount) / line.soldQuantity;
    const originalSubtotal = round(line.soldQuantity * line.unitPrice - line.discount);
    subtotal += round(originalSubtotal * current) - round(originalSubtotal * previous);
    if (returnTax) tax += round(line.tax * current) - round(line.tax * previous);
  }
  return { subtotal: round(subtotal), tax: round(tax), total: round(subtotal + tax), selected };
}

export function validateReturnQuantities(invoice: SalesReturnInvoice, quantities: Record<number, string>): string | null {
  for (const line of invoice.lines) {
    const value = Number(quantities[line.order] ?? 0);
    if (!Number.isFinite(value) || value < 0 || value > line.availableQuantity)
      return `La cantidad de ${line.description} debe estar entre 0 y ${line.availableQuantity}.`;
    if (Math.abs(value - round(value)) > 1e-8) return "Las cantidades a devolver admiten hasta dos decimales.";
  }
  return null;
}

function round(value: number): number { return Math.round((value + Number.EPSILON) * 100) / 100; }
