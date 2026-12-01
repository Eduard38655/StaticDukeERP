import { api } from "@/lib/http";
import MockAdapter from "axios-mock-adapter";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import {
  getBankCheckRequestDetails,
  getBankCheckRequests,
  getBankCreditNoteById,
  getBankInitialBalanceById,
  getBankReconciliation,
  getBankReconciliationById,
} from "./BanksFeatures";

describe("Consultas adicionales de Banks", () => {
  let mock: MockAdapter;

  beforeEach(() => {
    mock = new MockAdapter(api);
    mock.onGet("/api/users/csrf").reply(200, { token: "test-csrf" });
  });

  afterEach(() => mock.restore());

  it("envía filtros combinados al listado de conciliación", async () => {
    mock.onGet("/api/banks/reconciliation").reply(200, {
      page: {
        items: [],
        page: 2,
        pageSize: 25,
        totalItems: 0,
        totalPages: 0,
      },
      totals: {
        totalItems: 0,
        totalDebit: 0,
        totalCredit: 0,
        reconciledItems: 0,
        pendingItems: 0,
      },
    });

    const filters = {
      dateFrom: "2026-10-01",
      dateTo: "2026-10-31",
      accountId: 17,
      status: 1,
      search: "CH-42",
      minAmount: 10,
      maxAmount: 500,
      page: 2,
      pageSize: 25,
      sortBy: "amount",
      sortDirection: "asc" as const,
    };

    await expect(getBankReconciliation(filters)).resolves.toMatchObject({
      page: { page: 2, pageSize: 25 },
      totals: { totalItems: 0, pendingItems: 0 },
    });
    expect(mock.history.get[0].params).toEqual(filters);
  });

  it("envía filtros combinados al listado de solicitudes", async () => {
    mock.onGet("/api/banks/check-requests").reply(200, {
      items: [],
      page: 1,
      pageSize: 25,
      totalItems: 0,
      totalPages: 0,
    });

    const filters = {
      accountId: 12,
      requesterId: 8,
      status: 0,
      minAmount: 100,
      maxAmount: 800,
      page: 1,
      pageSize: 25,
      sortBy: "date",
      sortDirection: "desc" as const,
    };

    await expect(getBankCheckRequests(filters)).resolves.toMatchObject({
      items: [],
      totalItems: 0,
    });
    expect(mock.history.get[0].params).toEqual(filters);
  });

  it("consulta el detalle sin mezclarlo con el listado de cheques", async () => {
    mock
      .onGet("/api/banks/check-requests/SOL000001/details")
      .reply(200, {
        request: {
          numsol: "SOL000001",
          fecsol: "2026-10-02T00:00:00",
          codsup: 4,
          horsol: null,
          totsol: 250,
          codtra: null,
          codusu: 2,
          nulo: 0,
          codcue: 1,
          feccan: "1900-01-01T00:00:00",
          usucan: 0,
          notcan: null,
          consol: "Pago",
          nomben: "Beneficiario",
          numche: null,
          numreg: 5,
          totretisr: 0,
          totretitb: 0,
          tipsol: null,
          sucursal: null,
        },
        details: [],
      });

    await expect(getBankCheckRequestDetails("SOL000001")).resolves.toMatchObject({
      request: { numsol: "SOL000001", codcue: 1 },
      details: [],
    });
    expect(mock.history.get[0].url).toBe(
      "/api/banks/check-requests/SOL000001/details",
    );
  });

  it("consulta los detalles por ID de conciliación, balance y nota", async () => {
    mock.onGet("/api/banks/reconciliation/12").reply(200, {
      reconciliation: {
        numcon: 12,
        feccon: "2026-10-02T00:00:00",
        codcue: 5,
        totcon: 250,
        codusu: 1,
        feccan: "1900-01-01T00:00:00",
        notcan: "",
        usucan: 0,
        nulo: 0,
        balAnt: 100,
        fecAnt: "2026-10-01T00:00:00",
        fechaRegistro: null,
        balanceTransito: null,
        balanceLibro: null,
        sucursal: null,
      },
      details: [{
        numcon: 12,
        numreg: 31,
        mondeb: 250,
        moncre: 0,
        estreg: "A",
        codtip: 1,
        desreg: "Cheque",
        numche: 22,
        nulo: 0,
      }],
    });
    mock.onGet("/api/banks/initial-balances/5").reply(200, {
      codcue: 5,
      numcue: "12345",
      codban: 2,
      descue: "Cuenta corriente",
      dircue: "",
      telcue: "",
      gercue: "",
      ultche: 0,
      balini: 100,
      fecini: "2026-10-01T00:00:00",
      forche: 0,
      tipcue: 1,
      nulo: 0,
      cuecon: "",
      codtar: null,
      cuenta: null,
      orden: null,
      fornom: null,
      cuepri: null,
    });
    mock.onGet("/api/banks/credit-notes/NC00000001").reply(200, {
      numreg: "NC00000001",
      fecreg: "2026-10-02T00:00:00",
      numfac: "FA00000001",
      codcli: 7,
      tipReg: 1,
      horreg: null,
      refreg: "",
      conreg: "Nota de crédito",
      totitb: 0,
      totreg: 100,
      ncfreg: "B0400000001",
      ncffac: "",
      codven: 1,
      codusu: 1,
      codtra: "",
      balcli: 0,
      nulo: 0,
      feccan: "1900-01-01T00:00:00",
      notcan: "",
      usucan: 0,
      tipcre: 1,
      totgra: 100,
      totexe: 0,
      monimp: 0,
      tipdoc: null,
      moneda: null,
      fechaRegistro: null,
      tasa: null,
      rnccli: null,
      encfTrackid: null,
      encfEstatus: null,
      encfCodigoSeguridad: null,
      encfFechaFirma: null,
      fecVenNcf: null,
      sucursal: null,
      totgraesp: null,
    });

    const [reconciliation, balance, note] = await Promise.all([
      getBankReconciliationById(12),
      getBankInitialBalanceById(5),
      getBankCreditNoteById("NC00000001"),
    ]);

    expect(reconciliation.details).toHaveLength(1);
    expect(balance.codcue).toBe(5);
    expect(note.numreg).toBe("NC00000001");
    expect(mock.history.get.map((request) => request.url)).toEqual(
      expect.arrayContaining([
        "/api/banks/reconciliation/12",
        "/api/banks/initial-balances/5",
        "/api/banks/credit-notes/NC00000001",
      ]),
    );
  });
});
