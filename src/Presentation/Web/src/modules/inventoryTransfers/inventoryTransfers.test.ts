import { describe, expect, it } from "vitest";
import { routeAccess } from "@/modules/security/access";
import { cancellationUrls } from "@/modules/inventoryProcesses/processApi";
import { invReports } from "@/modules/invReports/invReportCatalog";
import { buildTransferCommand, draftTotal, lineAmount, receptionLabel, stockWarnings, type TransferDraft, type TransferDraftLine } from "./transferLogic";
import { transferSchema } from "./transfersApi";
import { inventoryTransferMenuItems } from "./menu";

const line = (patch: Partial<TransferDraftLine> = {}): TransferDraftLine => ({
  productId: 415, unitId: 3, description: "FILTRO", unitName: "CAJA", factor: 12, unitCost: 10.499, stock: 30, quantityText: "2.5", ...patch,
});
const draft = (patch: Partial<TransferDraft> = {}): TransferDraft => ({
  date: "2026-11-05", originId: "1", destinationId: "2", note: " Reposición ", lines: [line()], ...patch,
});

describe("transferencias entre almacenes", () => {
  it("arma el comando con cantidades de dos decimales y nota recortada", () => {
    const built = buildTransferCommand(draft());
    expect(built).toEqual({ command: { date: "2026-11-05", originId: 1, destinationId: 2, note: "Reposición", lines: [{ productId: 415, unitId: 3, quantity: 2.5 }] } });
  });

  it("rechaza mismo almacén, repetidos, cantidades inválidas y borradores vacíos", () => {
    expect(buildTransferCommand(draft({ destinationId: "1" }))).toEqual({ error: "El almacén de destino debe ser distinto del de origen." });
    expect("error" in buildTransferCommand(draft({ lines: [line(), line({ quantityText: "1" })] }))).toBe(true);
    expect("error" in buildTransferCommand(draft({ lines: [line({ quantityText: "1.234" })] }))).toBe(true);
    expect("error" in buildTransferCommand(draft({ lines: [line({ quantityText: "0" })] }))).toBe(true);
    expect("error" in buildTransferCommand(draft({ lines: [] }))).toBe(true);
    expect("error" in buildTransferCommand(draft({ originId: "" }))).toBe(true);
  });

  it("estima importes con el costo redondeado como la API", () => {
    expect(lineAmount(line())).toBe(26.25);
    expect(draftTotal([line(), line({ productId: 500, unitCost: 1, quantityText: "3" })])).toBe(29.25);
    expect(lineAmount(line({ quantityText: "x" }))).toBe(0);
  });

  it("advierte (sin bloquear) cuando la cantidad en unidades base supera la existencia del origen", () => {
    expect(stockWarnings([line()])).toHaveLength(0);
    expect(stockWarnings([line({ quantityText: "3" })])).toHaveLength(1);
  });

  it("valida el contrato del detalle y las etiquetas de recepción", () => {
    const parsed = transferSchema.parse({
      header: { number: "A000000001", date: "2026-11-05T00:00:00", originId: 1, originName: "PRINCIPAL", destinationId: 2, destinationName: "SUCURSAL", note: "", total: 26.25, rawStatus: 0, receptionStatus: 0, branchId: 1 },
      userId: 7, userName: "USUARIO", canceledAt: null, cancellationReason: "",
      lines: [{ position: 1, productId: 415, description: "FILTRO", unitId: 3, unitName: "CAJA", quantity: 2.5, unitCost: 10.5, factor: 12, amount: 26.25 }],
    });
    expect(parsed.lines[0].amount).toBe(26.25);
    expect(receptionLabel(0)).toBe("Pendiente de recepción");
    expect(receptionLabel(1)).toBe("Recibida");
  });

  it("protege rutas con los códigos de ajustes y anula contra la API de transferencias", () => {
    expect(routeAccess("/inventario/transferencias").codes).toEqual([9, 34]);
    expect(routeAccess("/inventario/transferencias/imprimir").codes).toEqual([34, 9]);
    expect(cancellationUrls.transfers("A000000001")).toBe("/api/inventory/transfers/A000000001/cancel");
    expect(inventoryTransferMenuItems[0].route).toBe("/inventario/transferencias");
  });

  it("publica los reportes de conduces INVREPCONDUCES001-004 en el selector de ventas", () => {
    const report = invReports.find((item) => item.key === "deliveryNotes")!;
    expect(report.endpoint).toBe("delivery-notes");
    expect(report.formats.map((format) => format.frx)).toEqual(["INVREPCONDUCES001", "INVREPCONDUCES002", "INVREPCONDUCES003", "INVREPCONDUCES004"]);
    expect(routeAccess("/inventario/reportes").codes).toContain(36);
  });
});
