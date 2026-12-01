import { z } from "zod";
import { solicitar } from "@/lib/http";

export const documentKinds = ["purchaseOrders", "purchases", "purchaseReturns", "openingInventory", "cashReconciliation"] as const;
export type DocumentKind = typeof documentKinds[number];

export const documentEndpoints: Record<DocumentKind, string> = {
  purchaseOrders: "/api/purchasing/orders",
  purchases: "/api/purchasing/receipts",
  purchaseReturns: "/api/purchasing/returns",
  openingInventory: "/api/inventory/opening-balances",
  cashReconciliation: "/api/cash-reconciliations",
};

const summarySchema = z.object({
  number: z.string(), date: z.string(), reference: z.string().nullable(), partyName: z.string().nullable(),
  total: z.number().nullable(), rawStatus: z.number().int(), branchId: z.number().int().nullable(), warehouseId: z.number().int().nullable(), currencyId: z.number().int().nullable(),
});
const lineSchema = z.object({
  position: z.number().int(), productId: z.number().int().nullable(), description: z.string(), unitName: z.string().nullable(),
  quantity: z.number().nullable(), unitPrice: z.number().nullable(), discount: z.number().nullable(), tax: z.number().nullable(),
  amount: z.number().nullable(), previousQuantity: z.number().nullable(), reference: z.string().nullable(),
  conversionFactor: z.number().nullable(), previousConversionFactor: z.number().nullable(),
  date: z.string().nullable(), rawStatus: z.number().int().nullable(),
});
const detailSchema = z.object({
  header: summarySchema,
  fields: z.array(z.object({ key: z.string(), label: z.string(), value: z.string().nullable() })),
  lines: z.array(lineSchema), readOnlyReason: z.string(),
});
const pageSchema = z.object({
  items: z.array(summarySchema), page: z.number().int(), pageSize: z.number().int(),
  totalItems: z.number().int(), totalPages: z.number().int(),
});

export type DocumentSummary = z.infer<typeof summarySchema>;
export type DocumentDetail = z.infer<typeof detailSchema>;
export type DocumentLine = z.infer<typeof lineSchema>;
export type DocumentPage = z.infer<typeof pageSchema>;
export interface DocumentFilter { search?: string; from?: string; to?: string; rawStatus?: number; page?: number; pageSize?: number }

export function getDocumentHistory(kind: DocumentKind, filter: DocumentFilter, signal?: AbortSignal) {
  return solicitar({ method: "GET", url: documentEndpoints[kind], params: { ...filter, pageSize: 20 }, signal }, pageSchema);
}

export function getHistoryDocument(kind: DocumentKind, number: string, signal?: AbortSignal) {
  return solicitar({ method: "GET", url: `${documentEndpoints[kind]}/${encodeURIComponent(number)}`, signal }, detailSchema);
}
