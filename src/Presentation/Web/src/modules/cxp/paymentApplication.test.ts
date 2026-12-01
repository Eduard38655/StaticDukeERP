import { describe, expect, it } from "vitest";
import {
    amountForFullBalance,
    isValidPaymentApplication,
    paymentApplicationError,
} from "./paymentApplication";

describe("CxP payment application amounts", () => {
  it("selects the complete outstanding balance at currency precision", () => {
    expect(amountForFullBalance(25_000)).toBe(25_000);
    expect(amountForFullBalance(25_000.125)).toBe(25_000.13);
  });

  it("supports repeated reselection after a manual partial amount", () => {
    const pendingBalance = 25_000;
    let selectedAmount = amountForFullBalance(pendingBalance);
    let fullBalanceChecked = true;

    selectedAmount = 15_000;
    fullBalanceChecked = false;
    expect([selectedAmount, fullBalanceChecked]).toEqual([15_000, false]);

    selectedAmount = amountForFullBalance(pendingBalance);
    fullBalanceChecked = true;
    expect([selectedAmount, fullBalanceChecked]).toEqual([25_000, true]);

    selectedAmount = 1_000;
    fullBalanceChecked = false;
    selectedAmount = amountForFullBalance(pendingBalance);
    fullBalanceChecked = true;
    expect([selectedAmount, fullBalanceChecked]).toEqual([25_000, true]);
  });

  it("rejects negative, over-balance, zero-balance, and sub-cent applications", () => {
    expect(isValidPaymentApplication(-1, 100)).toBe(false);
    expect(isValidPaymentApplication(100.01, 100)).toBe(false);
    expect(isValidPaymentApplication(1, 0)).toBe(false);
    expect(isValidPaymentApplication(1.001, 100)).toBe(false);
  });

  it("accepts a valid partial or exact-balance application", () => {
    expect(isValidPaymentApplication(15, 100)).toBe(true);
    expect(isValidPaymentApplication(100, 100)).toBe(true);
  });

  it("returns actionable validation messages", () => {
    expect(paymentApplicationError(Number.NaN, 100)).toContain("numérico");
    expect(paymentApplicationError(-1, 100)).toContain("negativo");
    expect(paymentApplicationError(0, 100)).toContain("mayor que cero");
    expect(paymentApplicationError(1, 0)).toContain("no tiene balance");
    expect(paymentApplicationError(1.001, 100)).toContain("dos decimales");
    expect(paymentApplicationError(101, 100)).toContain("superar");
    expect(paymentApplicationError(15, 100)).toBeUndefined();
  });
});