import { afterEach, beforeEach, describe, expect, it } from "vitest";
import MockAdapter from "axios-mock-adapter";
import { api } from "@/lib/http";
import { cancelSalesOrder, getSalesOrders, searchOrderCustomers } from "./salesOrderApi";

const customerRow = {
  code: 46985, name: "\u0002VEGETALES GARCIA GALAN SRL", phone: "", fax: "", mobile: "", address: "",
  email: "", city: "SANTO DOMINGO", salespersonId: 1, salespersonName: "RUTH", routeId: 1,
  routeName: "RUTA 01", taxId: "1-33-30266-7", conditionId: 1, taxExempt: false,
};

describe("contrato de pedidos", () => {
  let mock: MockAdapter;
  beforeEach(() => { mock = new MockAdapter(api); mock.onGet("/api/users/csrf").reply(200, { token: "test-csrf" }); });
  afterEach(() => { mock.restore(); });

  it("busca clientes por la columna elegida y limpia caracteres de control legacy", async () => {
    mock.onGet("/api/sales-orders/customers", { params: { search: "GARCIA", searchBy: "nombre", page: 1, pageSize: 25 } })
      .reply(200, { items: [customerRow], page: 1, pageSize: 25, totalItems: 1, totalPages: 1 });

    const result = await searchOrderCustomers("GARCIA", "nombre", 1, 25);

    expect(result.items[0]).toMatchObject({ code: 46985, name: "VEGETALES GARCIA GALAN SRL", routeName: "RUTA 01" });
  });

  it("filtra el historial por cliente solo cuando hay uno seleccionado", async () => {
    mock.onGet("/api/sales-orders", { params: { search: "", page: 1, pageSize: 20, customerId: 46985 } })
      .reply(200, { items: [], page: 1, pageSize: 20, totalItems: 0, totalPages: 0 });
    mock.onGet("/api/sales-orders", { params: { search: "", page: 1, pageSize: 20 } })
      .reply(200, { items: [{
        number: "G000000002", date: "2020-06-10T00:00:00", reference: "", customerId: 1,
        customerName: "CONTADO", total: 47000, status: "Activo", isEditable: true,
      }], page: 1, pageSize: 20, totalItems: 1, totalPages: 1 });

    await expect(getSalesOrders("", 46985, 1, 20)).resolves.toMatchObject({ totalItems: 0 });
    await expect(getSalesOrders("", null, 1, 20)).resolves.toMatchObject({ items: [{ status: "Activo" }] });
  });

  it("conserva el mensaje del procedimiento si el pedido ya fue procesado", async () => {
    mock.onPost("/api/sales-orders/G000000002/cancel", { reason: "Error" }).reply(409, {
      title: "SalesOrder.NotEditable", detail: "El pedido G000000002 ya fue procesado o anulado y no se puede modificar.", status: 409,
    });

    await expect(cancelSalesOrder("G000000002", "Error"))
      .rejects.toMatchObject({ status: 409, message: "El pedido G000000002 ya fue procesado o anulado y no se puede modificar." });
  });
});
