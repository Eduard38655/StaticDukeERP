import { z } from "zod";
import { solicitar } from "@/lib/http";

export interface SalesReturnLineInput {
  order: number;
  quantity: number;
}

export interface SalesReturnAccountingLineInput {
  account: string;
  debit: number;
  credit: number;
  order: number;
}

export interface CreateSalesReturnInput {
  invoiceNumber: string;
  date: string;
  comment: string;
  returnTax: boolean;
  refundMethod: "cash" | "voucher" | "credit";
  lines: SalesReturnLineInput[];
  accountingLines: SalesReturnAccountingLineInput[];
}

const invoiceSummarySchema = z.object({
  number: z.string(),
  date: z.string(),
  ncf: z.string(),
  clientName: z.string(),
  clientTaxId: z.string(),
  invoiceKind: z.coerce.number(),
  total: z.coerce.number(),
  returnedTotal: z.coerce.number(),
});

const invoiceLineSchema = z.object({
  order: z.coerce.number(),
  productId: z.coerce.number(),
  unitId: z.coerce.number(),
  description: z.string(),
  unit: z.string(),
  soldQuantity: z.coerce.number(),
  returnedQuantity: z.coerce.number(),
  availableQuantity: z.coerce.number(),
  unitPrice: z.coerce.number(),
  discount: z.coerce.number(),
  tax: z.coerce.number(),
  taxRate: z.coerce.number(),
});

const invoiceSchema = invoiceSummarySchema.extend({
  clientAddress: z.string(),
  clientId: z.coerce.number(),
  salespersonId: z.coerce.number(),
  balance: z.coerce.number(),
  branch: z.coerce.number(),
  warehouse: z.coerce.number(),
  currency: z.coerce.number(),
  exchangeRate: z.coerce.number(),
  lines: z.array(invoiceLineSchema),
});

const createdSchema = z.object({
  number: z.string(),
  invoiceNumber: z.string(),
  ncf: z.string(),
  subtotal: z.coerce.number(),
  tax: z.coerce.number(),
  total: z.coerce.number(),
  refundMethod: z.string(),
});

const returnSummarySchema = z.object({
  isCanceled: z.boolean(),
  cancellationDate: z.string().nullable(),
  cancellationReason: z.string(),
  number: z.string(),
  date: z.string(),
  invoiceNumber: z.string(),
  ncf: z.string(),
  clientName: z.string(),
  total: z.coerce.number(),
  tax: z.coerce.number(),
  invoiceKind: z.coerce.number(),
});

const printLineSchema = z.object({
  description: z.string(),
  unit: z.string(),
  quantity: z.coerce.number(),
  unitPrice: z.coerce.number(),
  tax: z.coerce.number(),
  amount: z.coerce.number(),
});

const printSchema = z.object({
  isCanceled: z.boolean(),
  cancellationDate: z.string().nullable(),
  cancellationReason: z.string(),
  number: z.string(),
  date: z.string(),
  ncf: z.string(),
  invoiceNumber: z.string(),
  invoiceNcf: z.string(),
  clientName: z.string(),
  clientTaxId: z.string(),
  clientAddress: z.string(),
  comment: z.string(),
  invoiceKind: z.coerce.number(),
  subtotal: z.coerce.number(),
  tax: z.coerce.number(),
  total: z.coerce.number(),
  cashAmount: z.coerce.number(),
  voucherAmount: z.coerce.number(),
  creditAmount: z.coerce.number(),
  lines: z.array(printLineSchema),
});

const pagedSchema = <T extends z.ZodTypeAny>(itemSchema: T) => z.object({
  items: z.array(itemSchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});

const accountsSchema = z.array(z.object({
  codigo: z.string(),
  descripcion: z.string(),
  tipo: z.coerce.number(),
  naturaleza: z.coerce.number(),
  grupo: z.coerce.number(),
  nivel: z.coerce.number(),
}));

export type SalesReturnInvoiceSummary = z.infer<typeof invoiceSummarySchema>;
export type SalesReturnInvoice = z.infer<typeof invoiceSchema>;
export type SalesReturnCreated = z.infer<typeof createdSchema>;
export type SalesReturnSummary = z.infer<typeof returnSummarySchema>;
export type SalesReturnPrint = z.infer<typeof printSchema>;
export type AccountingAccount = z.infer<typeof accountsSchema>[number];
export type Paged<T> = { items: T[]; page: number; pageSize: number; totalItems: number; totalPages: number };

export function getSalesReturnInvoices(search: string, page = 1, pageSize = 10, signal?: AbortSignal): Promise<Paged<SalesReturnInvoiceSummary>> {
  return solicitar({ method: "GET", url: "/api/sales-returns/invoices", params: { search, page, pageSize }, signal }, pagedSchema(invoiceSummarySchema));
}

export function getSalesReturnInvoice(number: string, signal?: AbortSignal): Promise<SalesReturnInvoice> {
  return solicitar({ method: "GET", url: `/api/sales-returns/invoices/${encodeURIComponent(number)}`, signal }, invoiceSchema);
}

export function createSalesReturn(data: CreateSalesReturnInput): Promise<SalesReturnCreated> {
  return solicitar({ method: "POST", url: "/api/sales-returns", data }, createdSchema);
}

const canceledSchema = z.object({
  number: z.string(),
  invoiceNumber: z.string(),
  date: z.string(),
  reason: z.string(),
});

export function cancelSalesReturn(number: string, data: { date: string; reason: string }) {
  return solicitar({ method: "POST", url: `/api/sales-returns/${encodeURIComponent(number)}/cancel`, data }, canceledSchema);
}

export function getSalesReturns(search: string, page = 1, pageSize = 20, signal?: AbortSignal): Promise<Paged<SalesReturnSummary>> {
  return solicitar({ method: "GET", url: "/api/sales-returns", params: { search, page, pageSize }, signal }, pagedSchema(returnSummarySchema));
}

export function getSalesReturnForPrint(number: string, signal?: AbortSignal): Promise<SalesReturnPrint> {
  return solicitar({ method: "GET", url: `/api/sales-returns/${encodeURIComponent(number)}/print`, signal }, printSchema);
}

export function getAccountingAccounts(signal?: AbortSignal): Promise<AccountingAccount[]> {
  return solicitar({ method: "GET", url: "/api/accounting/accounts", signal }, accountsSchema);
}
