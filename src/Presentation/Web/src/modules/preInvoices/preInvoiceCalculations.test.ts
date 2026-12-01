import { describe, expect, it } from "vitest";
import { calculateLine, calculatePreInvoice } from "./preInvoiceCalculations";

describe("pre-invoice totals", () => {
  it("extracts included ITBIS after discount", () => {
    expect(calculateLine({ quantity: 2, unitPrice: 118, discountPercent: 10, taxable: true }))
      .toEqual({ subtotal: 180, discount: 23.6, tax: 32.4, total: 212.4 });
  });

  it("adds taxable and exempt lines", () => {
    expect(calculatePreInvoice([
      { quantity: 1, unitPrice: 118, discountPercent: 0, taxable: true },
      { quantity: 2, unitPrice: 50, discountPercent: 0, taxable: false },
    ])).toEqual({ subtotal: 200, discount: 0, tax: 18, total: 218 });
  });
});
