import { afterEach, beforeEach, describe, expect, it } from "vitest";
import MockAdapter from "axios-mock-adapter";
import { api } from "@/lib/http";
import { cancelOperationalDocument, getCancellationReview, type CancellationKind } from "./cancellationApi";

const fingerprint = "a".repeat(64);
const orderReview = { number: "OCQA000001", branchId: 3, rawStatus: 0, orderStatus: 0, linkedPurchase: "", processed: "", hasReceivedLines: false, fingerprint, canCancel: true, reason: null };
const cashReview = { number: "27", branchId: 300, rawStatus: 0, fingerprint, canCancel: true, reason: null,
  affectedDocuments: [{ source: "Ventas · empresa principal", count: 2 }, { source: "Ventas · empresa secundaria", count: 0 }] };
const cases = [
  { kind: "purchaseOrders" as CancellationKind, endpoint: "/api/purchasing/orders/OCQA000001", review: orderReview },
  { kind: "cashReconciliation" as CancellationKind, endpoint: "/api/cash-reconciliations/27", review: cashReview },
];

describe("anulación protegida de documentos", () => {
  let mock: MockAdapter;
  beforeEach(() => {
    mock = new MockAdapter(api, { onNoMatch: "throwException" });
    mock.onGet("/api/users/csrf").reply(200, { token: "synthetic-csrf" });
  });
  afterEach(() => mock.restore());

  it.each(cases)("consulta revisión de $kind sin escribir", async ({ kind, endpoint, review }) => {
    mock.onGet(`${endpoint}/review-state`).reply(200, review);
    await expect(getCancellationReview(kind, review.number)).resolves.toEqual(review);
    expect(mock.history.post).toHaveLength(0);
    expect(mock.history.put).toHaveLength(0);
    expect(mock.history.delete).toHaveLength(0);
  });

  it.each(cases)("envía versión y sucursal de $kind sin actor ni totales", async ({ kind, endpoint, review }) => {
    const command = { date: "2026-10-18", reason: "Corrección de prueba", expectedFingerprint: fingerprint, expectedBranchId: review.branchId };
    const result = { number: review.number, date: command.date, reason: command.reason, rawStatus: 1,
      reviewState: { ...review, rawStatus: 1, canCancel: false, reason: "Documento anulado." } };
    mock.onPost(`${endpoint}/cancel`, command).reply(200, result);
    await expect(cancelOperationalDocument(kind, review.number, command)).resolves.toEqual(result);
    expect(mock.history.post).toHaveLength(1);
    const body = JSON.parse(mock.history.post[0].data as string);
    expect(body).toEqual(command);
    expect(Object.keys(body).sort()).toEqual(["date", "expectedBranchId", "expectedFingerprint", "reason"]);
  });

  it.each(cases)("conflicto de $kind no reintenta automáticamente", async ({ kind, endpoint, review }) => {
    const command = { date: "2026-10-18", reason: "Motivo que debe conservarse", expectedFingerprint: fingerprint, expectedBranchId: review.branchId };
    mock.onPost(`${endpoint}/cancel`).reply(409, { status: 409, code: "StaleReview", detail: "El documento cambió." });
    await expect(cancelOperationalDocument(kind, review.number, command)).rejects.toMatchObject({ status: 409, message: "El documento cambió." });
    expect(mock.history.post).toHaveLength(1);
    expect(mock.history.get.filter((request) => request.url?.endsWith("/review-state"))).toHaveLength(0);
    const updated = { ...review, fingerprint: "b".repeat(64) };
    mock.onGet(`${endpoint}/review-state`).reply(200, updated);
    await expect(getCancellationReview(kind, review.number)).resolves.toEqual(updated);
    expect(mock.history.post).toHaveLength(1);
    expect(command.reason).toBe("Motivo que debe conservarse");
  });

  it.each(cases)("rechaza huella inválida de $kind", async ({ kind, endpoint, review }) => {
    mock.onGet(`${endpoint}/review-state`).reply(200, { ...review, fingerprint: "invalid" });
    await expect(getCancellationReview(kind, review.number)).rejects.toMatchObject({ name: "ErrorContratoApi" });
    expect(mock.history.post).toHaveLength(0);
  });

  it.each(cases)("respuesta incompleta de $kind no es éxito", async ({ kind, endpoint, review }) => {
    mock.onPost(`${endpoint}/cancel`).reply(200, { number: review.number, rawStatus: 1 });
    await expect(cancelOperationalDocument(kind, review.number, { date: "2026-10-18", reason: "Prueba incompleta", expectedFingerprint: fingerprint, expectedBranchId: review.branchId }))
      .rejects.toMatchObject({ name: "ErrorContratoApi" });
    expect(mock.history.post).toHaveLength(1);
  });

  it("conserva estado desconocido y sucursal ausente", async () => {
    mock.onGet("/api/purchasing/orders/OCQA000001/review-state").reply(200, { ...orderReview, branchId: null, rawStatus: 7, canCancel: false, reason: "Estado no permitido." });
    await expect(getCancellationReview("purchaseOrders", orderReview.number)).resolves.toMatchObject({ branchId: null, rawStatus: 7, canCancel: false, reason: "Estado no permitido." });
  });

  it("codifica el identificador de la orden", async () => {
    mock.onGet("/api/purchasing/orders/OC%2F0001/review-state").reply(200, { ...orderReview, number: "OC/0001" });
    await expect(getCancellationReview("purchaseOrders", "OC/0001")).resolves.toMatchObject({ number: "OC/0001" });
  });

  it("cancela lectura anterior sin entregar su revisión", async () => {
    const controller = new AbortController();
    mock.onGet("/api/purchasing/orders/OCQA000001/review-state").reply(() => { controller.abort(); return [200, orderReview]; });
    await expect(getCancellationReview("purchaseOrders", orderReview.number, controller.signal)).rejects.toMatchObject({ code: "ERR_CANCELED" });
    expect(mock.history.post).toHaveLength(0);
  });
});
