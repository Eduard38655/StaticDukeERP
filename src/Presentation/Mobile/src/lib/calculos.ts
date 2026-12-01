// Mismo cálculo que Web (modules/preInvoices/preInvoiceCalculations.ts):
// el precio incluye ITBIS cuando el producto está gravado.
export interface LineaCalculable {
  quantity: number;
  unitPrice: number;
  discountPercent: number;
  taxable: boolean;
}

export interface Totales {
  subtotal: number;
  discount: number;
  tax: number;
  total: number;
}

const redondear = (valor: number) => Math.round((valor + Number.EPSILON) * 100) / 100;

export function calcularLinea(linea: LineaCalculable): Totales {
  const bruto = redondear(linea.quantity * linea.unitPrice);
  const discount = redondear(bruto * linea.discountPercent / 100);
  const total = redondear(bruto - discount);
  const tax = linea.taxable ? redondear(total - total / 1.18) : 0;
  return { subtotal: redondear(total - tax), discount, tax, total };
}

export function calcularTotales(lineas: LineaCalculable[]): Totales {
  return lineas.reduce<Totales>((acumulado, linea) => {
    const actual = calcularLinea(linea);
    return {
      subtotal: redondear(acumulado.subtotal + actual.subtotal),
      discount: redondear(acumulado.discount + actual.discount),
      tax: redondear(acumulado.tax + actual.tax),
      total: redondear(acumulado.total + actual.total),
    };
  }, { subtotal: 0, discount: 0, tax: 0, total: 0 });
}
