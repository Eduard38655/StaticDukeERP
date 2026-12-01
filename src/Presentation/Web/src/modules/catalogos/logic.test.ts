import { describe, expect, it } from "vitest";
import { routeAccess } from "@/modules/security/access";
import type { ConfiguracionItem, PermisoPrograma } from "./contracts";
import { buscarCatalogo, catalogos } from "./definiciones";
import { catalogosMenuItems } from "./menu";
import {
  aplicarBandera,
  calcularPrecio,
  cambioConfiguracion,
  cambiosOtros,
  cambiosPermisos,
  construirSolicitud,
  etiquetaConfiguracion,
  formularioDesdeItem,
  formularioVacio,
  marcarGrupo,
  periodoSolapado,
  textoCampo,
  validarFormulario,
} from "./logic";

const rutas = buscarCatalogo("rutas")!;

describe("catálogos simples", () => {
  it("cada catálogo y cada entrada del menú tiene un código legacy real", () => {
    for (const catalogo of catalogos) expect(routeAccess(catalogo.ruta).codes).toContain(catalogo.codigo);
    for (const item of catalogosMenuItems) expect(routeAccess(item.route).codes.every((code) => code > 0)).toBe(true);
    expect(routeAccess("/vehiculos").codes).toEqual([120, 121, 122, 123, 125]);
  });

  it("valida descripción, requeridos y rangos como el API", () => {
    const vacio = formularioVacio(rutas);
    expect(validarFormulario(rutas, vacio)).toBe("La descripción es obligatoria.");
    expect(validarFormulario(rutas, { ...vacio, descripcion: "RUTA NORTE" })).toBe("Vendedor es obligatorio.");
    expect(validarFormulario(rutas, { ...vacio, descripcion: "RUTA NORTE", campos: { vendedor: "5", dia: "9" } })).toBe(
      "Día de visita debe ser menor o igual a 7.",
    );
    expect(validarFormulario(rutas, { ...vacio, descripcion: "X".repeat(51), campos: { vendedor: "5", dia: "" } })).toBe(
      "La descripción admite hasta 50 caracteres.",
    );
    expect(validarFormulario(rutas, { ...vacio, descripcion: "RUTA NORTE", campos: { vendedor: "5", dia: "" } })).toBeNull();
  });

  it("construye la solicitud con números, texto recortado y vacíos como null", () => {
    const cuentas = buscarCatalogo("cuentas-inventario")!;
    expect(construirSolicitud(cuentas, { descripcion: " REPUESTOS ", nulo: 0, campos: { cuentaInventario: " 1-1-03 ", cuentaCosto: "" } })).toEqual({
      descripcion: "REPUESTOS",
      nulo: 0,
      campos: { cuentaInventario: "1-1-03", cuentaCosto: null },
    });
    expect(construirSolicitud(rutas, { descripcion: "R", nulo: 1, campos: { vendedor: "5", dia: "0" } }).campos).toEqual({ vendedor: 5, dia: 0 });
  });

  it("toma valores del registro y muestra opciones fijas o etiquetas de referencia", () => {
    const tipos = buscarCatalogo("tipos-ajuste")!;
    expect(formularioVacio(tipos).campos.funcion).toBe("1");
    expect(formularioDesdeItem(rutas, { codigo: 1, descripcion: "RUTA 01", nulo: 0, campos: { vendedor: 5, dia: null } })).toEqual({
      descripcion: "RUTA 01",
      nulo: 0,
      campos: { vendedor: "5", dia: "" },
    });
    expect(textoCampo(tipos.campos[0], 2)).toBe("Salida");
    expect(textoCampo(rutas.campos[0], 5, new Map([["5", "JUAN PÉREZ"]]))).toBe("JUAN PÉREZ");
    expect(textoCampo(rutas.campos[1], null)).toBe("—");
  });
});

const programa = (codigo: number, modulo = 1): PermisoPrograma => ({
  codigo, descripcion: `PROGRAMA ${codigo}`, menu: "invarc", tipo: 1, modulo, orden: codigo,
  consultar: false, crear: false, modificar: false, cancelar: false, imprimir: false, asignado: false,
});

describe("permisos", () => {
  it("activar una capacidad concede consultar y quitar consultar quita todo", () => {
    const conCrear = aplicarBandera(programa(1), "crear", true);
    expect(conCrear).toMatchObject({ consultar: true, crear: true });
    expect(aplicarBandera({ ...conCrear, imprimir: true }, "consultar", false)).toMatchObject({
      consultar: false, crear: false, modificar: false, cancelar: false, imprimir: false,
    });
  });

  it("envía solo los programas y permisos adicionales que cambiaron", () => {
    const original = [programa(1), programa(2)];
    const actual = marcarGrupo(original, new Set([2]), true);
    expect(cambiosPermisos(original, actual)).toEqual([{ codigo: 2, consultar: true, crear: true, modificar: true, cancelar: true, imprimir: true }]);
    expect(cambiosOtros([{ numero: 1, descripcion: "A", valor: 0 }, { numero: 2, descripcion: "B", valor: 1 }],
      [{ numero: 1, descripcion: "A", valor: 1 }, { numero: 2, descripcion: "B", valor: 1 }])).toEqual([{ numero: 1, valor: true }]);
  });
});

const config = (parcial: Partial<ConfiguracionItem>): ConfiguracionItem => ({
  numero: 1, descripcion: "OPCIÓN", tipo: "BOLEAN", modulo: 1, valor1: 0, valor2: "", valor3: null,
  opciones: [], secreto: false, editable: true, ...parcial,
});

describe("configuración general", () => {
  it("muestra el valor según el tipo legacy y oculta secretos", () => {
    expect(etiquetaConfiguracion(config({ valor1: 1 }))).toBe("Sí");
    expect(etiquetaConfiguracion(config({ tipo: "INTEGER", valor1: 2, opciones: ["CRÉDITO FISCAL", "CONSUMIDOR FINAL"] }))).toBe("CONSUMIDOR FINAL");
    expect(etiquetaConfiguracion(config({ tipo: "INTEGER", valor1: 0, opciones: ["A"] }))).toBe("Sin selección");
    expect(etiquetaConfiguracion(config({ tipo: "DATE", valor3: "2010-02-17T00:00:00" }))).toBe("2010-02-17");
    expect(etiquetaConfiguracion(config({ tipo: "CHARACTER", secreto: true, valor2: null }))).toBe("•••••• (oculto)");
  });

  it("convierte la edición en el cambio que espera el API", () => {
    expect(cambioConfiguracion(config({}), "1")).toEqual({ numero: 1, valor1: 1 });
    expect(cambioConfiguracion(config({ tipo: "INTEGER", opciones: ["A", "B"] }), "3")).toBe("Elige una opción válida.");
    expect(cambioConfiguracion(config({ tipo: "NUMERIC" }), "60.42")).toEqual({ numero: 1, valor1: 60.42 });
    expect(cambioConfiguracion(config({ tipo: "DATE" }), "2026-11-05")).toEqual({ numero: 1, valor3: "2026-11-05" });
    expect(cambioConfiguracion(config({ tipo: "CHARACTER", secreto: true }), "")).toEqual({ numero: 1, valor2: null });
    expect(cambioConfiguracion(config({ tipo: "TEXTO" }), "  ruta  ")).toEqual({ numero: 1, valor2: "ruta" });
  });
});

describe("precios y tasas", () => {
  it("redondea el precio a dos decimales como el API", () => {
    expect(calcularPrecio(99.99, "porcentaje", 7.5)).toBe(107.49);
    expect(calcularPrecio(100, "monto", -25.5)).toBe(74.5);
  });

  it("detecta solapes de períodos de ITBIS", () => {
    const periodos = [
      { numero: 1, desde: "1950-01-01T00:00:00", hasta: "2012-12-31T00:00:00", tasa1: 16, tasa2: 0 },
      { numero: 2, desde: "2013-01-01T00:00:00", hasta: "9999-12-31T00:00:00", tasa1: 18, tasa2: 8 },
    ];
    expect(periodoSolapado(periodos, null, "2026-01-01", "2026-12-31")?.numero).toBe(2);
    expect(periodoSolapado(periodos, 2, "2013-01-01", "2026-12-31")).toBeNull();
  });
});
