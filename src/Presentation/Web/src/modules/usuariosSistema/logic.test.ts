import { describe, expect, it } from "vitest";
import { routeAccess } from "@/modules/security/access";
import { usuarioSistemaSchema, type UsuarioSistema } from "./contracts";
import {
  accionesDisponibles,
  estadoCuenta,
  etiquetaEvento,
  formatearFecha,
  generarClaveTemporal,
  normalizarUsuario,
  rangoUtc,
  rangoValido,
  validarClaveTemporal,
} from "./logic";

const usuario = (cambios: Partial<UsuarioSistema> = {}): UsuarioSistema => ({
  codigo: 7,
  nombre: "Cajero",
  usuarioLegacy: null,
  empleadoActivo: true,
  tieneCuenta: true,
  usuario: "CW7",
  bloqueado: false,
  debeCambiarClave: false,
  intentosFallidos: 0,
  claveCambiadaUtc: null,
  bloqueadoUtc: null,
  actualizadoUtc: null,
  actualizadoPor: null,
  ultimoAccesoUtc: null,
  esAdministrador: false,
  ...cambios,
});

describe("usuarios del sistema", () => {
  it("valida el contrato y rechaza campos de credenciales ausentes del esquema", () => {
    const valor = usuarioSistemaSchema.parse({ ...usuario(), passwordHash: "x" });
    expect("passwordHash" in valor).toBe(false);
    expect(() => usuarioSistemaSchema.parse({ ...usuario(), bloqueado: null })).toThrow();
  });

  it("prioriza inactivo, sin cuenta, bloqueado y cambio pendiente", () => {
    expect(estadoCuenta(usuario({ empleadoActivo: false, bloqueado: true })).texto).toBe("Empleado inactivo");
    expect(estadoCuenta(usuario({ tieneCuenta: false })).texto).toBe("Sin usuario");
    expect(estadoCuenta(usuario({ bloqueado: true, debeCambiarClave: true })).tono).toBe("danger");
    expect(estadoCuenta(usuario({ debeCambiarClave: true })).tono).toBe("warning");
    expect(estadoCuenta(usuario()).texto).toBe("Activo");
  });

  it("no ofrece bloquear ni restablecer la propia cuenta", () => {
    expect(accionesDisponibles(usuario(), true)).toEqual({ crear: false, restablecer: false, bloquear: false, desbloquear: false, revocar: true });
    expect(accionesDisponibles(usuario({ bloqueado: true }), false)).toMatchObject({ bloquear: false, desbloquear: true, restablecer: true });
    expect(accionesDisponibles(usuario({ tieneCuenta: false }), false).crear).toBe(true);
    expect(accionesDisponibles(usuario({ tieneCuenta: false, empleadoActivo: false }), false).crear).toBe(false);
  });

  it("normaliza el usuario igual que la API", () => {
    expect(normalizarUsuario(9, "", null)).toEqual({ usuario: "CW9" });
    expect(normalizarUsuario(9, " ana.p ", null)).toEqual({ usuario: "ANA.P" });
    expect(normalizarUsuario(9, "", "jperez")).toEqual({ usuario: "JPEREZ" });
    expect(normalizarUsuario(9, "otro", "jperez").error).toContain("JPEREZ");
    expect(normalizarUsuario(9, "con espacio", null).error).toBeDefined();
    expect(normalizarUsuario(9, "ABCDEFGHIJKLMNOP", null).error).toBeDefined();
  });

  it("aplica la política de clave temporal", () => {
    expect(validarClaveTemporal("abcd", "abcd")).toBeNull();
    expect(validarClaveTemporal("abc", "abc")).toContain("4 y 128");
    expect(validarClaveTemporal("    ", "    ")).toContain("4 y 128");
    expect(validarClaveTemporal("abcd", "abce")).toContain("confirmación");
  });

  it("genera claves temporales sin caracteres ambiguos", () => {
    const clave = generarClaveTemporal(12, (cantidad) => Uint32Array.from({ length: cantidad }, (_, indice) => indice * 7));
    expect(clave).toHaveLength(12);
    expect(clave).not.toMatch(/[01OIl]/);
    expect(generarClaveTemporal()).toHaveLength(10);
  });

  it("convierte días locales en un rango UTC semiabierto", () => {
    const rango = rangoUtc("2026-11-01", "2026-11-05");
    expect(new Date(rango.desde!).getTime()).toBe(new Date(2026, 10, 1).getTime());
    expect(new Date(rango.hasta!).getTime()).toBe(new Date(2026, 10, 6).getTime());
    expect(rangoUtc("", "")).toEqual({ desde: undefined, hasta: undefined });
    expect(rangoValido("2026-11-05", "2026-11-01")).toBe(false);
    expect(rangoValido("", "2026-11-01")).toBe(true);
  });

  it("traduce eventos conocidos y conserva los desconocidos", () => {
    expect(etiquetaEvento("AccountLockedByAdmin")).toBe("Cuenta bloqueada");
    expect(etiquetaEvento("LOGIN_FAILED")).toContain("histórico");
    expect(etiquetaEvento("OtroEvento")).toBe("OtroEvento");
  });

  it("interpreta fechas sin zona como UTC", () => {
    expect(formatearFecha(null)).toBe("—");
    expect(formatearFecha("2026-11-05T12:00:00")).toBe(formatearFecha("2026-11-05T12:00:00Z"));
  });

  it("protege la pantalla con el programa 16 y desbloquea monedas con 705", () => {
    expect(routeAccess("/sistema/usuarios")).toEqual({ codes: [16], capability: "consult" });
    expect(routeAccess("/bancos/monedas").codes).toEqual([705]);
  });
});
