import { afterEach, beforeEach, describe, expect, it } from "vitest";
import MockAdapter from "axios-mock-adapter";
import { api } from "@/lib/http";
import { createGeneralInvoice, getInvoice, getInvoiceForPrint, type InvoicePrint } from "./invoiceApi";

const invoice: InvoicePrint = {
  number: "A 1/2", date: "2026-10-16", ncf: "", ncfDueDate: null, invoiceKind: 0,
  company: null, isWorkshop: false, clientName: "Cliente", clientTaxId: "", clientAddress: "",
  salespersonName: "Vendedor", plate: "", vehicleDescription: "", mileage: 0, nextChangeDate: null,
  comment: "", subtotal: 100, discount: 0, tax: 18, total: 118,
  cashAmount: 118, cardAmount: 0, checkAmount: 0,
  lines: [{ description: "Producto", quantity: 1, unit: "UND", unitPrice: 118, discountPercent: 0,
    discount: 0, tax: 18, amount: 118 }],
};

describe("invoice API contracts", () => {
  let mock: MockAdapter;
  beforeEach(() => { mock = new MockAdapter(api); mock.onGet("/api/users/csrf").reply(200, { token: "test-csrf" }); });
  afterEach(() => mock.restore());

  it("uses the consultation endpoint and forwards cancellation without requesting printing", async () => {
    const controller = new AbortController();
    mock.onGet("/api/invoices/A%201%2F2").reply(config => {
      expect(config.signal?.aborted).toBe(false);
      return [200, invoice];
    });
    await expect(getInvoice("A 1/2", controller.signal)).resolves.toEqual(invoice);
    expect(mock.history.get.map(request => request.url)).toEqual(["/api/invoices/A%201%2F2"]);
  });

  it("keeps permission failures of the printing endpoint visible", async () => {
    mock.onGet("/api/invoices/A%201%2F2/print").reply(403, { detail: "No tienes permiso para imprimir.", status: 403 });
    await expect(getInvoiceForPrint("A 1/2")).rejects.toMatchObject({ status: 403, message: "No tienes permiso para imprimir." });
  });

  it("preserves a confirmed number when detail retrieval is pending and never repeats the POST", async () => {
    mock.onPost("/api/invoices/general").reply(config => {
      expect(JSON.parse(config.data)).toMatchObject({ customerId: 1, ncfType: "" });
      return [201, { number: "A000000001", ncf: "", ncfDueDate: null, total: 118, creditAmount: 0,
        paidAmount: 118, detailsPending: true }];
    });
    await expect(createGeneralInvoice({ customerId: 1, ncfType: "", invoiceKind: 0, salespersonId: 7,
      rnc: null, dueDate: null, comment: "", payments: [{ method: "Efectivo", amount: 118 }],
      lines: [{ productId: 1, quantity: 1, unitPrice: 118, discountPercent: 0 }] }))
      .resolves.toMatchObject({ number: "A000000001", detailsPending: true });
    expect(mock.history.post).toHaveLength(1);
  });
});
