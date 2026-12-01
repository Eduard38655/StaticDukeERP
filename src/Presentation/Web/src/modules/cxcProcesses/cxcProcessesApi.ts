import { z } from "zod";
import { solicitar } from "@/lib/http";
import {
  getCxcAdvances, getCxcCollections, getCxcFutureChecks, getCxcInvoiceRecords, getCxcNotes, getCxcOtherIncome,
  getCxcReturnedChecks,
} from "@/modules/cxcReports/cxcReportsApi";
import type { CxcSlug } from "@/modules/security/routes/cxc";

const amount = z.number().finite();
const date = z.string();
const option = z.object({ code: z.string(), description: z.string() });

export const cxcProcessCatalogsSchema = z.object({
  banks: z.array(option),
  bankAccounts: z.array(z.object({
    code: z.number().int(), number: z.string(), bankName: z.string(), ledgerAccount: z.string(), currency: z.number().int(),
  })),
  invoiceNcfTypes: z.array(option),
  incomeTypes: z.array(option),
  currencies: z.array(option),
  sellers: z.array(option),
});

export const cxcPendingInvoiceSchema = z.object({
  number: z.string(), date, dueDate: date.nullable(), reference: z.string(), ncf: z.string(), recordType: z.number().int(),
  currency: z.number().int(), sellerId: z.number().int(), total: amount, itbis: amount, exempt: amount, balance: amount,
  futureCheck: amount,
});

export const cxcOpenAdvanceSchema = z.object({
  number: z.string(), date, reference: z.string(), concept: z.string(), currency: z.number().int(), total: amount, balance: amount,
});

export const cxcAccountingLineSchema = z.object({
  account: z.string(), debit: amount, credit: amount, order: z.number().int(), description: z.string(),
});

export const cxcPreviewSchema = z.object({
  subtotal: amount, discount: amount, charge: amount, itbis: amount, exempt: amount, taxed: amount, isrRetention: amount,
  itbisRetention: amount, total: amount, accountingType: z.string(), accounting: z.array(cxcAccountingLineSchema),
  warnings: z.array(z.string()),
});

export const cxcProcessResultSchema = z.object({ kind: z.string(), number: z.string(), ncf: z.string(), total: amount });

export const cxcDocumentDetailSchema = z.object({
  kind: z.string(), number: z.string(), date, dueDate: date.nullable(), depositDate: date.nullable(), time: z.string(),
  customerId: z.number().int(), customerName: z.string(), customerRnc: z.string(), customerAddress: z.string(),
  customerPhone: z.string(), sellerName: z.string(), userName: z.string(), reference: z.string(), ncf: z.string(),
  modifiedNcf: z.string(), concept: z.string(), note: z.string(), type: z.number().int(), typeDescription: z.string(),
  currencyAbbreviation: z.string(), currencyName: z.string(), rate: amount, subtotal: amount, discount: amount, charge: amount,
  taxed: amount, exempt: amount, itbis: amount, isrRetention: amount, itbisRetention: amount, total: amount, balance: amount,
  cash: amount, check: amount, card: amount, transfer: amount, checkNumber: z.string(), bankName: z.string(),
  accountName: z.string(), customerBalanceAfter: amount.nullable(), customerBalanceBefore: amount.nullable(),
  accountingEntry: z.string(), status: z.string(), cancelled: z.boolean(), cancelDate: date.nullable(), cancelReason: z.string(),
  lines: z.array(z.object({
    document: z.string(), date: date.nullable(), description: z.string(), quantity: amount, price: amount, amount,
    discount: amount, charge: amount, isrRetention: amount, itbisRetention: amount, itbis: amount, net: amount, balance: amount,
  })),
  accountingLines: z.array(cxcAccountingLineSchema),
});

export type CxcProcessCatalogs = z.infer<typeof cxcProcessCatalogsSchema>;
export type CxcPendingInvoice = z.infer<typeof cxcPendingInvoiceSchema>;
export type CxcOpenAdvance = z.infer<typeof cxcOpenAdvanceSchema>;
export type CxcAccountingLine = z.infer<typeof cxcAccountingLineSchema>;
export type CxcPreview = z.infer<typeof cxcPreviewSchema>;
export type CxcProcessResult = z.infer<typeof cxcProcessResultSchema>;
export type CxcDocumentDetail = z.infer<typeof cxcDocumentDetailSchema>;

/** Ruta web (español) → segmento de la API. */
export const cxcApiKind: Record<CxcSlug, string> = {
  "registros-facturas": "invoice-records",
  "recibos-ingresos": "collections",
  "notas-debito-credito": "notes",
  "otros-ingresos": "other-income",
  "cheques-devueltos": "returned-checks",
  "cheques-futuros": "future-checks",
  "cobros-adelantado": "advances",
};

const base = "/api/cxc/processes";

export const getCxcProcessCatalogs = (signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${base}/catalogs`, signal }, cxcProcessCatalogsSchema);

export const getCxcPendingInvoices = (customerId: number, currency: number | null, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${base}/customers/${customerId}/pending-invoices`,
    params: currency ? { currency } : undefined, signal }, z.array(cxcPendingInvoiceSchema));

export const getCxcOpenAdvances = (customerId: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${base}/customers/${customerId}/advances`, signal }, z.array(cxcOpenAdvanceSchema));

export const previewCxcDocument = (slug: CxcSlug, body: unknown, signal?: AbortSignal) =>
  solicitar({ method: "POST", url: `${base}/${cxcApiKind[slug]}/preview`, data: body, signal }, cxcPreviewSchema);

export const createCxcDocument = (slug: CxcSlug, body: unknown) =>
  solicitar({ method: "POST", url: `${base}/${cxcApiKind[slug]}`, data: body }, cxcProcessResultSchema);

export const applyCxcAdvances = (body: unknown) =>
  solicitar({ method: "POST", url: `${base}/advances/applications`, data: body }, cxcProcessResultSchema);

export const getCxcDocument = (slug: CxcSlug, number: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${base}/${cxcApiKind[slug]}/${encodeURIComponent(number)}`, signal }, cxcDocumentDetailSchema);

export const cancelCxcDocument = (slug: CxcSlug, number: string, body: { date: string; reason: string }) =>
  solicitar({ method: "POST", url: `${base}/${cxcApiKind[slug]}/${encodeURIComponent(number)}/cancel`, data: body },
    cxcProcessResultSchema);

/** Fila común de las consultas 59–63, 109 y 110 (reutilizan los endpoints de reportes CxC). */
export interface CxcListRow {
  document: string;
  date: string;
  name: string;
  detail: string;
  total: number;
  balance: number | null;
  cancelled: boolean;
  status: string;
}

export interface CxcListFilter {
  from: string;
  to: string;
  customerId: string;
  status: "all" | "active" | "cancelled";
  noteType: "credit" | "debit";
}

/** Consulta de cada proceso sobre el reporte equivalente, con sólo los documentos del proceso. */
export async function listCxcDocuments(slug: CxcSlug, filter: CxcListFilter, signal?: AbortSignal): Promise<CxcListRow[]> {
  const common: Record<string, string> = { from: filter.from, to: filter.to };
  if (filter.customerId) common.customerId = filter.customerId;
  const keep = (cancelled: boolean) => filter.status === "all" || (filter.status === "cancelled") === cancelled;
  switch (slug) {
    case "registros-facturas": {
      const report = await getCxcInvoiceRecords({ ...common, includeCxcRecords: "true", includeSales: "false",
        includeReturnedChecks: "false", status: filter.status }, signal);
      return report.lines.filter((line) => keep(line.cancelled)).map((line) => ({
        document: line.document, date: line.date, name: line.customerName, detail: [line.reference, line.ncf].filter(Boolean).join(" · "),
        total: line.total, balance: line.balance, cancelled: line.cancelled, status: line.cancelled ? "Anulado" : status(line.balance, line.total),
      }));
    }
    case "recibos-ingresos": {
      const report = await getCxcCollections({ ...common, status: filter.status }, signal);
      return report.lines.filter((line) => keep(line.cancelled)).map((line) => ({
        document: line.document, date: line.date, name: line.customerName, detail: [line.reference, line.paymentMethod].filter(Boolean).join(" · "),
        total: line.net, balance: null, cancelled: line.cancelled, status: line.cancelled ? "Anulado" : "Activo",
      }));
    }
    case "notas-debito-credito": {
      const report = await getCxcNotes({ ...common, noteType: filter.noteType, status: filter.status }, signal);
      return report.lines.filter((line) => keep(line.cancelled)).map((line) => ({
        document: line.document, date: line.date, name: line.customerName, detail: [line.invoiceNumber, line.ncf, line.concept].filter(Boolean).join(" · "),
        total: line.total, balance: null, cancelled: line.cancelled, status: line.cancelled ? "Anulado" : "Activo",
      }));
    }
    case "otros-ingresos": {
      const report = await getCxcOtherIncome({ from: filter.from, to: filter.to, status: filter.status }, signal);
      return report.lines.filter((line) => keep(line.cancelled)).map((line) => ({
        document: line.document, date: line.date, name: line.name, detail: [line.reference, line.concept].filter(Boolean).join(" · "),
        total: line.total, balance: null, cancelled: line.cancelled, status: line.cancelled ? "Anulado" : "Activo",
      }));
    }
    case "cheques-devueltos": {
      const report = await getCxcReturnedChecks({ ...common, status: filter.status }, signal);
      return report.lines.filter((line) => keep(line.cancelled)).map((line) => ({
        document: line.document, date: line.date, name: line.customerName, detail: [line.checkNumber, line.bankName].filter(Boolean).join(" · "),
        total: line.total, balance: line.balance, cancelled: line.cancelled, status: line.cancelled ? "Anulado" : status(line.balance, line.total),
      }));
    }
    case "cheques-futuros": {
      const report = await getCxcFutureChecks({ ...common, status: filter.status }, signal);
      return report.lines.filter((line) => keep(line.cancelled)).map((line) => ({
        document: line.document, date: line.date, name: line.customerName, detail: [line.checkNumber, line.bankName].filter(Boolean).join(" · "),
        total: line.total, balance: null, cancelled: line.cancelled,
        status: line.cancelled ? "Anulado" : line.cashedBy ? `Cobrado (${line.cashedBy})` : "Pendiente",
      }));
    }
    case "cobros-adelantado": {
      const report = await getCxcAdvances({ ...common, status: filter.status }, signal);
      return report.lines.filter((line) => keep(line.cancelled)).map((line) => ({
        document: line.document, date: line.date, name: line.name, detail: [line.reference, line.concept].filter(Boolean).join(" · "),
        total: line.total, balance: line.balance, cancelled: line.cancelled, status: line.cancelled ? "Anulado" : status(line.balance, line.total),
      }));
    }
  }
}

function status(balance: number, total: number) {
  if (balance === 0) return "Saldado";
  return balance === total ? "Pendiente" : "Abonado";
}
