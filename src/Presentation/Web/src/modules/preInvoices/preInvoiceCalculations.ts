export interface CalculableLine {
  quantity: number;
  unitPrice: number;
  discountPercent: number;
  taxable: boolean;
}

export interface LineTotals {
  subtotal: number;
  discount: number;
  tax: number;
  total: number;
}

const roundMoney = (value: number) => Math.round((value + Number.EPSILON) * 100) / 100;

export function calculateLine(line: CalculableLine): LineTotals {
  const gross = roundMoney(line.quantity * line.unitPrice);
  const discount = roundMoney(gross * line.discountPercent / 100);
  const total = roundMoney(gross - discount);
  const tax = line.taxable ? roundMoney(total - total / 1.18) : 0;
  return { subtotal: roundMoney(total - tax), discount, tax, total };
}

export function calculatePreInvoice(lines: CalculableLine[]): LineTotals {
  return lines.reduce<LineTotals>((totals, line) => {
    const current = calculateLine(line);
    return {
      subtotal: roundMoney(totals.subtotal + current.subtotal),
      discount: roundMoney(totals.discount + current.discount),
      tax: roundMoney(totals.tax + current.tax),
      total: roundMoney(totals.total + current.total),
    };
  }, { subtotal: 0, discount: 0, tax: 0, total: 0 });
}
