import { describe, expect, it } from "vitest";
import {
  intervalCodeFromVehicle,
  nextChangeDate,
  nextChangeMileage,
  timeCodeFromVehicle,
  timeLabel,
} from "./oilChangeSchedule";

describe("oilChangeSchedule", () => {
  it("reproduce los datos guardados por el legacy", () => {
    // AA28107 (vehículo 6/2): kms_anterior 146650 → kmscam 151650; 21/07/2026 → 19/09/2026.
    expect(nextChangeMileage(146650, 6)).toBe(151650);
    expect(nextChangeDate(new Date(2026, 6, 21), 2)).toBe("2026-09-19");
    // P830447 (vehículo 9/4): 220200 → 228200; 10/01/2026 → 09/07/2026 (180 días).
    expect(nextChangeMileage(220200, 9)).toBe(228200);
    expect(nextChangeDate(new Date(2026, 0, 10), 4)).toBe("2026-07-09");
  });

  it("deja el próximo cambio en 0 sin lectura, como el legacy", () => {
    expect(nextChangeMileage(0, 3)).toBe(0);
  });

  it("acepta códigos legacy y km completos en el vehículo", () => {
    expect(intervalCodeFromVehicle(3)).toBe(3);
    expect(intervalCodeFromVehicle(5000)).toBe(6);
    expect(intervalCodeFromVehicle(4321)).toBe(0);
    expect(timeCodeFromVehicle(4)).toBe(4);
    expect(timeCodeFromVehicle(7)).toBe(0);
    expect(timeLabel(1)).toBe("1 MES");
    expect(timeLabel(6)).toBe("10 MESES");
  });
});
