import { afterEach, beforeEach, describe, expect, it } from "vitest";
import MockAdapter from "axios-mock-adapter";
import { api } from "@/lib/http";
import { useCxpStore } from "@/store/useCxpStore";
import {
  getCxpBeneficiarios,
  getCxpCompra,
  getCxpCompraPorRegistro,
  getCxpDetalle,
  getCxpSolicitudes,
} from "./cxpApi";

describe("contrato del detalle de CxP", () => {
  let mock: MockAdapter;

  beforeEach(() => {
    mock = new MockAdapter(api);
    mock.onGet("/api/users/csrf").reply(200, { token: "test-csrf" });
  });

  afterEach(() => mock.restore());

  it("consulta la ruta correcta y valida suplidor y almacén", async () => {
    mock.onGet("/api/cxp/get-registros-by-id/F00001").reply(200, {
      registro: {
        numreg: "F00001",
        fecreg: "2026-10-12T00:00:00",
        refreg: "REF-1",
        codsup: 42,
        totreg: 100,
        balreg: 100,
        ncfreg: "B0100000001",
        codgas: 1,
        totitb: 18,
        codcon: 1,
        nulo: 0,
      },
      datos: {
        codcon: 1,
        descon: "Servicios",
        estadoConcepto: 0,
        codusu: 7,
        nomemp: "Usuario",
        coditb: 0,
        codtip: 0,
        destip: "",
        estadoRetenciones: 0,
        tasa1: "",
        tasa2: "",
        codgas: 1,
        desgas: "Gastos",
        desmon: "Peso dominicano",
        abrmon: "DOP",
        codalm: 3,
        nomsup: "Suplidor de prueba",
        dessuc: "",
        usucan: 0,
        usuarioCancelacionNombre: "",
      },
      calculo: {
        suplidoresSaldo: 100,
        vencer: 100,
        vencido: 0,
        totalPagar: 100,
      },
    });

    await expect(getCxpDetalle("F00001")).resolves.toMatchObject({
      registro: { codsup: 42 },
      datos: { codalm: 3, nomsup: "Suplidor de prueba" },
    });
  });

  it("consulta solicitudes paginadas con el contrato del backend", async () => {
    mock.onGet("/api/cxp/solicitudes").reply(200, {
      items: [
        {
          numsol: "SOL-100",
          fecsol: "2026-10-12T00:00:00",
          codsup: 42,
          horsol: null,
          totsol: 1250,
          codtra: null,
          codusu: 7,
          nulo: 0,
          codcue: 3,
          feccan: null,
          usucan: null,
          notcan: null,
          consol: "Servicios",
          nomben: "Beneficiario",
          numche: null,
          numreg: 91,
          totretisr: 0,
          totretitb: 0,
          tipsol: null,
          sucursal: null,
        },
      ],
      page: 1,
      pageSize: 10,
      totalItems: 1,
      totalPages: 1,
    });

    await expect(getCxpSolicitudes("", 1, 10)).resolves.toMatchObject({
      items: [{ numsol: "SOL-100", codsup: 42 }],
      totalItems: 1,
    });
  });

  it("consulta y valida los beneficiarios recibidos del backend", async () => {
    mock.onGet("/api/cxp/beneficiarios").reply(200, [
      { codben: 5, nomben: "Beneficiario real", nulo: 0 },
    ]);

    await expect(getCxpBeneficiarios()).resolves.toEqual([
      { codben: 5, nomben: "Beneficiario real", nulo: 0 },
    ]);
  });

  it("obtiene cabecera y todas las líneas de una compra por su número de factura", async () => {
    mock.onGet("/api/cxp/compras-by-ids/COMP-100").reply(200, {
      compra: {
        numfac: "COMP-100",
        fecfac: "2026-10-12T00:00:00",
        reffac: "REF-100",
        totfac: 118,
        totdes: 0,
        codsup: 42,
        totitb: 18,
        totfle: 0,
        ncffac: "B0100000001",
        subtot: 100,
        refreg: "REG-100",
      },
      detalles: [
        {
          numfac: "COMP-100",
          codpro: 7,
          cancom: 2,
          precom: 50,
          mondes: 0,
          coduni: 1,
          monitb: 18,
          moncos: 100,
          monimp: 118,
          numord: 1,
          pordes: 0,
          despro: "Artículo real",
          desuni: "Unidad",
        },
        {
          numfac: "COMP-100",
          codpro: 8,
          cancom: 1,
          precom: 0,
          mondes: 0,
          coduni: 1,
          monitb: 0,
          moncos: 0,
          monimp: 0,
          numord: 2,
          pordes: 0,
          despro: "Segundo artículo",
          desuni: "Unidad",
        },
      ],
    });

    const response = await getCxpCompra("COMP-100");
    expect(response).toMatchObject({
      compra: { numfac: "COMP-100" },
      detalles: [{ codpro: 7 }, { codpro: 8 }],
    });

    await useCxpStore.getState().CargarCompra("COMP-100", "compra");
    expect(useCxpStore.getState().CompraSeleccionada).toMatchObject({
      compra: { numfac: "COMP-100" },
      detalles: [{ codpro: 7 }, { codpro: 8 }],
    });
    useCxpStore.getState().LimpiarCompra();
  });

  it("consulta la compra asociada al número de registro CxP", async () => {
    mock.onGet("/api/cxp/compras-by-registro/REG-100").reply(200, {
      compra: {
        numfac: "COMP-100",
        fecfac: "2026-10-12T00:00:00",
        reffac: "REF-100",
        totfac: 118,
        totdes: 0,
        codsup: 42,
        totitb: 18,
        totfle: 0,
        ncffac: "B0100000001",
        subtot: 100,
        refreg: "REG-100",
      },
      detalles: [],
    });

    const response = await getCxpCompraPorRegistro("REG-100");
    expect(response).toMatchObject({
      compra: { refreg: "REG-100" },
      detalles: [],
    });

    await useCxpStore.getState().CargarCompra("REG-100", "registro");
    expect(useCxpStore.getState().CompraSeleccionada).toMatchObject({
      compra: { refreg: "REG-100" },
      detalles: [],
    });
    useCxpStore.getState().LimpiarCompra();
  });
});
