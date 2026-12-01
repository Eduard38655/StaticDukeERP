import { afterEach, beforeEach, describe, expect, it } from "vitest";
import MockAdapter from "axios-mock-adapter";
import { api } from "@/lib/http";
import { getOpeningReferenceReview, updateOpeningReference } from "./openingReferenceApi";

const fingerprint = "a".repeat(64);
const review = { number: "0000000021", reference: "Original", fingerprint, canEdit: true, reason: null };
const endpoint = "/api/inventory/opening-balances/0000000021";
describe("referencia de inventario inicial", () => {
  let mock: MockAdapter;
  beforeEach(() => { mock = new MockAdapter(api, { onNoMatch: "throwException" }); mock.onGet("/api/users/csrf").reply(200, { token: "qa-csrf" }); });
  afterEach(() => mock.restore());
  it("lee revisión sin escribir", async () => {
    mock.onGet(`${endpoint}/reference-review`).reply(200, review);
    await expect(getOpeningReferenceReview(review.number)).resolves.toEqual(review);
    expect(mock.history.put).toHaveLength(0);
  });
  it("envía solo referencia y huella; sin actor, cantidades ni ámbito", async () => {
    const command = { reference: "A&B <QA>", expectedFingerprint: fingerprint };
    mock.onPut(`${endpoint}/reference`).reply(200, { ...review, reference: command.reference });
    await expect(updateOpeningReference(review.number, command)).resolves.toMatchObject({ reference: command.reference });
    expect(JSON.parse(mock.history.put[0].data as string)).toEqual(command);
    expect(mock.history.put).toHaveLength(1);
  });
  it("permite vaciar referencia", async () => {
    mock.onPut(`${endpoint}/reference`).reply(200, { ...review, reference: "" });
    await expect(updateOpeningReference(review.number, { reference: "", expectedFingerprint: fingerprint })).resolves.toMatchObject({ reference: "" });
  });
  it("conflicto no reenvía ni solicita revisión automáticamente", async () => {
    mock.onPut(`${endpoint}/reference`).reply(409, { status: 409, detail: "El inventario cambió." });
    await expect(updateOpeningReference(review.number, { reference: "Borrador", expectedFingerprint: fingerprint })).rejects.toMatchObject({ status: 409 });
    expect(mock.history.put).toHaveLength(1);
    expect(mock.history.get.filter((request) => request.url?.endsWith("reference-review"))).toHaveLength(0);
  });
  it("rechaza contrato incompleto sin interpretar éxito", async () => {
    mock.onPut(`${endpoint}/reference`).reply(200, { number: review.number });
    await expect(updateOpeningReference(review.number, { reference: "QA", expectedFingerprint: fingerprint })).rejects.toMatchObject({ name: "ErrorContratoApi" });
  });
  it("rechaza una revisión sin huella válida", async () => {
    mock.onGet(`${endpoint}/reference-review`).reply(200, { ...review, fingerprint: "bad" });
    await expect(getOpeningReferenceReview(review.number)).rejects.toMatchObject({ name: "ErrorContratoApi" });
  });
  it("codifica número y conserva estado no editable sin inventarlo", async () => {
    mock.onGet("/api/inventory/opening-balances/IN%2F21/reference-review").reply(200, { ...review, number: "IN/21", canEdit: false, reason: "Procesado." });
    await expect(getOpeningReferenceReview("IN/21")).resolves.toMatchObject({ canEdit: false, reason: "Procesado." });
  });
});
