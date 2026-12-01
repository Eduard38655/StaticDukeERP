import { describe, expect, it } from "vitest";
import { PLATE_PREFIX_GROUPS, plateFromPaste, plateInputError, splitDominicanPlate } from "./dominicanPlate";

describe("captura de placas dominicanas", () => {
  it.each(["AA", "OE", "OF", "OM", "OP", "OI", "EA", "EG", "EI", "EL", "ED", "EM", "WD", "VC", "EX", "YX", "NZ", "DD", "PP"])("separa %s sin confundirlo con un prefijo de una letra", (prefix) => {
    expect(splitDominicanPlate(`${prefix}001234`)).toEqual({ prefix, digits: "001234" });
  });

  it.each(PLATE_PREFIX_GROUPS.flatMap((group) => group.prefixes.map(([prefix]) => prefix)))("conserva los ceros del prefijo %s", (prefix) => {
    expect(splitDominicanPlate(`${prefix}01`)).toEqual({ prefix, digits: "01" });
  });

  it("permite una búsqueda parcial y dígitos antes de elegir el prefijo", () => {
    expect(splitDominicanPlate("AA")).toEqual({ prefix: "AA", digits: "" });
    expect(splitDominicanPlate("0012")).toEqual({ prefix: "", digits: "0012" });
    expect(splitDominicanPlate("")).toEqual({ prefix: "", digits: "" });
  });

  it("normaliza placas pegadas sin convertir el número a un entero", () => {
    expect(plateFromPaste(" aa - 001234 ", 10)).toBe("AA001234");
    expect(plateFromPaste("001234", 10, "G")).toBe("G001234");
    expect(plateFromPaste("O01", 10, "G")).toBe("O01");
  });

  it("limita el pegado contando las letras y los números", () => {
    expect(plateFromPaste("AA00123456789", 10)).toBe("AA00123456");
    expect(plateFromPaste("00123456789", 10, "G")).toBe("G001234567");
  });

  it("conserva formatos especiales para la entrada libre", () => {
    expect(splitDominicanPlate("XY-00123")).toBeNull();
    expect(splitDominicanPlate("A12B34")).toBeNull();
    expect(plateFromPaste(" xy-00123 ", 10)).toBe("XY-00123");
    expect(plateInputError("XY-00123", true, 10)).toBe("");
  });

  it("exige prefijo y dígitos solo al crear, sin longitud fija por categoría", () => {
    expect(plateInputError("00123", true, 10)).toBe("Selecciona el prefijo de la placa.");
    expect(plateInputError("AA", true, 10)).toBe("Escribe los números de la placa.");
    expect(plateInputError("AA", false, 10)).toBe("");
    expect(plateInputError("O01", true, 10)).toBe("");
    expect(plateInputError("AA123456789", true, 10)).toBe("La placa admite hasta 10 caracteres.");
  });
});
