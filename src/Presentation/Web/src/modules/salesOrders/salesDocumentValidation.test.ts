import { describe, expect, it } from "vitest";
import { addSalesDocumentQuantities, hasSalesDocumentPrecision, isValidSalesDocumentLine } from "./salesDocumentValidation";

describe("sales document input precision", () => {
  it.each([0, 0.12, 0.29, 1.23, 1.230, 999_999_999.99])("accepts a representable input: %s", (value) => {
    expect(hasSalesDocumentPrecision(value)).toBe(true);
  });

  it.each([0.125, 0.1 + 0.2, 1.001, Number.NaN, Number.POSITIVE_INFINITY])("rejects precision loss and nonfinite input: %s", (value) => {
    expect(hasSalesDocumentPrecision(value)).toBe(false);
  });

  it("merges quantities without creating binary artifacts or rounding an invalid draft", () => {
    expect(addSalesDocumentQuantities(0.1, 0.2)).toBe(0.3);
    expect(addSalesDocumentQuantities(0.29, 0.01)).toBe(0.3);
    expect(addSalesDocumentQuantities(0.125, 1)).toBeNull();
    expect(addSalesDocumentQuantities(99_999_999, 0.01)).toBeNull();
  });

  it("enforces the API bounds without rounding user input", () => {
    const line = { quantity: 0.12, unitPrice: 395, discountPercent: 5.25 };
    expect(isValidSalesDocumentLine(line)).toBe(true);
    expect(isValidSalesDocumentLine({ ...line, quantity: 0.125 })).toBe(false);
    expect(isValidSalesDocumentLine({ ...line, quantity: 0 })).toBe(false);
    expect(isValidSalesDocumentLine({ ...line, unitPrice: 1_000_000_000 })).toBe(false);
    expect(isValidSalesDocumentLine({ ...line, discountPercent: 100.01 })).toBe(false);
    expect(line.quantity).toBe(0.12);
  });
});
