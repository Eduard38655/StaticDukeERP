import { calculatePreInvoice, type CalculableLine, type LineTotals } from "@/modules/preInvoices/preInvoiceCalculations";

export const TAX_EXEMPT_NCF_TYPES = new Set(["44", "46"]);

export function calculateInvoiceTotals(lines: CalculableLine[], ncfType: string): LineTotals {
  if (!TAX_EXEMPT_NCF_TYPES.has(ncfType)) return calculatePreInvoice(lines);
  const totals = calculatePreInvoice(lines);
  return { ...totals, tax: 0, total: totals.subtotal };
}

export function calculateCreditSplit(total: number, creditLimit: number, currentBalance: number) {
  const availableCredit = Math.max(0, Math.round((creditLimit - currentBalance + Number.EPSILON) * 100) / 100);
  const creditAmount = Math.min(total, availableCredit);
  const paymentDue = Math.max(0, Math.round((total - creditAmount + Number.EPSILON) * 100) / 100);
  return { availableCredit, creditAmount, paymentDue };
}
