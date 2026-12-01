import { describe, expect, it } from "vitest";
import { formatosFrxNomina, prestamosResumidos } from "./nominaLogic";

const prestamo = (numero: string, fecha: string, codigoEmpleado: number, balance: number, nulo = 0) => ({
  numero, fecha, codigoEmpleado, nombreEmpleado: codigoEmpleado === 1 ? "ANA" : "BETO", departamento: "TALLER", balance, nulo,
});

describe("reportes FRX de nómina (ola 3)", () => {
  it("nomrepprestamos003 resume una línea por empleado con el último préstamo y Σ balance de los activos", () => {
    const filas = prestamosResumidos([
      prestamo("P0001", "2026-01-10", 2, 100),
      prestamo("P0003", "2026-03-01", 1, 50.1),
      prestamo("P0002", "2026-02-01", 1, 25.2),
      prestamo("P0004", "2026-04-01", 1, 999, 1),
    ]);
    expect(filas.map((fila) => [fila.nombreEmpleado, fila.numero, fila.prestamos, fila.balance])).toEqual([
      ["ANA", "P0003", 2, 75.3],
      ["BETO", "P0001", 1, 100],
    ]);
  });

  it("cita cada FRX de Reports\\Nomina con datos en su impresión web", () => {
    expect(Object.keys(formatosFrxNomina)).toHaveLength(20);
    expect(formatosFrxNomina.nomrepnomina004).toContain("sobres");
    expect(formatosFrxNomina.nomrepprestamos003).toContain("resumido");
  });
});
