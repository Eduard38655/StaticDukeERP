import { describe, expect, it } from "vitest";
import { routeAccess } from "@/modules/security/access";
import { commissionReportSchema, editableInvoiceSchema, invoiceSourceSchema, proformaDetailSchema } from "./facturacionApi";
import {
  commissionRates, documentLinesToDraft, hasScale, invoicePageMode, priceListError, proformaLine, proformaLineError,
  proformaTotals, receiptFromNcfType, validRange,
} from "./facturacionLogic";

describe("modo de la pantalla de facturación", () => {
  it("reconoce conversión y modificación y descarta valores inválidos", () => {
    expect(invoicePageMode(new URLSearchParams("origen=cotizacion&numero=C000000010"))).toEqual({ kind: "convert", type: "cotizacion", number: "C000000010" });
    expect(invoicePageMode(new URLSearchParams("origen=pedido&numero=P1"))).toEqual({ kind: "convert", type: "pedido", number: "P1" });
    expect(invoicePageMode(new URLSearchParams("modificar=A000000005&origen=pedido&numero=P1"))).toEqual({ kind: "modify", number: "A000000005" });
    expect(invoicePageMode(new URLSearchParams("origen=conduce&numero=1"))).toEqual({ kind: "create" });
    expect(invoicePageMode(new URLSearchParams("modificar=1;DROP"))).toEqual({ kind: "create" });
    expect(receiptFromNcfType("")).toBe("none");
    expect(receiptFromNcfType("31")).toBe("31");
  });

  it("convierte las líneas del documento en borrador sin duplicar productos", () => {
    const line = { productId: 1, description: "Aceite", unit: "UND", taxable: true, stock: 5, quantity: 1, unitPrice: 395, discountPercent: 0 };
    const draft = documentLinesToDraft([line, { ...line, quantity: 2 }, { ...line, productId: 2 }]);
    expect(draft).toHaveLength(2);
    expect(draft[0]).toMatchObject({ productId: 1, quantity: 3, unitPrice: 395 });
  });

  it("valida los contratos de origen y de factura editable", () => {
    const line = { productId: 1, description: "A", unit: "U", taxable: true, stock: 1, quantity: 1, unitPrice: 10, discountPercent: 0 };
    expect(invoiceSourceSchema.parse({ type: "pedido", number: "P1", date: "2026-11-05T00:00:00", customerId: 1, customerName: "C",
      salespersonId: 2, invoiceKind: 0, comment: "", total: 10, isInvoiceable: false, reason: "El pedido P1 ya fue facturado (A1).", lines: [line] }).isInvoiceable).toBe(false);
    expect(editableInvoiceSchema.safeParse({ number: "A1", date: "2026-11-05", customerId: 1, customerName: "C", rnc: "", ncf: "", ncfType: "",
      invoiceKind: 0, salespersonId: 2, dueDate: null, comment: "", total: 10, customerTaxExempt: false, availableCredit: 0,
      isEditable: true, reasons: [], lines: [line] }).success).toBe(true);
  });
});

describe("proformas", () => {
  it("calcula igual que el servidor: importe menos descuento e ITBIS sumado", () => {
    expect(proformaLine({ conceptId: 3, description: "S", quantity: 2, price: 100, discountPercent: 10, taxable: true }))
      .toEqual({ gross: 200, discount: 20, amount: 180, itbis: 32.4, total: 212.4 });
    expect(proformaTotals([
      { conceptId: 3, description: "S", quantity: 2, price: 100, discountPercent: 10, taxable: true },
      { conceptId: 1, description: "V", quantity: 1, price: 50, discountPercent: 0, taxable: false },
    ])).toEqual({ taxed: 180, exempt: 50, discount: 20, itbis: 32.4, total: 262.4 });
  });

  it("rechaza líneas sin concepto, descripción o con decimales no representables", () => {
    const valid = { conceptId: 1, description: "Venta", quantity: 1, price: 10, discountPercent: 0, taxable: false };
    expect(proformaLineError(valid)).toBeNull();
    expect(proformaLineError({ ...valid, conceptId: 0 })).not.toBeNull();
    expect(proformaLineError({ ...valid, description: " " })).not.toBeNull();
    expect(proformaLineError({ ...valid, quantity: 0.125 })).not.toBeNull();
    expect(hasScale(0.12)).toBe(true);
  });

  it("acepta el contrato de detalle", () => {
    expect(proformaDetailSchema.safeParse({ number: 1, date: "2026-11-05", dueDate: "2026-12-05", reference: "", customerId: 1, customerName: "C",
      customerTaxId: "", customerAddress: "", sellerId: 1, sellerName: "V", notes: "", currency: 1, rate: 1, taxed: 0, exempt: 10,
      discount: 0, itbis: 0, total: 10, isCanceled: false, cancellationReason: "", invoiceNumber: "", registeredAt: "2026-11-05T08:00:00",
      isEditable: true, lines: [] }).success).toBe(true);
  });
});

describe("comisiones y listas", () => {
  it("interpreta porcentajes únicos o por tramo", () => {
    expect(commissionRates(true, "2.5", [])).toEqual([2.5]);
    expect(commissionRates(false, "", ["5", "4", "3", "2", "1"])).toEqual([5, 4, 3, 2, 1]);
    expect(commissionRates(false, "", ["5", "4"])).toBeNull();
    expect(commissionRates(true, "101", [])).toBeNull();
    expect(validRange("2026-01-01", "2026-01-31")).toBe(true);
    expect(validRange("2026-02-01", "2026-01-31")).toBe(false);
    expect(validRange("2024-01-01", "2026-01-31")).toBe(false);
    expect(commissionReportSchema.safeParse({ from: "2026-01-01", to: "2026-01-31", basis: "gross", rates: [0, 0, 0, 0, 0], sellers: [],
      total: 0, totalWithoutItbis: 0, commission: 0, truncated: false }).success).toBe(true);
  });

  it("valida la lista de precios antes de enviarla", () => {
    const line = { productId: 1, unitId: 1, price: 10, productDescription: "P", unitDescription: "U" };
    expect(priceListError("Mayoristas", [line])).toBeNull();
    expect(priceListError("", [line])).not.toBeNull();
    expect(priceListError("Lista", [line, line])).not.toBeNull();
    expect(priceListError("Lista", [{ ...line, price: 1.005 }])).not.toBeNull();
  });

  it("protege las rutas con los permisos legacy elegidos", () => {
    expect(routeAccess("/ventas/listas-precios").codes).toEqual([1, 704]);
    expect(routeAccess("/ventas/proformas").codes).toEqual([59, 45, 51]);
    expect(routeAccess("/ventas/comisiones").codes).toEqual([53, 60]);
  });
});
