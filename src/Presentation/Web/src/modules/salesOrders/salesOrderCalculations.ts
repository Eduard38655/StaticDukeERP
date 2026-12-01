/**
 * Cálculo de pedidos igual a la pantalla legacy (verificado contra dbo.invdbfdetpedidos y las líneas
 * recientes de dbo.invdbfdetcotizaciones, y replicado en SalesOrderService.CalculateLine del backend):
 * el precio incluye ITBIS; el importe es la base sin ITBIS antes del descuento (bruto / 1.18); el
 * descuento se aplica sobre esa base y el ITBIS es lo que resta del bruto descontado, de modo que el
 * total de la línea es exactamente el precio con ITBIS (395.00 → 334.75 + 60.25).
 * Total = subtotal − descuento + ITBIS.
 */
export interface SalesOrderCalculableLine {
  quantity: number;
  unitPrice: number;
  discountPercent: number;
  taxable: boolean;
}

export interface SalesOrderLineTotals {
  amount: number;
  discount: number;
  tax: number;
}

export interface SalesOrderTotals {
  subtotal: number;
  discount: number;
  tax: number;
  total: number;
}

const TAX_RATE = 0.18;

const roundMoney = (value: number) => Math.round((value + Number.EPSILON) * 100) / 100;

export function calculateSalesOrderLine(line: SalesOrderCalculableLine, customerTaxExempt = false): SalesOrderLineTotals {
  const gross = roundMoney(line.quantity * line.unitPrice);
  const taxable = line.taxable && !customerTaxExempt;
  const amount = taxable ? roundMoney(gross / (1 + TAX_RATE)) : gross;
  const discount = roundMoney(amount * line.discountPercent / 100);
  const discountedGross = roundMoney(gross * (1 - line.discountPercent / 100));
  const tax = taxable ? Math.max(roundMoney(discountedGross - (amount - discount)), 0) : 0;
  return { amount, discount, tax };
}

export function calculateSalesOrderTotals(lines: SalesOrderCalculableLine[], customerTaxExempt = false): SalesOrderTotals {
  const totals = lines.reduce(
    (accumulated, line) => {
      const current = calculateSalesOrderLine(line, customerTaxExempt);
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
