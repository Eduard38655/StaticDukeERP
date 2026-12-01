import { z } from "zod";
import { solicitar } from "@/lib/http";

const int = z.number().int();
const num = z.number();

export const supplierSchema = z.object({ id: int, name: z.string(), rnc: z.string(), conditionId: int, expenseCode: int, isActive: z.boolean() });
export const productSchema = z.object({ id: int, name: z.string(), reference: z.string(), barcode: z.string(), stock: num, taxed: z.boolean(), baseUnitId: int });
export const unitSchema = z.object({
  productId: int, unitId: int, unitName: z.string(), factor: num, cost: num, purchasePrice: num, salePrice: num,
  productName: z.string(), taxed: z.boolean(), isActive: z.boolean(),
});
export const catalogSchema = z.object({ id: int, name: z.string() });
export const lineCalculationSchema = z.object({
  position: int, productId: int, unitId: int, description: z.string(), quantity: num, unitPrice: num, gross: num, discount: num,
  discountPercent: num, taxRate: num, tax: num, unitCost: num, factor: num, content: num, net: num,
});
export const totalsSchema = z.object({ subtotal: num, discount: num, tax: num, freight: num, total: num, taxed: num, exempt: num, cost: num });
const quoteSchema = z.object({ totals: totalsSchema, lines: z.array(lineCalculationSchema) });
const savedSchema = z.object({ number: z.string().min(1), totals: totalsSchema, lines: z.array(lineCalculationSchema) });
const storedOrderLineSchema = z.object({
  position: int, productId: int, unitId: int, description: z.string(), quantity: num, unitPrice: num, discount: num,
  tax: num, amount: num, factor: num, received: num,
});
export const editableOrderSchema = z.object({
  number: z.string(), date: z.string(), reference: z.string(), supplierId: int, supplierName: z.string(), taxMode: int,
  currencyId: int, comment: z.string(), freight: num, total: num, rawStatus: int, canEdit: z.boolean(), canReceive: z.boolean(),
  reason: z.string().nullable(), lines: z.array(storedOrderLineSchema),
});
export const returnableSchema = z.object({
  number: z.string(), date: z.string(), supplierId: int, supplierName: z.string(), ncf: z.string(), taxMode: int, credit: z.boolean(),
  currencyId: int, total: num, canReturn: z.boolean(), reason: z.string().nullable(),
  lines: z.array(z.object({
    productId: int, unitId: int, description: z.string(), purchased: num, returned: num, available: num, unitPrice: num,
    taxRate: num, unitCost: num, unique: z.boolean(),
  })),
});
const canceledSchema = z.object({ number: z.string(), date: z.string(), reason: z.string() });
const openingLineSchema = z.object({
  position: int, productId: int, unitId: int, description: z.string(), unitName: z.string(), quantity: num, previousQuantity: num,
  factor: num, previousFactor: num, cost: num,
});
export const editableOpeningSchema = z.object({
  number: z.string(), date: z.string(), warehouseId: int, reference: z.string(), rawStatus: int, processed: z.boolean(),
  canEdit: z.boolean(), canProcess: z.boolean(), reason: z.string().nullable(), lines: z.array(openingLineSchema),
});
const openingSavedSchema = z.object({ number: z.string().min(1), lines: z.array(openingLineSchema) });
const openingProcessedSchema = z.object({ number: z.string(), entries: int, exits: int });
export const cashSystemSchema = z.object({ cash: num, checks: num, transfers: num, credits: num, cards: num, sales: num, pendingDocuments: int });
const cashPreviewSchema = z.object({ date: z.string(), branchId: int, system: cashSystemSchema });
const cashClosedSchema = z.object({
  number: z.string().min(1), declared: z.object({ cash: num, dollarTotal: num, declared: num }), system: cashSystemSchema, difference: num,
});
export const billingPendingSchema = z.object({
  date: z.string(), branchId: int, system: cashSystemSchema,
  sources: z.array(z.object({ source: z.string(), documents: int, canceled: int, total: num })),
});
export const deliveryNoteSummarySchema = z.object({
  number: z.string(), date: z.string(), reference: z.string(), customerId: int, customerName: z.string(), invoiceNumber: z.string(),
  total: num, rawStatus: int, branchId: int.nullable(),
});
const deliveryPageSchema = z.object({ items: z.array(deliveryNoteSummarySchema), page: int, pageSize: int, totalItems: int, totalPages: int });
export const deliveryNoteSchema = z.object({
  header: deliveryNoteSummarySchema, deliveredBy: z.string(), comment: z.string(), warehouseId: int, sellerId: int, subtotal: num,
  discount: num, tax: num, shipName: z.string(), shipAddress: z.string(), shipSector: z.string(), shipPhone: z.string(),
  canceledAt: z.string().nullable(), cancellationReason: z.string(),
  lines: z.array(z.object({
    position: int, productId: int, description: z.string(), unitName: z.string(), quantity: num, unitPrice: num, discount: num, tax: num, amount: num,
  })),
});
export const deliverableInvoiceSchema = z.object({
  number: z.string(), date: z.string(), customerId: int, customerName: z.string(), sellerId: int, warehouseId: int, rawStatus: int, headerCount: int,
  lines: z.array(z.object({
    position: int, productId: int, unitId: int, description: z.string(), invoiced: num, pending: num, unitPrice: num,
    discountPercent: num, amount: num, tax: num, factor: num, unitCost: num, taxRate: num,
  })),
});
const deliverySavedSchema = z.object({ number: z.string().min(1), subtotal: num, tax: num, total: num });
const statisticsRowSchema = z.object({
  key: z.string(), label: z.string(), documents: int, quantity: num, sales: num, discount: num, tax: num, cost: num, margin: num,
});
export const statisticsSchema = z.object({ from: z.string(), to: z.string(), groupBy: z.string(), rows: z.array(statisticsRowSchema), totals: statisticsRowSchema });

export type Supplier = z.infer<typeof supplierSchema>;
export type Product = z.infer<typeof productSchema>;
export type ProductUnit = z.infer<typeof unitSchema>;
export type CatalogOption = z.infer<typeof catalogSchema>;
export type PurchaseTotals = z.infer<typeof totalsSchema>;
export type PurchaseQuote = z.infer<typeof quoteSchema>;
export type PurchaseSaved = z.infer<typeof savedSchema>;
export type EditableOrder = z.infer<typeof editableOrderSchema>;
export type ReturnablePurchase = z.infer<typeof returnableSchema>;
export type EditableOpening = z.infer<typeof editableOpeningSchema>;
export type CashSystemTotals = z.infer<typeof cashSystemSchema>;
export type CashClosed = z.infer<typeof cashClosedSchema>;
export type BillingPending = z.infer<typeof billingPendingSchema>;
export type DeliveryNoteSummary = z.infer<typeof deliveryNoteSummarySchema>;
export type DeliveryNote = z.infer<typeof deliveryNoteSchema>;
export type DeliverableInvoice = z.infer<typeof deliverableInvoiceSchema>;
export type SalesStatistics = z.infer<typeof statisticsSchema>;

export interface PurchaseLineInput { productId: number; unitId: number; quantity: number; unitPrice: number; discount: number }
export interface PurchaseOrderCommand {
  date: string; supplierId: number; reference: string; comment: string; taxMode: number; currencyId: number; freight: number; lines: PurchaseLineInput[];
}
export interface PurchaseCommand {
  date: string; supplierId: number; supplierInvoice: string; ncf: string; generateInformalNcf: boolean; credit: boolean; dueDate: string | null;
  warehouseId: number; taxMode: number; currencyId: number; exchangeRate: number; comment: string; orderNumber: string | null; freight: number;
  lines: PurchaseLineInput[];
}
export interface PurchaseReturnCommand { date: string; purchaseNumber: string; creditNoteNcf: string; note: string; lines: { productId: number; quantity: number }[] }
export interface CancelCommand { date: string; reason: string; cancellationTypeId?: number }
export interface OpeningCommand { date: string; warehouseId: number; reference: string; lines: { productId: number; unitId: number; quantity: number; cost: number }[] }
export interface CashCountCommand {
  date: string; shift: number; count2000: number; count1000: number; count500: number; count200: number; count100: number; count50: number;
  count25: number; count20: number; count10: number; count5: number; count1: number; openingCash: number; checks: number; cards: number;
  dollars: number; dollarRate: number; deposits: number; other: number;
}
export interface DeliveryNoteCommand {
  date: string; invoiceNumber: string; reference: string; deliveredBy: string; comment: string; shipName: string; shipAddress: string;
  shipSector: string; shipPhone: string; lines: { position: number; quantity: number }[];
}
export interface DeliveryNoteFilter { search?: string; from?: string; to?: string; rawStatus?: number; page?: number; pageSize?: number }
export interface StatisticsFilter { from: string; to: string; groupBy: string; search?: string; top?: number }

export type CancellableKind = "purchases" | "purchaseReturns" | "invoices" | "deliveryNotes" | "transfers";
export const cancellationUrls: Record<CancellableKind, (number: string) => string> = {
  purchases: (number) => `/api/purchasing/receipts/${encodeURIComponent(number)}/cancel`,
  purchaseReturns: (number) => `/api/purchasing/returns/${encodeURIComponent(number)}/cancel`,
  invoices: (number) => `/api/invoices/${encodeURIComponent(number)}/cancel`,
  deliveryNotes: (number) => `/api/delivery-notes/${encodeURIComponent(number)}/cancel`,
  transfers: (number) => `/api/inventory/transfers/${encodeURIComponent(number)}/cancel`,
};

const enc = encodeURIComponent;

export const searchSuppliers = (search: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/purchasing/lookups/suppliers", params: { search: search || undefined }, signal }, z.array(supplierSchema));
export const searchProducts = (search: string, warehouseId: number | undefined, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/purchasing/lookups/products", params: { search: search || undefined, warehouseId }, signal }, z.array(productSchema));
export const getProductUnits = (productId: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/purchasing/lookups/products/${productId}/units`, signal }, z.array(unitSchema));
export const getWarehouses = (signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/purchasing/lookups/warehouses", signal }, z.array(catalogSchema));
export const quotePurchase = (body: { taxMode: number; freight: number; lines: PurchaseLineInput[] }, signal?: AbortSignal) =>
  solicitar({ method: "POST", url: "/api/purchasing/quote", data: body, signal }, quoteSchema);
export const getEditableOrder = (number: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/purchasing/orders/${enc(number)}/editable`, signal }, editableOrderSchema);
export const createOrder = (command: PurchaseOrderCommand) => solicitar({ method: "POST", url: "/api/purchasing/orders", data: command }, savedSchema);
export const updateOrder = (number: string, command: PurchaseOrderCommand) =>
  solicitar({ method: "PUT", url: `/api/purchasing/orders/${enc(number)}`, data: command }, savedSchema);
export const createPurchase = (command: PurchaseCommand) => solicitar({ method: "POST", url: "/api/purchasing/receipts", data: command }, savedSchema);
export const getReturnable = (number: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/purchasing/receipts/${enc(number)}/returnable`, signal }, returnableSchema);
export const createPurchaseReturn = (command: PurchaseReturnCommand) =>
  solicitar({ method: "POST", url: "/api/purchasing/returns", data: command }, savedSchema);
export const cancelDocument = (kind: CancellableKind, number: string, command: CancelCommand) =>
  solicitar({ method: "POST", url: cancellationUrls[kind](number), data: command }, canceledSchema);
export const getEditableOpening = (number: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/inventory/opening-balances/${enc(number)}/editable`, signal }, editableOpeningSchema);
export const createOpening = (command: OpeningCommand) =>
  solicitar({ method: "POST", url: "/api/inventory/opening-balances", data: command }, openingSavedSchema);
export const updateOpening = (number: string, command: OpeningCommand) =>
  solicitar({ method: "PUT", url: `/api/inventory/opening-balances/${enc(number)}`, data: command }, openingSavedSchema);
export const processOpening = (number: string) =>
  solicitar({ method: "POST", url: `/api/inventory/opening-balances/${enc(number)}/process` }, openingProcessedSchema);
export const getCashPreview = (date: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/cash-reconciliations/preview", params: { date }, signal }, cashPreviewSchema);
export const createCashClosing = (command: CashCountCommand) =>
  solicitar({ method: "POST", url: "/api/cash-reconciliations", data: command }, cashClosedSchema);
export const getBillingPending = (date: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/billing-close/pending", params: { date }, signal }, billingPendingSchema);
export const getDeliveryNotes = (filter: DeliveryNoteFilter, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/delivery-notes", params: { pageSize: 20, ...filter }, signal }, deliveryPageSchema);
export const getDeliveryNote = (number: string, print = false, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/delivery-notes/${enc(number)}${print ? "/print" : ""}`, signal }, deliveryNoteSchema);
export const getDeliverableInvoice = (number: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/delivery-notes/invoices/${enc(number)}`, signal }, deliverableInvoiceSchema);
export const createDeliveryNote = (command: DeliveryNoteCommand) =>
  solicitar({ method: "POST", url: "/api/delivery-notes", data: command }, deliverySavedSchema);
export const getSalesStatistics = (filter: StatisticsFilter, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/sales-statistics", params: filter, signal }, statisticsSchema);
