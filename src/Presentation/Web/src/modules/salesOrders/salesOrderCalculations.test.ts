import { describe, expect, it } from "vitest";
import { calculateSalesOrderLine, calculateSalesOrderTotals } from "./salesOrderCalculations";

describe("salesOrderCalculations", () => {
  it("el total de la línea es exactamente el precio con ITBIS (cotización E000003157)", () => {
    expect(calculateSalesOrderLine({ quantity: 1, unitPrice: 395, discountPercent: 0, taxable: true }))
      .toEqual({ amount: 334.75, discount: 0, tax: 60.25 });
    expect(calculateSalesOrderTotals([{ quantity: 1, unitPrice: 395, discountPercent: 0, taxable: true }]))
      .toEqual({ subtotal: 334.75, discount: 0, tax: 60.25, total: 395 });
  });

  it("reproduce los totales del pedido legacy G000000001", () => {
    const lines = [
      { quantity: 4.5, unitPrice: 215, discountPercent: 0, taxable: true },
      { quantity: 10, unitPrice: 240, discountPercent: 0, taxable: true },
      { quantity: 5, unitPrice: 235, discountPercent: 0, taxable: true },
    ];
    expect(calculateSalesOrderLine(lines[0])).toEqual({ amount: 819.92, discount: 0, tax: 147.58 });
    expect(calculateSalesOrderTotals(lines)).toEqual({ subtotal: 3849.58, discount: 0, tax: 692.92, total: 4542.5 });
  });

  it("aplica el descuento sobre la base sin ITBIS (cotizaciones E000003156 y E000003050)", () => {
    expect(calculateSalesOrderLine({ quantity: 1, unitPrice: 1100, discountPercent: 5, taxable: true }))
      .toEqual({ amount: 932.2, discount: 46.61, tax: 159.41 });
    expect(calculateSalesOrderLine({ quantity: 7, unitPrice: 365, discountPercent: 25, taxable: true }))
      .toEqual({ amount: 2165.25, discount: 541.31, tax: 292.31 });
  });

  it("no calcula ITBIS para productos exentos ni clientes sin ITBIS", () => {
    expect(calculateSalesOrderLine({ quantity: 2, unitPrice: 100, discountPercent: 0, taxable: false }))
      .toEqual({ amount: 200, discount: 0, tax: 0 });
    expect(calculateSalesOrderLine({ quantity: 2, unitPrice: 100, discountPercent: 0, taxable: true }, true))
      .toEqual({ amount: 200, discount: 0, tax: 0 });
  });
});
