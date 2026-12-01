import { describe, expect, it } from "vitest";
import { adjustmentTotal, insufficientProducts, todayInSantoDomingo, validAdjustmentLine } from "./adjustmentCalculations";

describe("ajustes de inventario", () => {
  const line = { productId: 1, unitId: 1, quantity: 1.5, unitPrice: 0.03 };
  it("redondea cada importe antes de sumar", () => {
    expect(adjustmentTotal([line, { ...line, quantity: 2, unitPrice: 0.01 }])).toBe(0.07);
  });
  it("acumula salidas de un producto repetido", () => {
    expect(insufficientProducts([line, { ...line, quantity: 2 }], { 1: 3 })).toEqual([1]);
    expect(insufficientProducts([line, { ...line, quantity: 2 }], { 1: 3.5 })).toEqual([]);
  });
  it("rechaza cantidad cero, decimales adicionales y valores no finitos", () => {
    expect(validAdjustmentLine(line)).toBe(true);
    for (const invalid of [{ quantity: 0 }, { quantity: 1.001 }, { unitPrice: -1 }, { unitPrice: 1.001 }, { quantity: Infinity }, { unitPrice: NaN }])
      expect(validAdjustmentLine({ ...line, ...invalid })).toBe(false);
  });
  it("usa el día de Santo Domingo en el límite UTC", () => {
    expect(todayInSantoDomingo(new Date("2026-10-03T02:00:00Z"))).toBe("2026-10-02");
    expect(todayInSantoDomingo(new Date("2026-10-03T04:00:00Z"))).toBe("2026-10-03");
  });
});
