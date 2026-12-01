import { describe, expect, it } from "vitest";
import { calculateSalesReturn, validateReturnQuantities } from "./salesReturnCalculations";
import type { SalesReturnInvoice } from "./salesReturnApi";

const invoice: SalesReturnInvoice = {
  number: "A000000001", date: "2026-10-02", ncf: "", clientName: "Cliente", clientTaxId: "",
  invoiceKind: 0, total: 34, returnedTotal: 0, clientAddress: "", clientId: 1, salespersonId: 1,
  balance: 0, branch: 1, warehouse: 1, currency: 1, exchangeRate: 1,
  lines: [{ order: 1, productId: 20, unitId: 1, description: "Artículo", unit: "UD", soldQuantity: 3,
    returnedQuantity: 0, availableQuantity: 3, unitPrice: 10, discount: 1, tax: 5, taxRate: 18 }],
};

describe("devoluciones parciales", () => {
  it("distribuye todos los centavos de descuento e ITBIS", () => {
    const parts = [0, 1, 2].map((returnedQuantity) => calculateSalesReturn({ ...invoice,
      lines: [{ ...invoice.lines[0], returnedQuantity }] }, { 1: "1" }, true));
    expect(parts.reduce((sum, part) => sum + part.subtotal, 0)).toBe(29);
    expect(parts.reduce((sum, part) => sum + part.tax, 0)).toBe(5);
  });
  it("permite devolución sin ITBIS", () => {
    expect(calculateSalesReturn(invoice, { 1: "3" }, false)).toEqual({ subtotal: 29, tax: 0, total: 29, selected: 1 });
  });
  it.each(["-1", "4", "NaN", "0.001"])("rechaza cantidad inválida %s", (value) => {
    expect(validateReturnQuantities(invoice, { 1: value })).not.toBeNull();
  });
  it("acepta cantidades representables por el procedimiento SQL", () => {
    expect(validateReturnQuantities(invoice, { 1: "0.25" })).toBeNull();
  });
});
