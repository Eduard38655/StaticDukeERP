import MockAdapter from "axios-mock-adapter";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import { api, endClientSession } from "@/lib/http";
import {
  ncf606Api,
  ncf607Api,
  ncf608Api,
  registrosNcfApi,
  secuenciasNcfApi,
} from "@/api/NCF.api";
import { useNCFStore } from "@/store/useNCFStore";

describe("contratos de la API NCF", () => {
  let mock: MockAdapter;

  beforeEach(() => {
    endClientSession();
    mock = new MockAdapter(api);
  });

  afterEach(() => {
    mock.restore();
    endClientSession();
  });

  it("conserva la ruta y la paginación de registros que consume el store", async () => {
    const response = {
      items: [{
        numero: 8,
        tipoNcf: "31",
        descripcion: "Crédito fiscal",
        serie: "B",
        secuencia: 1,
        final: 10,
        fecVenNcf: null,
        usoVentas: 1,
        alertaRestando: 2,
      }],
      page: 2,
      pageSize: 5,
      totalItems: 6,
      totalPages: 2,
    };

    mock.onGet("/api/ncf/registros").reply((request) => {
      expect(request.params).toEqual({ search: " B ", page: 2, pageSize: 5 });
      return [200, response];
    });

    await expect(registrosNcfApi.listar(" B ", 2, 5)).resolves.toMatchObject({
      items: [{ numero: 8, tipoNcf: "31" }],
      totalItems: 6,
      totalPages: 2,
    });
  });

  it("usa el contrato de secuencias propuesto: GET paginado y POST", async () => {
    mock.onGet("/api/tax/sequences").reply((request) => {
      expect(request.params).toEqual({ search: "31", page: 1, pageSize: 10 });
      return [200, { items: [], page: 1, pageSize: 10, totalItems: 0, totalPages: 0 }];
    });
    mock.onGet("/api/users/csrf").reply(200, { token: "test-csrf" });
    mock.onPost("/api/tax/sequences").reply((request) => {
      expect(JSON.parse(request.data)).toEqual({
        fechaSolicitud: "2026-10-01T00:00:00", numeroSolicitud: "SOL-1", numeroAutorizacion: "AUT-1",
        tipoNcf: "31", serie: "E", inicio: 1, fin: 10, fechaVencimiento: "2027-10-01T00:00:00",
      });
      return [200, { idRegistro: 11 }];
    });
    mock.onPut("/api/tax/sequences/11").reply(204);

    await expect(secuenciasNcfApi.listar("31", 1, 10)).resolves.toMatchObject({
      items: [],
      totalItems: 0,
    });
    const form = {
      fechaSolicitud: "2026-10-01", numeroSolicitud: "SOL-1", numeroAutorizacion: "AUT-1", tipoNcf: "31", serie: "e",
      inicio: "1", fin: "10", fechaVencimiento: "2027-10-01",
    };
    await expect(secuenciasNcfApi.crear(form)).resolves.toEqual({ idRegistro: 11 });
    await secuenciasNcfApi.actualizar(11, { ...form, fin: "20" });
    expect(mock.history.put[0]?.data && JSON.parse(mock.history.put[0].data)).toEqual({
      numeroSolicitud: "SOL-1", numeroAutorizacion: "AUT-1", fin: 20, fechaVencimiento: "2027-10-01T00:00:00",
    });
  });

  it("consulta reportes 606 por período y solo expone lectura", async () => {
    const response = {
      items: [{
        encabezado: {
          numreg: 1, rncEmp: "101000000", fecreg: "2026-10-01T00:00:00.000Z",
          perenv: "202610", canreg: 1, nomEmp: "Empresa", totreg: 100,
          totitb: 18, codusu: 1, totretitb: null, totretisr: null,
        },
        detalle: {
          numreg: 1, rncSup: "101000001", tipfac: 1, fecfac: "2026-10-01T00:00:00.000Z",
          monfac: 100, monitb: 18, ordreg: 1, tipobs: 0,
          fecpag: "2026-10-01T00:00:00.000Z", itbret: 0,
          commod: "", numdoc: "", reffac: "", tipreg: 1, nomSup: "Suplidor",
          tipo: null, totret: null, forpag: null, monpro: null, monotros: null,
          monimpsel: null, monisrper: null, codtipret: null, monitbcom: null,
          monitbade: null, monitbcos: null, monitbpro: null, montobie: null,
          montoser: null, isrret: null, ncfreg: null, itbisProporcionalidad: null,
        },
      }],
      page: 1,
      pageSize: 10,
      totalItems: 1,
      totalPages: 1,
    };
    mock.onGet("/api/tax/reports/606").reply((request) => {
      expect(request.params).toEqual({ period: "202610", page: 1, pageSize: 10 });
      return [200, response];
    });

    await expect(ncf606Api.listar("202610", 1, 10)).resolves.toMatchObject({
      items: [{ encabezado: { perenv: "202610" }, detalle: { ordreg: 1 } }],
      totalItems: 1,
    });
    expect(Object.keys(ncf606Api)).toEqual(["listar"]);
  });

  it("envía el período a las consultas 607 y 608", async () => {
    const emptyPage = {
      items: [],
      page: 1,
      pageSize: 10,
      totalItems: 0,
      totalPages: 0,
    };
    mock.onGet("/api/tax/reports/607").reply((request) => {
      expect(request.params).toEqual({ period: "2026-10", page: 1, pageSize: 10 });
      return [200, emptyPage];
    });
    mock.onGet("/api/tax/reports/608").reply((request) => {
      expect(request.params).toEqual({ period: "2026-10", page: 1, pageSize: 10 });
      return [200, emptyPage];
    });

    await expect(ncf607Api.listar("2026-10", 1, 10)).resolves.toMatchObject({ items: [] });
    await expect(ncf608Api.listar("2026-10", 1, 10)).resolves.toMatchObject({ items: [] });
  });

  it("mantiene acciones y paginación separadas en el store para 606, 607 y 608", async () => {
    mock.onGet("/api/tax/reports/606").reply(200, {
      items: [], page: 1, pageSize: 10, totalItems: 6, totalPages: 1,
    });
    mock.onGet("/api/tax/reports/607").reply(200, {
      items: [], page: 1, pageSize: 10, totalItems: 7, totalPages: 1,
    });
    mock.onGet("/api/tax/reports/608").reply(200, {
      items: [], page: 1, pageSize: 10, totalItems: 8, totalPages: 1,
    });

    const store = useNCFStore.getState();
    await store.CargarNCF606("202610", 1, 10);
    await store.CargarNCF607("2026-10", 1, 10);
    await store.CargarNCF608("2026-10", 1, 10);

    expect(mock.history.get.map((request) => request.url)).toEqual([
      "/api/tax/reports/606",
      "/api/tax/reports/607",
      "/api/tax/reports/608",
    ]);
    expect(useNCFStore.getState()).toMatchObject({
      totalItems606: 6,
      totalItems607: 7,
      totalItems608: 8,
      error606: null,
      error607: null,
      error608: null,
    });
  });
});
