import { describe, expect, it } from "vitest";
import { contextoSchema, limpiarFiltro, reporteSchema } from "./cxpBancosApi";
import {
  balanceConciliado,
  conceptoPago,
  errorAsiento,
  erroresPago,
  ncfValido,
  netoPago,
  reporteCsv,
  sugerirAsientoRegistro,
  totalesRegistro,
} from "./cxpBancosRules";

describe("reglas de cuentas por pagar y bancos", () => {
  it("calcula el total del registro como la suma de los importes 606", () => {
    const totales = totalesRegistro(
      { gravado: 0, exento: 0, isc: 0, otros: 0, propina: 0, itbis: 0 },
      { gravado: 29788.23, exento: 500, isc: 0, otros: 0, propina: 0, itbis: 5361.87 },
    );
    expect(totales).toEqual({ total: 35650.1, itbis: 5361.87, exento: 500 });
  });

  it("valida el formato del NCF", () => {
    expect(ncfValido("B0100002816")).toBe(true);
    expect(ncfValido("e310000032867")).toBe(true);
    expect(ncfValido("B01")).toBe(false);
  });

  it("usa el neto del pago y exige que el desglose cuadre", () => {
    const lineas = [{ registro: "G1", referencia: "83850", balance: 3880.39, monto: 3880.39, descuento: 591.92, retencionIsr: 0, retencionItbis: 0 }];
    expect(netoPago(lineas)).toBe(3288.47);
    expect(erroresPago(lineas, { efectivo: 0, cheque: 3288.47, tarjeta: 0, transferencia: 0 })).toEqual([]);
    expect(erroresPago(lineas, { efectivo: 0, cheque: 100, tarjeta: 0, transferencia: 0 })[0]).toContain("desglose");
    expect(erroresPago([{ ...lineas[0], monto: 5000 }], { efectivo: 0, cheque: 4408.08, tarjeta: 0, transferencia: 0 })[0]).toContain("supera");
  });

  it("arma el concepto bancario con saldo o abono", () => {
    expect(conceptoPago([
      { registro: "G1", referencia: "43185", monto: 10, balance: 10 },
      { registro: "G2", referencia: "", monto: 5, balance: 9 },
    ])).toBe("Saldo Fac. 43185, Abono Fac. G2 Por 5.00");
  });

  it("sugiere y valida la codificación contable del registro", () => {
    const asiento = sugerirAsientoRegistro(35650.1, 5361.87, "511.01", "211.01");
    expect(asiento.lineas.map((l) => l.cuenta)).toEqual(["213.01.01", "511.01", "211.01"]);
    expect(errorAsiento(asiento, 35650.1)).toBeNull();
    expect(errorAsiento(asiento, 100)).toContain("importe");
    expect(errorAsiento({ tipoEntrada: "", lineas: asiento.lineas }, 0)).toContain("tipo de entrada");
  });

  it("reproduce el balance conciliado histórico", () => {
    expect(balanceConciliado(2327306.41, [{ debito: 5439588.89, credito: 0 }, { debito: 0, credito: 4865744.36 }])).toBe(2901150.94);
  });

  it("acepta el contrato de contexto y de reportes y exporta CSV sin sumar nulos", () => {
    const contexto = contextoSchema.parse({
      sucursales: [{ codigo: "1", descripcion: "PRINCIPAL" }], monedas: [{ codigo: 1, descripcion: "PESOS", abreviatura: "RD$", tasa: 1 }],
      gastos: [], conceptos: [], tiposRetencion: [], tiposEntrada: [{ codigo: "FT", descripcion: null }],
      cuentasBanco: [{ codigo: 1, numero: "733", banco: "BP", descripcion: "", cuentaContable: "111.02.01", ultimoCheque: 1001504 }],
      tiposMovimiento: [{ codigo: 1, descripcion: "CHEQUES", funcion: 2, abreviatura: "CK", tipoEntrada: "CK", cuentaContable: "" }],
    });
    expect(contexto.tiposEntrada[0].descripcion).toBe("");
    const reporte = reporteSchema.parse({
      codigo: "75", titulo: "Pagos", subtitulo: "", conteo: 1, resumen: [], totales: { neto: 10 },
      columnas: [{ clave: "documento", titulo: "Documento", tipo: "texto", total: false }, { clave: "neto", titulo: "Neto", tipo: "moneda", total: true }],
      grupos: [{ titulo: "", subtitulo: "", conteo: 1, totales: { neto: 10 }, filas: [{ documento: "I1", neto: 10 }, { documento: "I2", neto: 5, _nulo: true }] }],
    });
    expect(reporteCsv(reporte).split("\n")).toEqual(["Grupo,Documento,Neto,Estado", ",I1,10,", ",I2,5,NULO"]);
    expect(limpiarFiltro({ desde: "2026-01-01", suplidor: undefined, cuenta: Number.NaN, search: "" })).toEqual({ desde: "2026-01-01" });
  });
});
