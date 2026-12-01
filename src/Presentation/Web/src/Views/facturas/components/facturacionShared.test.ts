import { describe, expect, it } from "vitest";
import { formatPaymentAmount } from "./facturacionShared";

describe("formatPaymentAmount", () => {
  it("separa los miles en los montos de pago", () => {
    expect(formatPaymentAmount(2000)).toBe("2,000");
  });

  it("conserva hasta dos decimales", () => {
    expect(formatPaymentAmount(1250.75)).toBe("1,250.75");
  });

  it("deja vacío un monto en cero", () => {
    expect(formatPaymentAmount(0)).toBe("");
  });

  it("normaliza montos inválidos", () => {
    expect(formatPaymentAmount(Number.NaN)).toBe("0");
    expect(formatPaymentAmount(-1)).toBe("0");
  });
});
