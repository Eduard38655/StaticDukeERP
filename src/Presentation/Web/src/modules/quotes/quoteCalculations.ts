/**
 * Cálculo de cotizaciones igual al sistema legacy (verificado contra dbo.invdbfdetcotizaciones y
 * replicado en QuoteService.CalculateLine del backend): el precio incluye ITBIS; el importe es la
 * base sin ITBIS antes del descuento; el descuento se aplica sobre esa base y el ITBIS se calcula
 * sobre la base ya descontada. Total = subtotal − descuento + ITBIS.
 */
export interface QuoteCalculableLine {
  quantity: number;
  unitPrice: number;
  discountPercent: number;
  taxable: boolean;
}

export interface QuoteLineTotals {
  amount: number;
  discount: number;
  tax: number;
}

export interface QuoteTotals {
  subtotal: number;
  discount: number;
  tax: number;
  total: number;
}

const TAX_RATE = 0.18;

const roundMoney = (value: number) => Math.round((value + Number.EPSILON) * 100) / 100;

export function calculateQuoteLine(line: QuoteCalculableLine, customerTaxExempt = false): QuoteLineTotals {
  const gross = roundMoney(line.quantity * line.unitPrice);
  const taxable = line.taxable && !customerTaxExempt;
  const amount = taxable ? roundMoney(gross / (1 + TAX_RATE)) : gross;
  const discount = roundMoney(amount * line.discountPercent / 100);
  const tax = taxable ? roundMoney((amount - discount) * TAX_RATE) : 0;
  return { amount, discount, tax };
}

export function calculateQuoteTotals(lines: QuoteCalculableLine[], customerTaxExempt = false): QuoteTotals {
  const totals = lines.reduce(
    (accumulated, line) => {
      const current = calculateQuoteLine(line, customerTaxExempt);
      return {
        subtotal: roundMoney(accumulated.subtotal + current.amount),
        discount: roundMoney(accumulated.discount + current.discount),
        tax: roundMoney(accumulated.tax + current.tax),
      };
    },
    { subtotal: 0, discount: 0, tax: 0 },
  );
  return { ...totals, total: roundMoney(totals.subtotal - totals.discount + totals.tax) };
}
