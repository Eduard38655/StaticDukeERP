import { z } from "zod";
import { solicitar } from "@/lib/http";
import { catalogSchema, productSchema, unitSchema } from "@/modules/inventoryProcesses/processApi";

const int = z.number().int();
const num = z.number();

export const transferSummarySchema = z.object({
  number: z.string(), date: z.string(), originId: int, originName: z.string(), destinationId: int, destinationName: z.string(),
  note: z.string(), total: num, rawStatus: int, receptionStatus: int, branchId: int.nullable(),
});
export const transferLineSchema = z.object({
  position: int, productId: int, description: z.string(), unitId: int, unitName: z.string(), quantity: num, unitCost: num,
  factor: num, amount: num,
});
export const transferSchema = z.object({
  header: transferSummarySchema, userId: int, userName: z.string(), canceledAt: z.string().nullable(),
  cancellationReason: z.string(), lines: z.array(transferLineSchema),
});
const pageSchema = z.object({
  items: z.array(transferSummarySchema), page: int, pageSize: int, totalItems: int, totalPages: int,
});
const savedSchema = z.object({
  number: z.string().min(1), total: num,
  lines: z.array(z.object({
    position: int, productId: int, unitId: int, description: z.string(), quantity: num, unitCost: num, factor: num, amount: num,
  })),
});

export type TransferSummary = z.infer<typeof transferSummarySchema>;
export type Transfer = z.infer<typeof transferSchema>;
export type TransferPage = z.infer<typeof pageSchema>;
export type TransferSaved = z.infer<typeof savedSchema>;
export interface TransferFilter { search?: string; from?: string; to?: string; rawStatus?: number; page?: number; pageSize?: number }
export interface TransferCommand {
  date: string; originId: number; destinationId: number; note: string;
  lines: { productId: number; unitId: number; quantity: number }[];
}

const base = "/api/inventory/transfers";

export const getTransfers = (filter: TransferFilter, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: base, params: filter, signal }, pageSchema);
export const getTransfer = (number: string, print = false, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${base}/${encodeURIComponent(number)}${print ? "/print" : ""}`, signal }, transferSchema);
export const createTransfer = (command: TransferCommand) => solicitar({ method: "POST", url: base, data: command }, savedSchema);
export const getTransferWarehouses = (signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `${base}/lookups/warehouses`, signal }, z.array(catalogSchema));

/** Búsquedas propias (autorizadas con 9) con la misma forma que los lookups de compras que usa ProductPicker. */
export const transferLookups = {
  searchProducts: (search: string, warehouseId: number | undefined, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/lookups/products`, params: { search: search || undefined, warehouseId }, signal }, z.array(productSchema)),
  getProductUnits: (productId: number, signal?: AbortSignal) =>
    solicitar({ method: "GET", url: `${base}/lookups/products/${productId}/units`, signal }, z.array(unitSchema)),
};
