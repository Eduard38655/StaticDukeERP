import { afterEach, beforeEach, describe, expect, it } from "vitest";
import MockAdapter from "axios-mock-adapter";
import { api } from "@/lib/http";
import { cancelAdjustment, createAdjustment, getAdjustment, getAdjustments } from "./adjustmentApi";

describe("contratos de ajustes", () => {
  let mock: MockAdapter;
  beforeEach(() => { mock = new MockAdapter(api); mock.onGet("/api/users/csrf").reply(200, { token: "test-csrf" }); });
  afterEach(() => mock.restore());
  it("envía entradas sin confiar en totales o usuario del cliente", async () => {
    const command = { date: "2026-10-02", typeId: 2, warehouseId: 1, comment: "Conteo", reference: "", lines: [{ productId: 1, unitId: 1, quantity: 2, unitPrice: 10 }] };
    mock.onPost("/api/inventory/adjustments", command).reply(201, { number: "H000003763", total: 20 });
    await expect(createAdjustment(command)).resolves.toEqual({ number: "H000003763", total: 20 });
  });
  it("conserva el conflicto de saldo insuficiente", async () => {
    mock.onPost("/api/inventory/adjustments/H000003763/cancel").reply(409, { detail: "Existencia insuficiente", status: 409 });
    await expect(cancelAdjustment("H000003763", { date: "2026-10-02", reason: "Error" })).rejects.toMatchObject({ status: 409, message: "Existencia insuficiente" });
  });
  it("envía filtros y paginación", async () => {
    mock.onGet("/api/inventory/adjustments", { params: { isCanceled: true, warehouseId: 1, page: 2, pageSize: 20 } }).reply(200, { items: [], page: 2, pageSize: 20, totalItems: 20, totalPages: 1 });
    expect((await getAdjustments({ isCanceled: true, warehouseId: 1, page: 2 })).page).toBe(2);
  });
  it("rechaza un documento incompleto para impresión", async () => {
    mock.onGet("/api/inventory/adjustments/H000003763").reply(200, { header: { number: "H000003763" }, lines: [] });
    await expect(getAdjustment("H000003763")).rejects.toMatchObject({ name: "ErrorContratoApi" });
  });
});
