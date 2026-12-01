import { describe, expect, it } from "vitest";
import { invoicePrintSchema } from "./invoiceApi";
import { isElectronicNcf, legacyHeaderVisibility, ncfType, ncfTypeDescription } from "./invoiceLegacyPrint";

describe("INVREPVENTAS01 (factura 1/2 página con e-NCF)", () => {
  it("describe el comprobante por su tipo", () => {
    expect(ncfType("E310000000123")).toBe("31");
    expect(ncfTypeDescription("E310000000123")).toBe("Factura de crédito fiscal electrónica");
    expect(ncfTypeDescription("B0200001234")).toBe("Factura de consumo");
    expect(ncfTypeDescription("")).toBe("");
    expect(isElectronicNcf("E320000000001")).toBe(true);
  });

  it("aplica los printwhen de vencimiento (no 32), moneda (no 02) y tasa (> 1)", () => {
    expect(legacyHeaderVisibility("E320000000001", 1)).toEqual({ ncfDueDate: false, currency: true, exchangeRate: false });
    expect(legacyHeaderVisibility("B0200000001", 58.5)).toEqual({ ncfDueDate: true, currency: false, exchangeRate: true });
    expect(legacyHeaderVisibility("", 1)).toEqual({ ncfDueDate: false, currency: false, exchangeRate: false });
  });

  it("acepta respuestas con y sin los campos legacy", () => {
    const base = {
      company: null, isWorkshop: false, number: "B000000001", date: "2026-11-05", ncf: "", ncfDueDate: null, invoiceKind: 0,
      clientName: "C", clientTaxId: "", clientAddress: "", salespersonName: "", plate: "", vehicleDescription: "", mileage: 0,
      nextChangeDate: null, comment: "", subtotal: 1, discount: 0, tax: 0, total: 1, cashAmount: 1, cardAmount: 0, checkAmount: 0,
      lines: [{ description: "X", quantity: 1, unit: "UND", unitPrice: 1, discountPercent: 0, discount: 0, tax: 0, amount: 1 }],
    };
    expect(invoicePrintSchema.parse(base).legacy).toBeUndefined();
    const parsed = invoicePrintSchema.parse({
      ...base,
      lines: [{ ...base.lines[0], productCode: 415 }],
      legacy: { time: "09:07:28", dueDate: null, orderReference: "", clientPhone: "", currencyName: "PESOS", currencyAbbreviation: "RD$", exchangeRate: 1, cancelled: true, taxed: 1, exempt: 0, securityCode: "ABC123", signedAt: "2026-07-27T09:06:06", userName: "CAJERO" },
    });
    expect(parsed.legacy?.cancelled).toBe(true);
    expect(parsed.lines[0].productCode).toBe(415);
  });
});
