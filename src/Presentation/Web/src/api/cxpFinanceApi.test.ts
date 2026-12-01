import { api } from "@/lib/http";
import MockAdapter from "axios-mock-adapter";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import {
    getCxpNotaDetalles,
    getCxpNotas,
    getCxpPagoAdelantadoDetalles,
    getCxpPagosAdelantados,
} from "./cxpFinanceApi";

describe("API de consulta financiera CxP", () => {
  let mock: MockAdapter;

  beforeEach(() => {
    mock = new MockAdapter(api);
    mock.onGet("/api/users/csrf").reply(200, { token: "test-csrf" });
  });

  afterEach(() => mock.restore());

  it("consulta notas paginadas con proveedor y datos contables", async () => {
    mock.onGet("/api/cxp/notas-debito-credito").reply(200, {
      items: [{
        numreg: "ND00000001",
        fecreg: "2026-10-10T00:00:00",
        codsup: 31,
        nomsup: "Suplidor de prueba",
        totreg: 118,
        ncf: "B0100000001",
        tipreg: 1,
        refreg: "REF-1",
        totitb: 18,
        nulo: 0,
        conreg: "Ajuste",
        debcom: 1,
        totimp: 100,
      }],
      page: 1,
      pageSize: 10,
      totalItems: 1,
      totalPages: 1,
    });

    await expect(getCxpNotas("REF", 1, 10)).resolves.toMatchObject({
      items: [{ numreg: "ND00000001", nomsup: "Suplidor de prueba", totreg: 118 }],
      totalItems: 1,
    });
  });

  it("consulta líneas de detalle asociadas a una nota", async () => {
    mock.onGet("/api/cxp/notas-debito-credito/ND00000001/detalles").reply(200, [
      { numreg: "ND00000001", numfac: "F000000001", monreg: 100, monitb: 18, monimp: 118, monbalreg: 0 },
    ]);

    await expect(getCxpNotaDetalles("ND00000001")).resolves.toMatchObject([
      { numfac: "F000000001", monreg: 100, monbalreg: 0 },
    ]);
  });

  it("consulta pagos adelantados mostrando original, aplicación y saldo registrado", async () => {
    mock.onGet("/api/cxp/pagos-adelantados").reply(200, {
      items: [{
        numpag: "PA00000001",
        fecpag: "2026-10-10T00:00:00",
        refpag: "REF-PA",
        codsup: 31,
        nomsuplidor: "Suplidor de prueba",
        moneda: 1,
        totpag: 500,
        totdep: 300,
        balsup: 1200,
        nulo: 0,
        totalAplicado: 200,
        cantidadDocs: 1,
      }],
      page: 1,
      pageSize: 10,
      totalItems: 1,
      totalPages: 1,
    });

    await expect(getCxpPagosAdelantados("REF", 1, 10)).resolves.toMatchObject({
      items: [{ numpag: "PA00000001", totpag: 500, totalAplicado: 200, totdep: 300 }],
    });
  });

  it("consulta aplicaciones existentes de un pago adelantado", async () => {
    mock.onGet("/api/cxp/pagos-adelantados/PA00000001/detalles").reply(200, [
      {
        numpag: "PA00000001",
        numreg: "F000000001",
        numpagade: "AD00000001",
        monpag: 200,
        mondes: 0,
        moncar: 0,
        balreg: 300,
        monretitb: 0,
        monretisr: 0,
      },
    ]);

    await expect(getCxpPagoAdelantadoDetalles("PA00000001")).resolves.toMatchObject([
      { numpag: "PA00000001", numreg: "F000000001", monpag: 200 },
    ]);
  });
});
