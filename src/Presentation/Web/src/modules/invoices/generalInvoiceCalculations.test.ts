import { describe, expect, it } from "vitest";
import { calculateGeneralLine, calculateGeneralPayments, calculateGeneralTotals } from "./generalInvoiceCalculations";

const line = { quantity: 1, unitPrice: 395, discountPercent: 10, taxable: true };

describe("general invoice calculations", () => {
  it("keeps tax when no NCF is requested, with consistent base discounts", () => {
    expect(calculateGeneralLine(line, "")).toEqual({ subtotal: 334.75, discount: 33.48, tax: 54.23, total: 355.5 });
    expect(calculateGeneralLine(line, "31")).toEqual(calculateGeneralLine(line, ""));
  });
  it("handles fiscal and customer exemptions separately", () => {
    expect(calculateGeneralLine({ ...line, discountPercent: 0 }, "44").total).toBe(334.75);
    expect(calculateGeneralLine(line, "31", true)).toEqual({ subtotal: 395, discount: 39.5, tax: 0, total: 355.5 });
    expect(calculateGeneralLine({ ...line, taxable: false }, "31").tax).toBe(0);
  });
  it("adds multiple lines without subtracting discounts twice", () => {
    expect(calculateGeneralTotals([line, { ...line, taxable: false }], "32")).toEqual({ subtotal: 729.75, discount: 72.98, tax: 54.23, total: 711 });
  });
  it("applies only the required cash and returns the rest as change", () => {
    expect(calculateGeneralPayments(395, 500, 100, 0)).toEqual({ appliedCash: 295, change: 205, valid: true });
    expect(calculateGeneralPayments(395, 294, 100, 0).valid).toBe(false);
    expect(calculateGeneralPayments(395, 0, 396, 0).valid).toBe(false);
    expect(calculateGeneralPayments(395, Number.NaN, 0, 0).valid).toBe(false);
  });
});
