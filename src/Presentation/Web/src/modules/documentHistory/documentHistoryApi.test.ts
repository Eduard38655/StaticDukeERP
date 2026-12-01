import { afterEach, beforeEach, describe, expect, it } from "vitest";
import MockAdapter from "axios-mock-adapter";
import { api } from "@/lib/http";
import { documentEndpoints, documentKinds, getDocumentHistory, getHistoryDocument } from "./documentHistoryApi";

const header = { number: "DOC/001", date: "2026-10-17T08:00:00", reference: "Referencia ficticia", partyName: "Suplidor de prueba", total: 123.456789, rawStatus: 3, branchId: 1, warehouseId: null, currencyId: 2 };
const detail = {
  header, fields: [{ key: "currency", label: "Moneda", value: "USD" }], readOnlyReason: "Consulta de documentos guardados.",
  lines: [{ position: 1, productId: 123, description: "Producto ficticio", unitName: "Unidad", quantity: 0.0001, unitPrice: 123.456789, discount: null, tax: null, amount: 55.55, previousQuantity: 0, reference: null, conversionFactor: 1.2345, previousConversionFactor: 0.0001, date: "2026-10-16T08:00:00", rawStatus: 7 }],
};

describe("consulta de documentos guardados", () => {
  let mock: MockAdapter;
  beforeEach(() => { mock = new MockAdapter(api); });
  afterEach(() => mock.restore());

  it.each(documentKinds)("consulta únicamente el endpoint GET de %s y conserva los filtros", async (kind) => {
    const params = { search: "ficticio", from: "2026-10-01", to: "2026-10-17", rawStatus: 3, page: 2, pageSize: 20 };
    mock.onGet(documentEndpoints[kind], { params }).reply(200, { items: [header], page: 2, pageSize: 20, totalItems: 21, totalPages: 2 });
    const result = await getDocumentHistory(kind, params);
    expect(result.items[0]).toEqual(header);
    expect(mock.history.get).toHaveLength(1);
    expect(mock.history.post).toHaveLength(0);
    expect(mock.history.put).toHaveLength(0);
    expect(mock.history.delete).toHaveLength(0);
  });

  it.each(documentKinds)("codifica la identidad del detalle de %s sin alterar precisión o estado", async (kind) => {
    mock.onGet(`${documentEndpoints[kind]}/DOC%2F001`).reply(200, detail);
    await expect(getHistoryDocument(kind, header.number)).resolves.toEqual(detail);
  });

  it("conserva el total desconocido de inventario inicial y no lo convierte a cero", async () => {
    mock.onGet("/api/inventory/opening-balances/DOC%2F001").reply(200, { ...detail, header: { ...header, total: null } });
    expect((await getHistoryDocument("openingInventory", header.number)).header.total).toBeNull();
  });

  it.each([404, 409])("conserva el error %s de identidad sin fabricar renglones", async (status) => {
    mock.onGet("/api/purchasing/receipts/DOC%2F001").reply(status, { status, detail: "No se puede abrir este documento." });
    await expect(getHistoryDocument("purchases", header.number)).rejects.toMatchObject({ status, message: "No se puede abrir este documento." });
  });

  it("rechaza un detalle incompleto en lugar de mostrar importes falsos", async () => {
    mock.onGet("/api/cash-reconciliations/DOC%2F001").reply(200, { header, fields: [], lines: [{ position: 1 }], readOnlyReason: "Consulta" });
    await expect(getHistoryDocument("cashReconciliation", header.number)).rejects.toMatchObject({ name: "ErrorContratoApi" });
  });

  it("cancela la consulta anterior sin entregar su documento", async () => {
    const controller = new AbortController();
    mock.onGet("/api/purchasing/orders/DOC%2F001").reply(() => { controller.abort(); return [200, detail]; });
    await expect(getHistoryDocument("purchaseOrders", header.number, controller.signal)).rejects.toMatchObject({ code: "ERR_CANCELED" });
  });
});
