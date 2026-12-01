import { describe, expect, it } from "vitest";
import { routeAccess } from "@/modules/security/access";
import { disponibilidadSchema, novedadSchema, reciboRegaliaSchema, regaliaSchema, salidaSchema, solicitudSchema } from "./rrhhApi";
import {
  diasCalendario,
  diasLaborables,
  diasVacaciones,
  disponible,
  errorCobro,
  errorNovedad,
  errorSolicitud,
  fechaVacia,
  regalia,
  servicio,
  sueldoDiario,
  textoDescargo,
  totalCobro,
} from "./rrhhLogic";

describe("vacaciones (Código de Trabajo, mismo criterio que la API)", () => {
  it.each([
    ["2025-01-10", "2025-06-09", 0, 4, 0],
    ["2025-01-10", "2025-06-10", 0, 5, 6],
    ["2025-01-10", "2025-12-10", 0, 11, 12],
    ["2025-01-10", "2026-01-10", 1, 12, 14],
    ["2020-03-01", "2025-02-28", 4, 59, 14],
    ["2020-03-01", "2025-03-01", 5, 60, 18],
    ["2025-01-31", "2025-06-30", 0, 5, 6],
  ])("ingreso %s, corte %s", (ingreso, corte, anios, meses, dias) => {
    const resultado = servicio(ingreso, corte);
    expect(resultado).toEqual({ anios, meses });
    expect(diasVacaciones(resultado.anios, resultado.meses)).toBe(dias);
  });

  it("calcula sueldo diario, días laborables y calendario", () => {
    expect(sueldoDiario(25000)).toBe(1049.1);
    expect(diasLaborables("2026-11-02", "2026-11-08")).toBe(5);
    expect(diasCalendario("2026-11-02", "2026-11-08")).toBe(7);
    expect(diasLaborables("", "2026-11-08")).toBe(0);
  });

  it("valida la solicitud como el procedimiento", () => {
    const base = { fechaSolicitud: "2026-11-01", codigoEmpleado: 3, anoVacaciones: 2026, fechaInicio: "2026-11-02", fechaFinal: "2026-11-06", diasSolicitados: 5, trabajaVacaciones: "", observaciones: "" };
    expect(errorSolicitud(base)).toBeNull();
    expect(errorSolicitud({ ...base, diasSolicitados: 6 })).toMatch(/entre 1 y 5/);
    expect(errorSolicitud({ ...base, codigoEmpleado: 0 })).toMatch(/empleado/);
    expect(errorSolicitud({ ...base, fechaFinal: "2026-11-01" })).toMatch(/posterior/);
  });
});

describe("novedades, cobros y regalía", () => {
  const novedad = { codigoEmpleado: 3, descripcion: "LICENCIA", fechaInicio: "2026-01-01", fechaFinal: "2026-01-03", dias: 3, horas: 0, centroEstudios: "", idTipo: 1, fechaAusencia: null, medioDia: 0, notificadoPor: "", nota: "" };

  it("exige los campos que cada procedimiento rechaza", () => {
    expect(errorNovedad("licencias", novedad)).toBeNull();
    expect(errorNovedad("permisos", { ...novedad, dias: 0 })).toMatch(/días/);
    expect(errorNovedad("capacitaciones", novedad)).toMatch(/horas/);
    expect(errorNovedad("capacitaciones", { ...novedad, horas: 8 })).toMatch(/centro/);
    expect(errorNovedad("ausencias", { ...novedad, descripcion: "" })).toMatch(/día completo/);
    expect(errorNovedad("ausencias", { ...novedad, descripcion: "", medioDia: 2 })).toBeNull();
  });

  it("valida el cobro contra el balance y las formas de pago", () => {
    const lineas = [{ numeroPrestamo: "M1", monto: 100 }, { numeroPrestamo: "M2", monto: 50.5 }];
    const cobro = { fecha: "2026-11-05", codigoEmpleado: 3, referencia: "", efectivo: 0, cheque: 0, tarjeta: 0, lineas };
    expect(totalCobro(lineas)).toBe(150.5);
    expect(errorCobro(cobro, { M1: 500, M2: 60 })).toBeNull();
    expect(errorCobro(cobro, { M1: 500, M2: 10 })).toMatch(/M2/);
    expect(errorCobro({ ...cobro, efectivo: 100 }, { M1: 500, M2: 60 })).toMatch(/igual al total/);
    expect(errorCobro({ ...cobro, efectivo: 100, cheque: 50.5 }, { M1: 500, M2: 60 })).toBeNull();
    expect(errorCobro({ ...cobro, lineas: [] }, {})).toMatch(/al menos/);
  });

  it("calcula la regalía y redacta el descargo con los datos del recibo", () => {
    expect(regalia(231500)).toBe(19291.67);
    expect(regalia(-1)).toBe(0);
    const recibo = reciboRegaliaSchema.parse({ numeroNomina: 9, fechaInicial: "2026-12-01T00:00:00", fechaFinal: "2026-12-15T00:00:00", nomreg: 1, codigoEmpleado: 3, nombreEmpleado: "EMPLEADO 3", cedula: "000", cargo: "CARGO", departamento: "DEP", fechaIngreso: "2020-01-01T00:00:00", sueldo: 24000, monto: 24000 });
    expect(textoDescargo(recibo, 2026)).toContain("salario de Navidad correspondiente al año 2026");
    expect(fechaVacia("1900-01-01T00:00:00")).toBe(true);
    expect(fechaVacia("2026-01-01")).toBe(false);
  });
});

describe("contratos y permisos de RR. HH.", () => {
  it("acepta las respuestas de la API", () => {
    expect(disponibilidadSchema.parse({ proceso: "Ponches", procedimiento: "", tabla: "", disponible: false }).disponible).toBe(false);
    expect(solicitudSchema.safeParse({ registro: 1, fechaSolicitud: "2026-11-01T00:00:00", codigoEmpleado: 3, nombreEmpleado: "X", anoVacaciones: 2026, fechaInicio: "2026-11-02T00:00:00", fechaFinal: "2026-11-06T00:00:00", diasSolicitados: 5, trabajaVacaciones: "", observaciones: "", aprobada: 0, autorizadoPor: 0, nulo: 0 }).success).toBe(true);
    expect(novedadSchema.safeParse({ registro: 1, tipo: 2, codigoEmpleado: 3, nombreEmpleado: "X", descripcion: "", fechaInicio: "2026-01-01T00:00:00", fechaFinal: "2026-01-01T00:00:00", dias: 1, horas: 0, centroEstudios: "", idTipo: 1, fechaAusencia: null, medioDia: 1, notificadoPor: "", nota: "", nulo: 0 }).success).toBe(true);
    expect(salidaSchema.safeParse({ codigoEmpleado: 3, nombreEmpleado: "X", cedula: "", cargo: "", departamento: "", telefono: "", fechaIngreso: "2020-01-01T00:00:00", fechaSalida: null, motivo: "", sueldo: 0, nulo: 0 }).success).toBe(true);
    expect(regaliaSchema.safeParse({ codigoEmpleado: 3, nombreEmpleado: "X", cedula: "", cargo: "", departamento: "", fechaIngreso: "2020-01-01T00:00:00", sueldoActual: 1, nominas: 1, devengado: 12, regalia: 1, nulo: 0 }).success).toBe(true);
    expect(disponible([{ proceso: "Licencias", procedimiento: "p", tabla: "t", disponible: true }], "Licencias")).toBe(true);
    expect(disponible([], "Licencias")).toBe(false);
    expect(disponible(null, "Licencias")).toBeNull();
  });

  it("imprime cartas y salidas con 550 y regalía con 551", () => {
    expect(routeAccess("/nomina/imprimir/rrhh-carta-renuncia")).toEqual({ codes: [550], capability: "print" });
    expect(routeAccess("/nomina/imprimir/rrhh-carta-despido")).toEqual({ codes: [550], capability: "print" });
    expect(routeAccess("/nomina/imprimir/rrhh-salidas")).toEqual({ codes: [550], capability: "print" });
    expect(routeAccess("/nomina/imprimir/rrhh-regalia")).toEqual({ codes: [551], capability: "print" });
    expect(routeAccess("/nomina/imprimir/rrhh-regalia-recibos")).toEqual({ codes: [551], capability: "print" });
    expect(routeAccess("/nomina/vacaciones")?.codes).toContain(500);
  });
});
