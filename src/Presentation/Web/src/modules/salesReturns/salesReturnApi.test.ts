import { afterEach, beforeEach, describe, expect, it } from "vitest";
import MockAdapter from "axios-mock-adapter";
import { api } from "@/lib/http";
import { cancelSalesReturn, getSalesReturns } from "./salesReturnApi";

describe("contrato de anulación de devoluciones", () => {
  let mock: MockAdapter;
  beforeEach(() => { mock = new MockAdapter(api); mock.onGet("/api/users/csrf").reply(200, { token: "test-csrf" }); });
  afterEach(() => { mock.restore(); });

  it("envía fecha y motivo y valida el resultado", async () => {
    const data = { date: "2026-10-02", reason: "Factura incorrecta" };
    mock.onPost("/api/sales-returns/D000000001/cancel", data).reply(200, {
      number: "D000000001", invoiceNumber: "A000000001", ...data,
    });
    await expect(cancelSalesReturn("D000000001", data)).resolves.toMatchObject(data);
  });

  it("conserva el mensaje del servidor si la devolución ya fue anulada", async () => {
    mock.onPost("/api/sales-returns/D000000001/cancel").reply(409, {
      title: "SalesReturn.AlreadyCanceled", detail: "Esta devolución ya está anulada.", status: 409,
    });
    await expect(cancelSalesReturn("D000000001", { date: "2026-10-02", reason: "Error" }))
      .rejects.toMatchObject({ status: 409, message: "Esta devolución ya está anulada." });
  });

  it("recupera el estado y motivo de anulación para el historial", async () => {
    mock.onGet("/api/sales-returns").reply(200, { items: [{
      number: "D000000001", invoiceNumber: "A000000001", date: "2026-10-01", ncf: "", clientName: "Cliente",
      total: 118, tax: 18, invoiceKind: 0, isCanceled: true, cancellationDate: "2026-10-02", cancellationReason: "Error",
    }], page: 1, pageSize: 20, totalItems: 1, totalPages: 1 });
    const result = await getSalesReturns("");
    expect(result.items[0]).toMatchObject({ isCanceled: true, cancellationReason: "Error" });
  });
});
