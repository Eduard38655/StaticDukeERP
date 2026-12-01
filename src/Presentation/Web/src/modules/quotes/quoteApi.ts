import { z } from "zod";
import { solicitar } from "@/lib/http";

const quoteLineSchema = z.object({
  order: z.coerce.number(),
  productId: z.coerce.number(),
  description: z.string(),
  unitId: z.coerce.number(),
  unit: z.string(),
  quantity: z.coerce.number(),
  unitPrice: z.coerce.number(),
  discountPercent: z.coerce.number(),
  discount: z.coerce.number(),
  tax: z.coerce.number(),
  amount: z.coerce.number(),
});

export const quoteStatusSchema = z.enum(["Activa", "Anulada", "Facturada"]);

export const quoteSchema = z.object({
  number: z.string(),
  date: z.string(),
  dueDate: z.string(),
  reference: z.string(),
  customerId: z.coerce.number(),
  customerName: z.string(),
  customerTaxId: z.string(),
  customerAddress: z.string(),
  customerPhone: z.string(),
  conditionId: z.coerce.number(),
  conditionName: z.string(),
  salespersonId: z.coerce.number(),
  salespersonName: z.string(),
  comment: z.string(),
  subtotal: z.coerce.number(),
  discount: z.coerce.number(),
  tax: z.coerce.number(),
  total: z.coerce.number(),
  status: quoteStatusSchema,
  invoiceNumber: z.string(),
  isEditable: z.boolean(),
  lines: z.array(quoteLineSchema),
});

const quoteSummarySchema = z.object({
  number: z.string(),
  date: z.string(),
  reference: z.string(),
  customerId: z.coerce.number(),
  customerName: z.string(),
  total: z.coerce.number(),
  status: quoteStatusSchema,
  isEditable: z.boolean(),
});

const pagedQuoteSchema = z.object({
  items: z.array(quoteSummarySchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});

const quoteFormatSchema = z.object({
  id: z.coerce.number(),
  name: z.string(),
  report: z.string(),
});

const nextNumberSchema = z.object({ number: z.string() });

export type Quote = z.infer<typeof quoteSchema>;
export type QuoteLine = z.infer<typeof quoteLineSchema>;
export type QuoteStatus = z.infer<typeof quoteStatusSchema>;
export type QuoteSummary = z.infer<typeof quoteSummarySchema>;
export type PagedQuote = z.infer<typeof pagedQuoteSchema>;
export type QuoteFormat = z.infer<typeof quoteFormatSchema>;

export interface SaveQuoteInput {
  date: string | null;
  reference: string;
  customerId: number;
  customerName: string;
  conditionId: number;
  comment: string;
  lines: Array<{
    productId: number;
    quantity: number;
    unitPrice: number;
    discountPercent: number;
  }>;
}

export function createQuote(data: SaveQuoteInput): Promise<Quote> {
  return solicitar({ method: "POST", url: "/api/quotes", data }, quoteSchema);
}

export function updateQuote(number: string, data: SaveQuoteInput): Promise<Quote> {
  return solicitar({ method: "PUT", url: `/api/quotes/${encodeURIComponent(number)}`, data }, quoteSchema);
}

export function cancelQuote(number: string, reason: string): Promise<Quote> {
  return solicitar(
    { method: "POST", url: `/api/quotes/${encodeURIComponent(number)}/cancel`, data: { reason } },
    quoteSchema,
  );
}

export function getQuote(number: string, signal?: AbortSignal): Promise<Quote> {
  return solicitar({ method: "GET", url: `/api/quotes/${encodeURIComponent(number)}`, signal }, quoteSchema);
}

export function getQuotes(
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PagedQuote> {
  return solicitar(
    { method: "GET", url: "/api/quotes", params: { search, page, pageSize }, signal },
    pagedQuoteSchema,
  );
}

export async function getNextQuoteNumber(signal?: AbortSignal): Promise<string> {
  const response = await solicitar({ method: "GET", url: "/api/quotes/next-number", signal }, nextNumberSchema);
  return response.number;
}

export function getQuoteFormats(signal?: AbortSignal): Promise<QuoteFormat[]> {
  return solicitar({ method: "GET", url: "/api/quotes/formats", signal }, z.array(quoteFormatSchema));
}

export function getQuoteForPrint(number: string, signal?: AbortSignal) {
  return solicitar({ method: "GET", url: `/api/quotes/${encodeURIComponent(number)}/print`, signal }, quoteSchema);
}
