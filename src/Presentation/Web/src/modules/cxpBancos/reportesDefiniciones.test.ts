import { describe, expect, it } from "vitest";
import { reporteSchema } from "./cxpBancosApi";
import { reporteCsv, valorPie } from "./cxpBancosRules";
import { errorFiltroReporte, filtroParaEnviar, frxCubiertos, reportes } from "./reportesDefiniciones";

const definicion = (id: string) => {
  const encontrada = reportes.find((r) => r.id === id);
  if (!encontrada) throw new Error(`Sin definición ${id}`);
  return encontrada;
};

describe("reportes FRX de CxP, Bancos y Caja chica", () => {
  it("cubre los FRX implementados de las tres carpetas (los NO APLICA quedan fuera)", () => {
    const cubiertos = frxCubiertos();
    for (const frx of [
      "cxprepsuplidores003", "cxprepantigueda001", "cxprepantigueda002", "cxprephistorialsuplidor004", "cxprepmovimientos_suplidor001",
      "cxprepmovimientos001", "cxpreppagoadelantado001", "cxprepmenores01", "banrepregistros004", "banrepsolicitud002", "banrepcheques003",
      "cajrepgastos002", "cajrepregistros004", "cajreprEPOSICION002", "cajrepdebcre01",
    ]) {
      expect(cubiertos).toContain(frx);
    }
    expect(cubiertos).not.toContain("cxprepregistros002");
    expect(cubiertos.filter((f) => f.startsWith("caj"))).toHaveLength(9);
    expect(cubiertos.filter((f) => f.startsWith("ban"))).toHaveLength(10);
  });

  it("exige suplidor, número o rango según el formato", () => {
    expect(errorFiltroReporte(definicion("historial"), { desde: "2026-01-01", hasta: "2026-01-31" })).toContain("suplidor");
    expect(errorFiltroReporte(definicion("movimientosFactura"), {})).toContain("factura");
    expect(errorFiltroReporte(definicion("movimientosFactura"), { numero: "G000010545" })).toBeNull();
    expect(errorFiltroReporte(definicion("gastosMenores"), { modo: "comprobante" })).toContain("número");
    expect(errorFiltroReporte(definicion("gastosMenores"), { modo: "listado" })).toContain("fecha");
    expect(errorFiltroReporte(definicion("pagos"), { desde: "2026-02-01", hasta: "2026-01-01" })).toContain("posterior");
  });

  it("envía solo los filtros que usa cada reporte", () => {
    const filtro = { desde: "2026-01-01", hasta: "2026-01-31", suplidor: 8, cuenta: 1, tipo: 1, orden: "nombre", numero: " g000010545 " };
    expect(filtroParaEnviar(definicion("movimientosFactura"), filtro, "")).toMatchObject({
      modo: "movimientos", desde: undefined, hasta: undefined, suplidor: undefined, numero: "G000010545",
    });
    expect(filtroParaEnviar(definicion("pendientes"), filtro, "")).toMatchObject({ modo: "detalle", desde: undefined, hasta: "2026-01-31", suplidor: 8 });
    expect(filtroParaEnviar(definicion("pendientes"), { ...filtro, modo: "antiguedad" }, "2025-01-01")).toMatchObject({ modo: "antiguedad", desde: "2025-01-01" });
    expect(filtroParaEnviar(definicion("suplidores"), filtro, "")).toMatchObject({ modo: "listado", hasta: undefined, orden: "nombre", cuenta: undefined });
  });

  it("acepta pies de grupo y de reporte y los exporta al CSV", () => {
    const reporte = reporteSchema.parse({
      codigo: "74", titulo: "Antigüedad", subtitulo: "", formato: "cxprepcxp002", conteo: 1, resumen: [], totales: { balance: 10 },
      columnas: [{ clave: "suplidor", titulo: "Suplidor", tipo: "texto", total: false }, { clave: "balance", titulo: "Balance", tipo: "moneda", total: true }],
      grupos: [{ titulo: "", subtitulo: "", conteo: 1, totales: { balance: 10 }, filas: [{ suplidor: "A", balance: 10 }], pie: [{ etiqueta: "Bal. anterior", valor: 5 }] }],
      pie: [{ etiqueta: "% 1 a 15", valor: 100, tipo: "porcentaje" }],
    });
    expect(reporte.grupos[0].pie[0].tipo).toBe("moneda");
    expect(valorPie(reporte.pie[0])).toContain("%");
    expect(reporteCsv(reporte).split("\n")).toEqual(["Grupo,Suplidor,Balance,Estado", ",A,10,", ",Bal. anterior,5", "Total,% 1 a 15,100"]);
    // Contrato anterior (sin formato ni pie) sigue siendo válido.
    const anterior = reporteSchema.parse({ codigo: "75", titulo: "Pagos", subtitulo: "", conteo: 0, resumen: [], totales: {}, columnas: [], grupos: [] });
    expect(anterior.pie).toEqual([]);
    expect(anterior.formato).toBe("");
  });
});
