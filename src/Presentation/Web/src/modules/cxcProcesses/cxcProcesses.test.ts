import { describe, expect, it } from "vitest";
import type { Sesion } from "@/Views/usuarios/tipos";
import { actionCodes, canVisit, routeAccess } from "@/modules/security/access";
import { buildCommand, initialState } from "./cxcForm";
import { cxcDocumentDetailSchema, cxcPendingInvoiceSchema, cxcPreviewSchema } from "./cxcProcessesApi";
import {
  accountingError, amountInWords, applicationError, collectionNet, collectionTotals, distribute, parseAmount, paymentTotal,
} from "./cxcProcessLogic";

const line = (amount: number, extra: Partial<Parameters<typeof collectionNet>[0]> = {}) =>
  ({ invoiceNumber: "B1", amount, discount: 0, charge: 0, isrRetention: 0, itbisRetention: 0, ...extra });

const invoice = (number: string, date: string, balance: number, futureCheck = 0) => cxcPendingInvoiceSchema.parse({
  number, date, dueDate: null, reference: "", ncf: "", recordType: 2, currency: 1, sellerId: 1, total: balance, itbis: 0,
  exempt: 0, balance, futureCheck,
});

describe("cobros CxC", () => {
  it("calcula el neto como el detalle legacy (monnet)", () => {
    expect(collectionNet(line(5500, { isrRetention: 93.22, itbisRetention: 839 }))).toBe(4567.78);
    const totals = collectionTotals([line(100, { discount: 10 }), line(50, { charge: 5 })]);
    expect(totals).toEqual({ applied: 150, discount: 10, charge: 5, isr: 0, itbis: 0, net: 145 });
  });

  it("impide aplicar más que el balance o retenciones mayores al monto", () => {
    expect(applicationError(line(101), 100)).toMatch(/balance/);
    expect(applicationError(line(10, { discount: 8, isrRetention: 3 }), 100)).toMatch(/retenciones/);
    expect(applicationError(line(10.001), 100)).toMatch(/decimales/);
    expect(applicationError(line(0), 100)).toMatch(/mayor que cero/);
    expect(applicationError(line(100), 100)).toBeUndefined();
  });

  it("distribuye un pago a las facturas más antiguas sin pasar su balance", () => {
    const invoices = [invoice("B2", "2026-02-01", 100), invoice("B1", "2026-01-01", 60, 20)];
    expect(distribute(130, invoices)).toEqual({ B1: 60, B2: 70 });
    expect(distribute(130, invoices, true)).toEqual({ B1: 40, B2: 90 });
    expect(paymentTotal({ cash: 10.1, check: 0.2, card: 0, transfer: 0 })).toBe(10.3);
    expect(parseAmount("1,250.50")).toBe(1250.5);
    expect(parseAmount("abc")).toBeNaN();
  });
});

describe("codificación y montos en letras", () => {
  it("valida la codificación igual que la API", () => {
    expect(accountingError([], 10)).toBeUndefined();
    const ok = [{ account: "111.03.01", debit: 10, credit: 0, order: 1, description: "" }, { account: "42.01", debit: 0, credit: 10, order: 2, description: "" }];
    expect(accountingError(ok, 10)).toBeUndefined();
    expect(accountingError(ok, 11)).toMatch(/total/);
    expect(accountingError([{ ...ok[0], credit: 10 }], 10)).toMatch(/débito o un crédito/);
  });

  it("escribe la suma como LetNumero", () => {
    expect(amountInWords(7920.51)).toBe("SIETE MIL NOVECIENTOS VEINTE CON 51/100");
    expect(amountInWords(1_021_100)).toBe("UN MILLON VEINTIUN MIL CIEN CON 00/100");
    expect(amountInWords(25)).toBe("VEINTICINCO CON 00/100");
    expect(amountInWords(0.5)).toBe("CERO CON 50/100");
  });
});

describe("contratos y permisos", () => {
  it("valida el detalle y la vista previa de la API", () => {
    expect(cxcPreviewSchema.parse({ subtotal: 1, discount: 0, charge: 0, itbis: 0, exempt: 0, taxed: 0, isrRetention: 0,
      itbisRetention: 0, total: 1, accountingType: "NC", accounting: [], warnings: [] }).total).toBe(1);
    expect(() => cxcDocumentDetailSchema.parse({ number: "D1" })).toThrow();
  });

  const session = (code: number, rights: Partial<Record<"create" | "cancel" | "print", boolean>> = {}): Sesion => ({
    employeeCode: 5, username: "cajero", displayName: "Cajero", mustChangePassword: false, expiresAt: "2099-01-01T00:00:00Z",
    permissions: [{ code, description: "CxC", consult: true, create: false, modify: false, cancel: false, print: false, ...rights }],
  });

  it("usa el código de proceso para crear y la consulta para ver o imprimir", () => {
    expect(routeAccess("/cuentas-x-cobrar/recibos-ingresos/nuevo")).toEqual({ codes: [46], capability: "create" });
    expect(routeAccess("/cuentas-x-cobrar/recibos-ingresos/D000000001")).toEqual({ codes: [60, 46], capability: "consult" });
    expect(routeAccess("/cuentas-x-cobrar/notas-debito-credito/C1/imprimir")).toEqual({ codes: [61, 47], capability: "print" });
    expect(routeAccess("/cuentas-x-cobrar/cobros-adelantado/aplicar")).toEqual({ codes: [106], capability: "create" });
    expect(canVisit(session(60), "/cuentas-x-cobrar/recibos-ingresos")).toBe(true);
    expect(canVisit(session(60), "/cuentas-x-cobrar/recibos-ingresos/nuevo")).toBe(false);
    expect(canVisit(session(46, { create: true }), "/cuentas-x-cobrar/recibos-ingresos/nuevo")).toBe(true);
    expect(canVisit(session(59), "/cuentas-x-cobrar")).toBe(true);
    expect(canVisit(session(59), "/cuentas-x-cobrar/recibos-ingresos")).toBe(false);
    expect(canVisit(session(62, { print: false }), "/cuentas-x-cobrar/otros-ingresos/G1/imprimir")).toBe(false);
    expect(actionCodes("/cuentas-x-cobrar/cheques-futuros", "create")).toEqual([104]);
    expect(actionCodes("/cuentas-x-cobrar/cheques-futuros", "consult")).toEqual([109]);
  });
});

describe("comando enviado a la API", () => {
  it("envía sólo las facturas con monto y deja los totales al servidor", () => {
    const state = { ...initialState(), customerId: "35", cash: "1,000.00",
      applications: { B1: { amount: "600", discount: "", charge: "", isr: "", itbis: "" }, B2: { amount: "", discount: "", charge: "", isr: "", itbis: "" } } };
    const command = buildCommand("recibos-ingresos", state, null) as { customerId: number; payment: { cash: number }; applications: unknown[] };
    expect(command.customerId).toBe(35);
    expect(command.payment.cash).toBe(1000);
    expect(command.applications).toEqual([{ invoiceNumber: "B1", amount: 600, discount: 0, charge: 0, isrRetention: 0, itbisRetention: 0 }]);
    expect(command).not.toHaveProperty("total");
  });

  it("la vista previa usa la codificación propuesta y el grabado la editada", () => {
    const state = { ...initialState(), customerId: "1", concept: "Ajuste", applications: { B1: { amount: "10", discount: "", charge: "", isr: "", itbis: "" } } };
    expect((buildCommand("notas-debito-credito", state, null) as { accounting: unknown }).accounting).toBeNull();
    const edited = buildCommand("notas-debito-credito", state, [{ account: " 42.01 ", debit: "10", credit: "" }, { account: "", debit: "", credit: "" }]) as { accounting: unknown[] };
    expect(edited.accounting).toEqual([{ account: "42.01", debit: 10, credit: 0, order: 1, description: "" }]);
  });
});
