import { describe, expect, it } from "vitest";
import { dropIndex, moveItem, rowShift } from "./reorder";

describe("moveItem", () => {
  it("mueve una línea hacia abajo", () => {
    expect(moveItem(["a", "b", "c", "d"], 0, 2)).toEqual(["b", "c", "a", "d"]);
  });

  it("mueve una línea hacia arriba", () => {
    expect(moveItem(["a", "b", "c", "d"], 3, 1)).toEqual(["a", "d", "b", "c"]);
  });

  it("no altera el arreglo original ni acepta posiciones fuera de rango", () => {
    const items = ["a", "b"];
    expect(moveItem(items, 0, 5)).toEqual(["a", "b"]);
    expect(moveItem(items, -1, 0)).toEqual(["a", "b"]);
    expect(moveItem(items, 1, 0)).toEqual(["b", "a"]);
    expect(items).toEqual(["a", "b"]);
  });
});

describe("dropIndex", () => {
  // Cuatro filas de 40 px: centros en 20, 60, 100 y 140.
  const rows = [0, 40, 80, 120].map((top) => ({ top, height: 40 }));

  it("se queda en su lugar mientras no cruce el centro de una vecina", () => {
    expect(dropIndex(rows, 1, 60)).toBe(1);
    expect(dropIndex(rows, 1, 99)).toBe(1);
  });

  it("baja al cruzar el centro de la siguiente fila", () => {
    expect(dropIndex(rows, 1, 101)).toBe(2);
    expect(dropIndex(rows, 0, 500)).toBe(3);
  });

  it("sube al cruzar el centro de la fila anterior", () => {
    expect(dropIndex(rows, 2, 59)).toBe(1);
    expect(dropIndex(rows, 3, -10)).toBe(0);
  });
});

describe("rowShift", () => {
  it("sube las filas que quedan entre el origen y el destino al bajar", () => {
    expect([0, 1, 2, 3].map((index) => rowShift(index, 0, 2, 40))).toEqual([0, -40, -40, 0]);
  });

  it("baja las filas que quedan entre el destino y el origen al subir", () => {
    expect([0, 1, 2, 3].map((index) => rowShift(index, 3, 1, 40))).toEqual([0, 40, 40, 0]);
  });
});
