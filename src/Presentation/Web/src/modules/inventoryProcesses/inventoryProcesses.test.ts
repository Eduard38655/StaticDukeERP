import { afterEach, beforeEach, describe, expect, it } from "vitest";
import MockAdapter from "axios-mock-adapter";
import { api } from "@/lib/http";
import { routeAccess } from "@/modules/security/access";
import {
  cancelDocument, cancellationUrls, createPurchase, getReturnable, getSalesStatistics, quotePurchase, type PurchaseCommand,
} from "./processApi";
import { addDays, cashDeclared, parseDecimal, todayInSantoDomingo, validatePurchaseLines, type DraftLine } from "./processDraft";

const totals = { subtotal: 30080, discount: 0, tax: 5414.4, freight: 0, total: 35494.4, taxed: 30080, exempt: 0, cost: 35494.4 };
const line = { position: 1, productId: 415, unitId: 1, description: "Filtro ficticio", quantity: 320, unitPrice: 94, gross: 30080, discount: 0, discountPercent: 0, taxRate: 18, tax: 5414.4, unitCost: 110.92, factor: 1, content: 320, net: 30080 };
const draft = (patch: Partial<DraftLine> = {}): DraftLine => ({ key: "a", productId: 1, productName: "X", unitId: 1, unitName: "UND", quantity: "2", unitPrice: "10.12345", discount: "0", ...patch });

describe("borrador de procesos de compras", () => {
  it("valida la precisión del procedimiento legacy", () => {
    expect(parseDecimal("1,25", 2)).toBe(1.25);
    expect(parseDecimal("1.255", 2)).toBeNull();
    expect(parseDecimal("-1", 2)).toBeNull();
    expect(parseDecimal("0", 2, { allowZero: false })).toBeNull();
    expect(validatePurchaseLines([draft()]).lines).toEqual([{ productId: 1, unitId: 1, quantity: 2, unitPrice: 10.12345, discount: 0 }]);
    expect(validatePurchaseLines([draft({ unitPrice: "1.123456" })]).errors.a).toMatch(/5 decimales/);
    expect(validatePurchaseLines([draft({ discount: "30" })]).errors.a).toMatch(/supera/);
    const repeated = validatePurchaseLines([draft(), draft({ key: "b" })]);
    expect(repeated.lines).toHaveLength(1);
    expect(repeated.errors.b).toMatch(/repetido/);
  });

  it("previsualiza el cuadre igual que la API", () => {
    const result = cashDeclared({ 2000: 1, 100: 3, 1: 7 }, { openingCash: 500, checks: 100, cards: 0, dollars: 10, dollarRate: 59.5, deposits: 0, other: 0 });
    expect(result).toEqual({ cash: 2307, dollarTotal: 595, declared: 2502 });
  });

  it("calcula fechas en Santo Domingo", () => {
    expect(todayInSantoDomingo(new Date("2026-11-06T02:30:00Z"))).toBe("2026-11-05");
    expect(addDays("2026-12-20", 30)).toBe("2027-01-19");
  });

  it("protege las rutas de proceso con los códigos legacy", () => {
    expect(routeAccess("/inventario/ordenes-compra").codes).toEqual([12, 102]);
    expect(routeAccess("/inventario/compras").codes).toEqual([13, 37]);
    expect(routeAccess("/inventario/devoluciones-compra").codes).toEqual([14, 38]);
    expect(routeAccess("/inventario/conduces").codes).toEqual([36]);
    expect(routeAccess("/inventario/estadisticas").codes).toEqual([111]);
    expect(routeAccess("/inventario/cierre-facturacion").codes).toEqual([105]);
    expect(routeAccess("/inventario/cuadre-caja/nuevo").codes).toEqual([101]);
    expect(routeAccess("/inventario/inventario-inicial/editor").codes).toEqual([15]);
  });
});

describe("contratos de procesos", () => {
  let mock: MockAdapter;
  beforeEach(() => {
    mock = new MockAdapter(api);
    mock.onGet("/api/users/csrf").reply(200, { token: "synthetic-csrf" });
  });
  afterEach(() => mock.restore());

  it("cotiza en la API y no envía totales del navegador", async () => {
    mock.onPost("/api/purchasing/quote").reply(200, { totals, lines: [line] });
    const result = await quotePurchase({ taxMode: 3, freight: 0, lines: [{ productId: 415, unitId: 1, quantity: 320, unitPrice: 94, discount: 0 }] });
    expect(result.totals.total).toBe(35494.4);
    expect(JSON.parse(mock.history.post[0].data)).not.toHaveProperty("total");
  });

  it("registra la compra y valida el contrato de respuesta", async () => {
    mock.onPost("/api/purchasing/receipts").reply(201, { number: "G000000001", totals, lines: [line] });
    const command: PurchaseCommand = { date: "2026-11-05", supplierId: 8, supplierInvoice: "PB-1", ncf: "E310000000001", generateInformalNcf: false, credit: true, dueDate: "2026-12-05", warehouseId: 1, taxMode: 3, currencyId: 1, exchangeRate: 1, comment: "", orderNumber: null, freight: 0, lines: [] };
    await expect(createPurchase(command)).resolves.toMatchObject({ number: "G000000001" });
    mock.onPost("/api/purchasing/receipts").reply(201, { number: "", totals, lines: [] });
    await expect(createPurchase(command)).rejects.toThrow(/contrato/);
  });

  it.each(Object.keys(cancellationUrls) as (keyof typeof cancellationUrls)[])("anula %s con fecha y motivo, sin actor del navegador", async (kind) => {
    mock.onPost(cancellationUrls[kind]("A/1")).reply(200, { number: "A/1", date: "2026-11-05", reason: "Error" });
    await cancelDocument(kind, "A/1", { date: "2026-11-05", reason: "Error" });
    const body = JSON.parse(mock.history.post[0].data);
    expect(body).toEqual({ date: "2026-11-05", reason: "Error" });
    expect(mock.history.post[0].url).toContain("A%2F1");
  });

  it("conserva el conflicto de la API al consultar una compra", async () => {
    mock.onGet("/api/purchasing/receipts/G1/returnable").reply(409, { status: 409, detail: "El número identifica más de un documento (la compra)." });
    await expect(getReturnable("G1")).rejects.toMatchObject({ status: 409 });
  });

  it("consulta estadísticas con los filtros indicados", async () => {
    const row = { key: "1", label: "A", documents: 1, quantity: 2, sales: 100, discount: 0, tax: 18, cost: 60, margin: 40 };
    mock.onGet("/api/sales-statistics").reply(200, { from: "2026-10-01", to: "2026-10-31", groupBy: "product", rows: [row], totals: { ...row, key: "", label: "Total" } });
    const result = await getSalesStatistics({ from: "2026-10-01", to: "2026-10-31", groupBy: "product" });
    expect(result.rows[0].margin).toBe(40);
    expect(mock.history.get.find((request) => request.url === "/api/sales-statistics")?.params).toMatchObject({ from: "2026-10-01", groupBy: "product" });
  });
});
