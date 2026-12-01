import { describe, expect, it } from "vitest";
import { calculateQuoteLine, calculateQuoteTotals } from "./quoteCalculations";

describe("quoteCalculations", () => {
  it("separa el ITBIS incluido en el precio como la pantalla legacy", () => {
    expect(calculateQuoteLine({ quantity: 1, unitPrice: 445, discountPercent: 0, taxable: true }))
      .toEqual({ amount: 377.12, discount: 0, tax: 67.88 });
    expect(calculateQuoteTotals([{ quantity: 1, unitPrice: 445, discountPercent: 0, taxable: true }]))
      .toEqual({ subtotal: 377.12, discount: 0, tax: 67.88, total: 445 });
  });

  it("aplica el descuento sobre la base sin ITBIS (cotización E000003156)", () => {
    const lines = [
      { quantity: 1, unitPrice: 975, discountPercent: 5, taxable: true },
      { quantity: 1, unitPrice: 850, discountPercent: 5, taxable: true },
      { quantity: 1, unitPrice: 1100, discountPercent: 5, taxable: true },
    ];
    expect(calculateQuoteLine(lines[0])).toEqual({ amount: 826.27, discount: 41.31, tax: 141.29 });
    expect(calculateQuoteTotals(lines)).toEqual({ subtotal: 2478.81, discount: 123.94, tax: 423.88, total: 2778.75 });
  });

  it("no calcula ITBIS para productos exentos ni clientes sin ITBIS", () => {
    expect(calculateQuoteLine({ quantity: 2, unitPrice: 100, discountPercent: 0, taxable: false }))
      .toEqual({ amount: 200, discount: 0, tax: 0 });
    expect(calculateQuoteLine({ quantity: 2, unitPrice: 100, discountPercent: 0, taxable: true }, true))
      .toEqual({ amount: 200, discount: 0, tax: 0 });
  });
});
