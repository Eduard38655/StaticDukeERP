import { afterEach, beforeEach, describe, expect, it } from "vitest";
import MockAdapter from "axios-mock-adapter";
import { api } from "@/lib/http";
import { loadAllPages } from "@/Views/facturas/components/facturacionShared";
import { closePreInvoice, createPreInvoice, getPreInvoice, getPreInvoiceEmployees, getPreInvoiceHistory, getPreInvoiceHistoryInvoice, getPreInvoices, updatePreInvoice, type CreatePreInvoiceInput } from "./preInvoiceApi";

describe("pre-invoice employees", () => {
  const mock = new MockAdapter(api);
  beforeEach(() => mock.onGet("/api/users/csrf").reply(200, { token: "test-csrf" }));
  afterEach(() => mock.reset());

  it("loads every page through the pre-invoice selector endpoint", async () => {
    const controller = new AbortController();
    mock.onGet("/api/pre-invoices/employees").reply((request) => {
      const page = request.params.page;
      expect(request.params.pageSize).toBe(100);
      return [200, {
        items: [{ code: String(page), name: `Employee ${page}` }],
        page, pageSize: 100, totalItems: 101, totalPages: 2,
      }];
    });

    const employees = await loadAllPages((page) => getPreInvoiceEmployees(page, controller.signal));
    expect(employees).toEqual([{ code: 1, name: "Employee 1" }, { code: 2, name: "Employee 2" }]);
    expect(mock.history.get).toHaveLength(2);
    expect(mock.history.get.every((request) => request.url === "/api/pre-invoices/employees")).toBe(true);
  });

  const document = {
    number: 42, vehicleId: 1, date: "2026-10-09T00:00:00", clientId: 1, clientName: "Customer",
    plate: "TEST42", vehicleDescription: "Vehicle", serviceBay: "1", currentMileage: 100, nextChangeMileage: 3100, changeIntervalCode: 3, changeTimeCode: 0,
    nextChangeDate: null, comment: "Stored comment", subtotal: 100, discount: 0, tax: 0, total: 100,
    printSticker: false, isEditable: false, canInvoice: true, status: "closed", invoiceNumber: "",
    employeeIds: [7], lines: [],
  };

  const input: CreatePreInvoiceInput = {
    vehicleId: 1, currentMileage: 100, changeIntervalCode: 3, changeTimeCode: 0,
    serviceBay: "1", employeeIds: [7], comment: "Draft comment", printSticker: false,
    lines: [{ productId: 123, quantity: 1, unitPrice: 100, discountPercent: 0 }],
  };

  it("creates through the web tracking route using the existing document contract", async () => {
    mock.onPost("/api/pre-invoices/web", input).reply(201, { ...document, status: "open", isEditable: true });

    await expect(createPreInvoice(input)).resolves.toMatchObject({ number: 42, status: "open", isEditable: true });

    expect(mock.history.post).toHaveLength(1);
    expect(mock.history.post[0].url).toBe("/api/pre-invoices/web");
    expect(JSON.parse(mock.history.post[0].data)).toEqual(input);
    expect(mock.history.post[0].headers?.["X-Duke-CSRF"]).toBeTruthy();
  });

  it("keeps edits on the existing update route", async () => {
    mock.onPut("/api/pre-invoices/42", input).reply(200, { ...document, status: "open", isEditable: true });

    await expect(updatePreInvoice(42, input)).resolves.toMatchObject({ number: 42, status: "open" });

    expect(mock.history.put).toHaveLength(1);
    expect(JSON.parse(mock.history.put[0].data)).toEqual(input);
    expect(mock.history.post).toHaveLength(0);
  });

  it("preserves a tracking failure without retrying through the untracked route", async () => {
    const originalInput = structuredClone(input);
    mock.onPost("/api/pre-invoices/web").reply(503, {
      status: 503, title: "PreInvoice.WebTrackingUnavailable", detail: "No se pudo registrar el origen web de la prefactura.",
    });

    await expect(createPreInvoice(input)).rejects.toMatchObject({
      status: 503, message: "No se pudo registrar el origen web de la prefactura.",
      problem: { title: "PreInvoice.WebTrackingUnavailable" },
    });

    expect(mock.history.post).toHaveLength(1);
    expect(mock.history.post[0].url).toBe("/api/pre-invoices/web");
    expect(input).toEqual(originalInput);
  });

  it("closes without sending editable fields and keeps closed documents invoiceable", async () => {
    mock.onPost("/api/pre-invoices/42/close").reply(200, document);
    await expect(closePreInvoice(42)).resolves.toMatchObject({ status: "closed", canInvoice: true, isEditable: false });
    expect(mock.history.post[0].data).toBeUndefined();
    expect(mock.history.post[0].headers?.["X-Duke-CSRF"]).toBeTruthy();
  });

  it("reads an automatically processed document with its invoice number", async () => {
    mock.onGet("/api/pre-invoices/42").reply(200, { ...document, status: "invoiced", canInvoice: false, invoiceNumber: "A000000001" });
    await expect(getPreInvoice(42)).resolves.toMatchObject({ status: "invoiced", canInvoice: false, invoiceNumber: "A000000001" });
  });

  it("keeps closed documents available in the selector", async () => {
    mock.onGet("/api/pre-invoices").reply(200, { items: [document], page: 1, pageSize: 20, totalItems: 1, totalPages: 1 });
    await expect(getPreInvoices("", 1, 20)).resolves.toMatchObject({ items: [{ status: "closed", canInvoice: true }] });
  });

  it("asks only for open documents when the Prefactura list requests it", async () => {
    mock.onGet("/api/pre-invoices").reply((request) => {
      expect(request.params).toMatchObject({ search: "A12", page: 2, pageSize: 20, onlyOpen: true });
      return [200, { items: [], page: 2, pageSize: 20, totalItems: 0, totalPages: 0 }];
    });
    await expect(getPreInvoices("A12", 2, 20, undefined, { onlyOpen: true })).resolves.toMatchObject({ items: [] });
  });

  it("omits the open-only filter by default so Factura still sees closed documents", async () => {
    mock.onGet("/api/pre-invoices").reply((request) => {
      expect(request.params.onlyOpen).toBeUndefined();
      return [200, { items: [], page: 1, pageSize: 20, totalItems: 0, totalPages: 0 }];
    });
    await getPreInvoices("", 1, 20);
  });

  it("preserves a conflict from a concurrent invoice or cancellation", async () => {
    mock.onPost("/api/pre-invoices/42/close").reply(409, { title: "PreInvoice.CannotClose", detail: "Already processed", status: 409 });
    await expect(closePreInvoice(42)).rejects.toMatchObject({ status: 409, message: "Already processed" });
  });

  it("searches invoice history sending only the filters in use", async () => {
    mock.onGet("/api/pre-invoices/history").reply((request) => {
      expect(request.params).toMatchObject({ model: "Corolla", year: 1995, page: 1, pageSize: 20 });
      expect(request.params.plate).toBeUndefined();
      expect(request.params.client).toBeUndefined();
      return [200, {
        items: [{ invoiceNumber: "A000000001", date: "2026-10-09T00:00:00", ncf: "E320000000001", clientId: "7", clientName: "Cliente", plate: "A123456", vehicleDescription: "COROLLA 1995", mileage: "5000", total: "445" }],
        page: 1, pageSize: 20, totalItems: 1, totalPages: 1,
      }];
    });
    await expect(getPreInvoiceHistory({ model: "Corolla", year: 1995 }, 1, 20)).resolves.toMatchObject({ items: [{ invoiceNumber: "A000000001", clientId: 7, mileage: 5000, total: 445 }] });
  });

  it("reads a history invoice with its technical sheet and model requirements", async () => {
    mock.onGet("/api/pre-invoices/history/A000000001").reply(200, {
      invoiceNumber: "A000000001", date: "2026-10-09T00:00:00", ncf: "", clientId: 7, clientName: "Cliente", plate: "A123456",
      vehicleDescription: "COROLLA", mileage: 5000, nextChangeDate: null, comment: "", subtotal: 377.12, discount: 0, tax: 67.88, total: 445,
      employeeIds: [15],
      vehicle: { vehicleId: 1, plate: "A123456", description: "COROLLA", modelId: 1, make: "TOYOTA", model: "COROLLA", color: "DORADO", year: 1995, changeEvery: 5000, changeMonths: 3, clientId: 7, clientName: "Cliente", isActive: true },
      lines: [{ order: 1, productId: 123, description: "FILTRO", unit: "UND", quantity: 1, unitPrice: 445, discountPercent: 0, amount: 445 }],
      requirements: [{ productId: 1, description: "ACEITE", department: "ACEITE", unit: "QT", quantity: 4, stock: 10 }],
    });
    await expect(getPreInvoiceHistoryInvoice("A000000001")).resolves.toMatchObject({ vehicle: { model: "COROLLA", year: 1995 }, lines: [{ productId: 123 }], requirements: [{ quantity: 4 }] });
  });

});
