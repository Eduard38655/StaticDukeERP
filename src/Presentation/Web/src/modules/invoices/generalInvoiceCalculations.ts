import type { CalculableLine } from "@/modules/preInvoices/preInvoiceCalculations";
import { TAX_EXEMPT_NCF_TYPES } from "./invoiceCalculations";

export const roundMoney = (value: number) => Math.round((value + Number.EPSILON) * 100) / 100;

export function calculateGeneralLine(line: CalculableLine, ncfType: string, customerTaxExempt = false) {
  const gross = roundMoney(line.quantity * line.unitPrice);
  const priceIncludesTax = line.taxable && !customerTaxExempt;
  const subtotal = priceIncludesTax ? roundMoney(gross / 1.18) : gross;
  const discount = roundMoney(subtotal * line.discountPercent / 100);
  const discountedGross = roundMoney(gross * (1 - line.discountPercent / 100));
  const taxable = priceIncludesTax && !TAX_EXEMPT_NCF_TYPES.has(ncfType);
  const tax = taxable ? Math.max(0, roundMoney(discountedGross - (subtotal - discount))) : 0;
  return { subtotal, discount, tax, total: roundMoney(subtotal - discount + tax) };
}

export function calculateGeneralTotals(lines: CalculableLine[], ncfType: string, customerTaxExempt = false) {
  return lines.reduce((total, line) => {
    const current = calculateGeneralLine(line, ncfType, customerTaxExempt);
    return {
      subtotal: roundMoney(total.subtotal + current.subtotal),
      discount: roundMoney(total.discount + current.discount),
      tax: roundMoney(total.tax + current.tax),
      total: roundMoney(total.total + current.total),
    };
  }, { subtotal: 0, discount: 0, tax: 0, total: 0 });
}

export function calculateGeneralPayments(total: number, cash: number, card: number, check: number) {
  const validInputs = [total, cash, card, check].every(value => Number.isFinite(value) && value >= 0);
  const nonCash = roundMoney(card + check);
  const requiredCash = Math.max(0, roundMoney(total - nonCash));
  const appliedCash = Math.min(cash, requiredCash);
  const change = Math.max(0, roundMoney(cash - requiredCash));
  return {
    appliedCash,
    change,
    valid: validInputs && nonCash <= total && roundMoney(appliedCash + nonCash) === total,
  };
}
