import { z } from "zod";
import { solicitar } from "@/lib/http";
import type { CreateGeneralInvoiceInput, InvoicePaymentInput } from "@/modules/invoices/invoiceApi";

// ---------- Facturación (7): convertir cotización/pedido y modificar factura ----------

export type InvoiceSourceType = "cotizacion" | "pedido";

const documentLineSchema = z.object({
  productId: z.number().int(),
  description: z.string(),
  unit: z.string(),
  taxable: z.boolean(),
  stock: z.coerce.number(),
  quantity: z.coerce.number(),
  unitPrice: z.coerce.number(),
  discountPercent: z.coerce.number(),
});
export type InvoiceDocumentLine = z.infer<typeof documentLineSchema>;

export const invoiceSourceSchema = z.object({
  type: z.enum(["cotizacion", "pedido"]),
  number: z.string(),
  date: z.string(),
  customerId: z.number().int(),
  customerName: z.string(),
  salespersonId: z.number().int(),
  invoiceKind: z.number().int(),
  comment: z.string(),
  total: z.coerce.number(),
  isInvoiceable: z.boolean(),
  reason: z.string().nullable(),
  lines: z.array(documentLineSchema),
});
export type InvoiceSource = z.infer<typeof invoiceSourceSchema>;

export const editableInvoiceSchema = z.object({
  number: z.string(),
  date: z.string(),
  customerId: z.number().int(),
  customerName: z.string(),
  rnc: z.string(),
  ncf: z.string(),
  ncfType: z.string(),
  invoiceKind: z.number().int(),
  salespersonId: z.number().int(),
  dueDate: z.string().nullable(),
  comment: z.string(),
  total: z.coerce.number(),
  customerTaxExempt: z.boolean(),
  availableCredit: z.coerce.number(),
  isEditable: z.boolean(),
  reasons: z.array(z.string()),
  lines: z.array(documentLineSchema),
});
export type EditableInvoice = z.infer<typeof editableInvoiceSchema>;

const invoiceSavedSchema = z.object({
  detailsPending: z.boolean().default(false),
  ownerAssignmentPending: z.boolean().default(false),
  number: z.string(),
  ncf: z.string(),
  ncfDueDate: z.string().nullable(),
  total: z.coerce.number(),
  creditAmount: z.coerce.number(),
  paidAmount: z.coerce.number(),
});

export interface ModifyInvoiceInput {
  originalTotal: number;
  salespersonId: number;
  dueDate: string | null;
  comment: string;
  payments: InvoicePaymentInput[];
  lines: CreateGeneralInvoiceInput["lines"];
}

export const getInvoiceSource = (type: InvoiceSourceType, number: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/invoices/sources/${type}/${encodeURIComponent(number)}`, signal }, invoiceSourceSchema);

export const convertToInvoice = (sourceType: InvoiceSourceType, sourceNumber: string, invoice: CreateGeneralInvoiceInput) =>
  solicitar({ method: "POST", url: "/api/invoices/conversions", data: { sourceType, sourceNumber, invoice } }, invoiceSavedSchema);

export const getEditableInvoice = (number: string, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/invoices/${encodeURIComponent(number)}/editable`, signal }, editableInvoiceSchema);

export const modifyInvoice = (number: string, data: ModifyInvoiceInput) =>
  solicitar({ method: "PUT", url: `/api/invoices/${encodeURIComponent(number)}`, data }, invoiceSavedSchema);

// ---------- Listas de precios y precios especiales ----------

const paged = <T extends z.ZodTypeAny>(item: T) => z.object({
  items: z.array(item), page: z.number().int(), pageSize: z.number().int(), totalItems: z.number().int(), totalPages: z.number().int(),
});

export const priceListSummarySchema = z.object({
  number: z.number().int(), date: z.string(), description: z.string(), isCanceled: z.boolean(), products: z.number().int(),
});
export const priceListDetailSchema = z.object({
  number: z.number().int(), date: z.string(), description: z.string(), isCanceled: z.boolean(),
  lines: z.array(z.object({
    productId: z.number().int(), unitId: z.number().int(), price: z.coerce.number(), order: z.number().int(),
    productDescription: z.string(), unitDescription: z.string(),
  })),
});
export const unitPricesSchema = z.object({
  productId: z.number().int(), productDescription: z.string(), unitId: z.number().int(), unitDescription: z.string(), isBaseUnit: z.boolean(),
  cashPrice: z.coerce.number(), creditPrice: z.coerce.number(), special1: z.coerce.number(), special2: z.coerce.number(),
  special3: z.coerce.number(), special4: z.coerce.number(),
});
export const priceResolutionSchema = z.object({
  productId: z.number().int(), unitId: z.number().int(), customerPriceLevel: z.number().int(), cashPrice: z.coerce.number(),
  creditPrice: z.coerce.number(), special1: z.coerce.number(), special2: z.coerce.number(), special3: z.coerce.number(),
  special4: z.coerce.number(), listPrice: z.coerce.number().nullable(), suggestedPrice: z.coerce.number(), rule: z.string(),
});
const numberSchema = z.object({ number: z.number().int() });

export type PriceListSummary = z.infer<typeof priceListSummarySchema>;
export type PriceListDetail = z.infer<typeof priceListDetailSchema>;
export type UnitPrices = z.infer<typeof unitPricesSchema>;
export type PriceResolution = z.infer<typeof priceResolutionSchema>;
export interface SavePriceListInput { date: string; description: string; lines: { productId: number; unitId: number; price: number }[] }
export interface SpecialPriceChangeInput {
  productId: number; unitId: number; special1: number; special2: number; special3: number; special4: number;
  previousSpecial1: number; previousSpecial2: number; previousSpecial3: number; previousSpecial4: number;
}

export const getPriceLists = (search: string, includeCanceled: boolean, page: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/price-lists", params: { search, includeCanceled, page, pageSize: 20 }, signal }, paged(priceListSummarySchema));
export const getPriceList = (number: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/price-lists/${number}`, signal }, priceListDetailSchema);
export const createPriceList = (data: SavePriceListInput) => solicitar({ method: "POST", url: "/api/price-lists", data }, numberSchema);
export const updatePriceList = (number: number, data: SavePriceListInput) => solicitar({ method: "PUT", url: `/api/price-lists/${number}`, data }, numberSchema);
export const cancelPriceList = (number: number) => solicitar({ method: "POST", url: `/api/price-lists/${number}/cancel` }, numberSchema);
export const getUnitPrices = (search: string, onlySpecial: boolean, page: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/price-lists/unit-prices", params: { search, onlySpecial, page, pageSize: 20 }, signal }, paged(unitPricesSchema));
export const updateUnitPrices = (changes: SpecialPriceChangeInput[]) =>
  solicitar({ method: "PUT", url: "/api/price-lists/unit-prices", data: changes }, z.object({ updated: z.number().int() }));
export const resolvePrice = (params: { customerId: number; productId: number; unitId: number; invoiceKind: number; listNumber?: number }) =>
  solicitar({ method: "GET", url: "/api/price-lists/resolve", params }, priceResolutionSchema);

// ---------- ProFormas ----------

export const proformaSummarySchema = z.object({
  number: z.number().int(), date: z.string(), reference: z.string(), customerId: z.number().int(), customerName: z.string(),
  sellerName: z.string(), total: z.coerce.number(), isCanceled: z.boolean(), invoiceNumber: z.string(),
});
const proformaLineSchema = z.object({
  order: z.number().int(), conceptId: z.number().int(), description: z.string(), quantity: z.coerce.number(), price: z.coerce.number(),
  discountPercent: z.coerce.number(), discount: z.coerce.number(), amount: z.coerce.number(), itbis: z.coerce.number(), taxable: z.boolean(),
});
export const proformaDetailSchema = z.object({
  number: z.number().int(), date: z.string(), dueDate: z.string(), reference: z.string(), customerId: z.number().int(), customerName: z.string(),
  customerTaxId: z.string(), customerAddress: z.string(), sellerId: z.number().int(), sellerName: z.string(), notes: z.string(),
  currency: z.number().int(), rate: z.coerce.number(), taxed: z.coerce.number(), exempt: z.coerce.number(), discount: z.coerce.number(),
  itbis: z.coerce.number(), total: z.coerce.number(), isCanceled: z.boolean(), cancellationReason: z.string(), invoiceNumber: z.string(),
  registeredAt: z.string(), isEditable: z.boolean(), lines: z.array(proformaLineSchema),
});
export const proformaConceptSchema = z.object({ id: z.number().int(), name: z.string(), taxable: z.boolean() });

export type ProformaSummary = z.infer<typeof proformaSummarySchema>;
export type ProformaDetail = z.infer<typeof proformaDetailSchema>;
export type ProformaConcept = z.infer<typeof proformaConceptSchema>;
export interface ProformaLineInput { conceptId: number; description: string; quantity: number; price: number; discountPercent: number; taxable: boolean }
export interface SaveProformaInput {
  date: string; dueDate: string | null; customerId: number; sellerId: number | null; reference: string; notes: string; lines: ProformaLineInput[];
}

export const getProformas = (search: string, page: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/proformas", params: { search, page, pageSize: 20 }, signal }, paged(proformaSummarySchema));
export const getProforma = (number: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/proformas/${number}`, signal }, proformaDetailSchema);
export const getProformaForPrint = (number: number, signal?: AbortSignal) =>
  solicitar({ method: "GET", url: `/api/proformas/${number}/print`, signal }, proformaDetailSchema);
export const getProformaConcepts = (signal?: AbortSignal) =>
  solicitar({ method: "GET", url: "/api/proformas/concepts", signal }, z.array(proformaConceptSchema));
export const createProforma = (data: SaveProformaInput) =>
  solicitar({ method: "POST", url: "/api/proformas", data }, z.object({ number: z.string() }));
export const updateProforma = (number: number, data: SaveProformaInput) =>
  solicitar({ method: "PUT", url: `/api/proformas/${number}`, data }, z.object({ number: z.string() }));
export const cancelProforma = (number: number, data: { date: string; reason: string; cancellationTypeId: number }) =>
  solicitar({ method: "POST", url: `/api/proformas/${number}/cancel`, data }, z.object({ number: z.string(), date: z.string(), reason: z.string() }));

// ---------- Comisiones ----------

const commissionLineSchema = z.object({
  collectionNumber: z.string(), collectionDate: z.string(), customerName: z.string(), invoiceNumber: z.string(), invoiceDate: z.string(),
  days: z.number().int(), amount: z.coerce.number(), amountWithoutItbis: z.coerce.number(), rate: z.coerce.number(), commission: z.coerce.number(),
});
export const commissionReportSchema = z.object({
  from: z.string(), to: z.string(), basis: z.string(), rates: z.array(z.coerce.number()),
  sellers: z.array(z.object({
    sellerId: z.number().int(), sellerName: z.string(), days0To30: z.coerce.number(), days31To45: z.coerce.number(),
    days46To60: z.coerce.number(), days61To90: z.coerce.number(), over90: z.coerce.number(), total: z.coerce.number(),
    commission: z.coerce.number(), returnedChecks: z.coerce.number(), collections: z.number().int(), lines: z.array(commissionLineSchema),
  })),
  total: z.coerce.number(), totalWithoutItbis: z.coerce.number(), commission: z.coerce.number(), truncated: z.boolean(),
});
export type CommissionReport = z.infer<typeof commissionReportSchema>;
export interface CommissionFilters { from: string; to: string; sellerId: number | null; basis: "gross" | "net"; rates: number[] }

export const getCommissions = (filters: CommissionFilters, signal?: AbortSignal) =>
  solicitar({
    method: "GET", url: "/api/commissions", signal,
    params: { from: filters.from, to: filters.to, sellerId: filters.sellerId ?? undefined, basis: filters.basis, rates: filters.rates },
    paramsSerializer: { indexes: null },
  }, commissionReportSchema);
