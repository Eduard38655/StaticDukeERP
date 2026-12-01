import { z } from "zod";
import { solicitar } from "@/lib/http";

const choice = z.object({ id: z.number(), name: z.string() });
const optionsSchema = z.object({
  types: z.array(choice.extend({ direction: z.number() })),
  warehouses: z.array(choice),
  cancellationEnabled: z.boolean(),
});
const productSchema = choice.extend({ reference: z.string(), barcode: z.string(), stock: z.number() });
const unitSchema = choice.extend({ abbreviation: z.string(), factor: z.number(), cost: z.number() });
export const summarySchema = z.object({
  number: z.string(), date: z.string(), typeId: z.number(), typeName: z.string(), direction: z.number(),
  warehouseId: z.number(), warehouseName: z.string(), branch: z.number(), comment: z.string(), reference: z.string(),
  total: z.number(), isCanceled: z.boolean(), cancellationDate: z.string().nullable(), cancellationReason: z.string(),
});
const lineSchema = z.object({
  order: z.number(), productId: z.number(), unitId: z.number(), description: z.string(), unit: z.string(),
  quantity: z.number(), unitPrice: z.number(), amount: z.number(), factor: z.number(),
});
const documentSchema = z.object({ header: summarySchema, lines: z.array(lineSchema) });
const pageSchema = z.object({ items: z.array(summarySchema), page: z.number(), pageSize: z.number(), totalItems: z.number(), totalPages: z.number() });

export type AdjustmentOptions = z.infer<typeof optionsSchema>;
export type AdjustmentProduct = z.infer<typeof productSchema>;
export type AdjustmentUnit = z.infer<typeof unitSchema>;
export type AdjustmentSummary = z.infer<typeof summarySchema>;
export type AdjustmentDocument = z.infer<typeof documentSchema>;
export type AdjustmentPage = z.infer<typeof pageSchema>;
export interface AdjustmentLineInput { productId: number; unitId: number; quantity: number; unitPrice: number }
export interface CreateAdjustment {
  date: string; typeId: number; warehouseId: number; comment: string; reference: string; lines: AdjustmentLineInput[];
}
export interface AdjustmentFilter {
  search?: string; from?: string; to?: string; typeId?: number; warehouseId?: number; isCanceled?: boolean; page?: number;
}

const base = "/api/inventory/adjustments";
export const getAdjustmentOptions = (signal?: AbortSignal) => solicitar({ method: "GET", url: `${base}/options`, signal }, optionsSchema);
export const getAdjustmentProducts = (search: string, warehouseId: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${base}/products`, params: { search, warehouseId }, signal }, z.array(productSchema));
export const getAdjustmentUnits = (id: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${base}/products/${id}/units`, signal }, z.array(unitSchema));
export const getAdjustments = (filter: AdjustmentFilter, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: base, params: { ...filter, pageSize: 20 }, signal }, pageSchema);
export const getAdjustment = (number: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${base}/${encodeURIComponent(number)}`, signal }, documentSchema);
export const createAdjustment = (command: CreateAdjustment) =>
  solicitar({ method: "POST", url: base, data: command }, z.object({ number: z.string(), total: z.number() }));
export const cancelAdjustment = (number: string, command: { date: string; reason: string }) =>
  solicitar({ method: "POST", url: `${base}/${encodeURIComponent(number)}/cancel`, data: command }, z.object({ number: z.string(), date: z.string(), reason: z.string() }));

export const getAdjustmentForPrint = (number: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${base}/${encodeURIComponent(number)}/print`, signal }, documentSchema);
