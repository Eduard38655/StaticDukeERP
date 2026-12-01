import { describe, expect, it } from "vitest";
import type { Sesion } from "@/Views/usuarios/tipos";
import { canVisit, routeAccess } from "@/modules/security/access";
import { empleadoInicial, errorEmpleado } from "./empleadoFormLogic";
import { nominaCalculadaSchema, nominaDetalleSchema } from "./nominaApi";
import {
  aplicarAjuste,
  columnasNomina,
  diaCumpleanos,
  distribucionMonedas,
  errorRegistro,
  estadoConAcumulado,
  etiquetaEstadoNomina,
  formatoFecha,
  quincena,
  sumarColumnas,
  totalRegistro,
} from "./nominaLogic";

const desglose = [
  { codigoTipo: 1, descripcion: "SUELDO", funcion: 1, valor: 19775 },
  { codigoTipo: 7, descripcion: "HORAS EXTRAS", funcion: 1, valor: 250 },
  { codigoTipo: 3, descripcion: "AFP", funcion: 2, valor: 567.54 },
  { codigoTipo: 4, descripcion: "SFS", funcion: 2, valor: 601.16 },
];

describe("columnas de los reportes de nómina", () => {
  it("separa sueldo, extras, AFP, SFS, ISR, préstamos y otros como nomrepnomina001/007", () => {
    const columnas = columnasNomina([...desglose, { codigoTipo: 5, descripcion: "ISR", funcion: 2, valor: 100 }, { codigoTipo: 2, descripcion: "PRESTAMOS", funcion: 2, valor: 500 }, { codigoTipo: 8, descripcion: "DIA NO LABORADO", funcion: 2, valor: 50 }]);
    expect(columnas).toMatchObject({ sueldo: 19775, extras: 250, afp: 567.54, sfs: 601.16, isr: 100, prestamos: 500, otros: 50 });
    expect(columnas.neto).toBe(18206.3);
    expect(columnasNomina(desglose).neto).toBe(18856.3);
    expect(sumarColumnas([columnasNomina(desglose), columnasNomina(desglose)]).neto).toBe(37712.6);
  });

  it("calcula la distribución de billetes y monedas por empleado", () => {
    const distribucion = distribucionMonedas([18856.3, 7056.75, 0]);
    expect(distribucion.billetes[2000]).toBe(12);
    expect(distribucion.billetes[1000]).toBe(1);
    expect(distribucion.monedas[0.5]).toBe(1);
    expect(distribucion.monedas[0.25]).toBe(2);
    expect(distribucion.enteros + distribucion.centavos).toBeCloseTo(25913.05, 2);
  });

  it("acumula el estado de préstamos como nomrepestado001", () => {
    const estado = estadoConAcumulado(1000, [
      { fecha: "2025-01-01", documento: "M1", nomina: "", tipo: "PRESTAMO", debito: 500, credito: 0 },
      { fecha: "2025-01-15", documento: "1", nomina: "1", tipo: "COBRO", debito: 0, credito: 300 },
    ]);
    expect(estado.filas.map((fila) => fila.balance)).toEqual([1500, 1200]);
    expect(estado).toMatchObject({ debitos: 500, creditos: 300, balance: 1200 });
  });
});

describe("utilidades de pantalla", () => {
  it("reemplaza o elimina ajustes manuales", () => {
    const ajustes = aplicarAjuste([], 1, 5, 100.555);
    expect(ajustes).toEqual([{ codigoEmpleado: 1, codigoTipo: 5, valor: 100.56 }]);
    expect(aplicarAjuste(ajustes, 1, 5, 20)).toEqual([{ codigoEmpleado: 1, codigoTipo: 5, valor: 20 }]);
    expect(aplicarAjuste(ajustes, 1, 5, null)).toEqual([]);
  });

  it("calcula quincenas, fechas y estados", () => {
    expect(quincena(new Date(2025, 0, 9))).toEqual({ desde: "2025-01-01", hasta: "2025-01-15" });
    expect(quincena(new Date(2024, 1, 20))).toEqual({ desde: "2024-02-16", hasta: "2024-02-29" });
    expect(formatoFecha("2025-01-15T00:00:00")).toBe("15/01/2025");
    expect(etiquetaEstadoNomina(0, 0)).toBe("Abierta");
    expect(etiquetaEstadoNomina(2, 0)).toBe("Cerrada · Cheque");
    expect(etiquetaEstadoNomina(0, 1)).toBe("Anulada");
    expect(diaCumpleanos("1990-11-05T00:00:00", 2026)).toBe("Jueves");
  });

  it("valida registros de ingresos/deducciones", () => {
    const lineas = [{ codigoEmpleado: 1, nombre: "A", cantidad: 2, monto: 125 }, { codigoEmpleado: 2, nombre: "B", cantidad: 1, monto: 10 }];
    expect(totalRegistro(lineas)).toBe(260);
    expect(errorRegistro(7, "2025-01-09", lineas)).toBeNull();
    expect(errorRegistro(0, "2025-01-09", lineas)).not.toBeNull();
    expect(errorRegistro(7, "2025-01-09", [...lineas, lineas[0]])).not.toBeNull();
    expect(errorRegistro(7, "2025-01-09", [{ ...lineas[0], monto: 0 }])).not.toBeNull();
  });

  it("prepara y valida el formulario de empleado", () => {
    const nuevo = empleadoInicial(null);
    expect(nuevo.tipoPago).toBe(2);
    expect(errorEmpleado(nuevo)).toBe("Escriba el nombre del empleado.");
    expect(errorEmpleado({ ...nuevo, nombre: "X", codigoDepartamento: 1, codigoHorario: 1, tipoNomina: 1 })).toBeNull();
  });
});

describe("contratos de la API de nómina", () => {
  it("acepta la respuesta de cálculo y de detalle", () => {
    const empleado = { codigoEmpleado: 1, nombre: "E", cedula: "", cargo: "", departamento: "", cuentaBanco: "", ingresos: 20025, deducciones: 1168.7, neto: 18856.3, desglose };
    expect(nominaCalculadaSchema.parse({ fechaInicial: "2025-01-01T00:00:00", fechaFinal: "2025-01-15T00:00:00", tipoPago: 2, tipoNomina: 0, total: 18856.3, totalIngresos: 20025, totalDeducciones: 1168.7, empleados: [empleado], advertencias: [] }).empleados).toHaveLength(1);
    expect(() => nominaDetalleSchema.parse({ encabezado: { numero: 1 }, empleados: [] })).toThrow();
  });
});

describe("permisos de rutas de nómina", () => {
  const sesion = (code: number, permisos: Partial<Record<"consult" | "create" | "modify" | "cancel" | "print", boolean>>): Sesion => ({
    employeeCode: 5, username: "u", displayName: "U", mustChangePassword: false, expiresAt: "2099-01-01T00:00:00Z",
    permissions: [{ code, description: "x", consult: true, create: false, modify: false, cancel: false, print: false, ...permisos }],
  });

  it("protege el área, los reportes impresos y el alta de empleados", () => {
    expect(canVisit(sesion(526, {}), "/nomina")).toBe(true);
    expect(canVisit(sesion(526, {}), "/nomina/prestamos")).toBe(true);
    expect(canVisit(sesion(1, {}), "/nomina")).toBe(false);
    expect(routeAccess("/nomina/imprimir/empleados-listado")).toEqual({ codes: [550], capability: "print" });
    expect(routeAccess("/nomina/imprimir/nomina")).toEqual({ codes: [551], capability: "print" });
    expect(canVisit(sesion(551, { print: true }), "/nomina/imprimir/nomina")).toBe(true);
    expect(canVisit(sesion(551, {}), "/nomina/imprimir/nomina")).toBe(false);
    expect(canVisit(sesion(500, {}), "/empleados/nuevo")).toBe(false);
    expect(canVisit(sesion(500, { create: true }), "/empleados/nuevo")).toBe(true);
    expect(canVisit(sesion(500, {}), "/empleados/12")).toBe(true);
  });
});
