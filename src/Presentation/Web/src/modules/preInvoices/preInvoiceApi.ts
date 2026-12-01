import { z } from "zod";
import { solicitar } from "@/lib/http";

const preInvoiceLineSchema = z.object({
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

export const preInvoiceSchema = z.object({
  number: z.coerce.number(),
  vehicleId: z.coerce.number(),
  date: z.string(),
  clientId: z.coerce.number(),
  clientName: z.string(),
  plate: z.string(),
  vehicleDescription: z.string(),
  serviceBay: z.string(),
  currentMileage: z.coerce.number(),
  nextChangeMileage: z.coerce.number(),
  nextChangeDate: z.string().nullable(),
  /** Códigos legacy de «Cambios cada» / «Tiempo»; 0 si lo guardado no corresponde a la lista. */
  changeIntervalCode: z.coerce.number(),
  changeTimeCode: z.coerce.number(),
  comment: z.string(),
  subtotal: z.coerce.number(),
  discount: z.coerce.number(),
  tax: z.coerce.number(),
  total: z.coerce.number(),
  printSticker: z.boolean(),
  isEditable: z.boolean(),
  canInvoice: z.boolean(),
  status: z.enum(["open", "closed", "invoiced", "canceled"]),
  invoiceNumber: z.string(),
  employeeIds: z.array(z.coerce.number()),
  lines: z.array(preInvoiceLineSchema),
});

export interface CreatePreInvoiceInput {
  vehicleId: number;
  /** KMS / MILLAS. */
  currentMileage: number;
  /** Código de «Cambios cada» (ver modules/vehicles/oilChangeSchedule). */
  changeIntervalCode: number;
  /** Código de «Tiempo». */
  changeTimeCode: number;
  /** Próxima fecha elegida manualmente; si se omite, el backend la calcula según el código de tiempo. */
  nextChangeDate?: string | null;
  serviceBay: string;
  employeeIds: number[];
  comment: string;
  printSticker: boolean;
  lines: Array<{
    productId: number;
    quantity: number;
    unitPrice: number;
    discountPercent: number;
  }>;
}

export type PreInvoice = z.infer<typeof preInvoiceSchema>;

const preInvoiceSummarySchema = z.object({
  number: z.coerce.number(),
  date: z.string(),
  plate: z.string(),
  vehicleDescription: z.string().default(""),
  clientName: z.string(),
  total: z.coerce.number(),
  isEditable: z.boolean(),
  canInvoice: z.boolean(),
  status: z.enum(["open", "closed", "invoiced", "canceled"]),
  invoiceNumber: z.string(),
});

const pagedPreInvoiceSchema = z.object({
  items: z.array(preInvoiceSummarySchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});

export type PreInvoiceSummary = z.infer<typeof preInvoiceSummarySchema>;
export type PagedPreInvoice = z.infer<typeof pagedPreInvoiceSchema>;

const preInvoiceEmployeeSchema = z.object({ code: z.coerce.number(), name: z.string() });
const pagedPreInvoiceEmployeeSchema = pagedPreInvoiceSchema.extend({ items: z.array(preInvoiceEmployeeSchema) });
export type PreInvoiceEmployee = z.infer<typeof preInvoiceEmployeeSchema>;

export function getPreInvoiceEmployees(page: number, signal?: AbortSignal) {
  return solicitar(
    { method: "GET", url: "/api/pre-invoices/employees", params: { page, pageSize: 100 }, signal },
    pagedPreInvoiceEmployeeSchema,
  );
}

export function createPreInvoice(data: CreatePreInvoiceInput): Promise<PreInvoice> {
  return solicitar({ method: "POST", url: "/api/pre-invoices/web", data }, preInvoiceSchema);
}

export function getPreInvoice(number: number): Promise<PreInvoice> {
  return solicitar({ method: "GET", url: `/api/pre-invoices/${number}` }, preInvoiceSchema);
}

export function updatePreInvoice(number: number, data: CreatePreInvoiceInput): Promise<PreInvoice> {
  return solicitar({ method: "PUT", url: `/api/pre-invoices/${number}`, data }, preInvoiceSchema);
}

/** `onlyOpen`: solo abiertas (sin cerradas ni anuladas); las facturadas nunca se listan. */
export function getPreInvoices(
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
  { onlyOpen = false }: { onlyOpen?: boolean } = {},
): Promise<PagedPreInvoice> {
  return solicitar(
    { method: "GET", url: "/api/pre-invoices", params: { search, page, pageSize, ...(onlyOpen ? { onlyOpen: true } : {}) }, signal },
    pagedPreInvoiceSchema,
  );
}

export const PRE_INVOICE_STATUS_LABELS = {
  open: "Abierta", closed: "Cerrada", invoiced: "Facturada", canceled: "Anulada",
} as const;

export function closePreInvoice(number: number): Promise<PreInvoice> {
  return solicitar({ method: "POST", url: `/api/pre-invoices/${number}/close` }, preInvoiceSchema);
}

// Historial de facturas (F5): por placa, cliente o modelo/año.
const preInvoiceHistorySummarySchema = z.object({
  invoiceNumber: z.string(),
  date: z.string(),
  ncf: z.string(),
  clientId: z.coerce.number(),
  clientName: z.string(),
  plate: z.string(),
  vehicleDescription: z.string(),
  mileage: z.coerce.number(),
  total: z.coerce.number(),
});

const pagedPreInvoiceHistorySchema = pagedPreInvoiceSchema.extend({ items: z.array(preInvoiceHistorySummarySchema) });

const preInvoiceVehicleSheetSchema = z.object({
  vehicleId: z.coerce.number(),
  plate: z.string(),
  description: z.string(),
  modelId: z.coerce.number(),
  make: z.string(),
  model: z.string(),
  color: z.string(),
  year: z.coerce.number(),
  changeEvery: z.coerce.number(),
  changeMonths: z.coerce.number(),
  clientId: z.coerce.number(),
  clientName: z.string(),
  isActive: z.boolean(),
});

export const preInvoiceHistorySchema = z.object({
  invoiceNumber: z.string(),
  date: z.string(),
  ncf: z.string(),
  clientId: z.coerce.number(),
  clientName: z.string(),
  plate: z.string(),
  vehicleDescription: z.string(),
  mileage: z.coerce.number(),
  nextChangeDate: z.string().nullable(),
  comment: z.string(),
  subtotal: z.coerce.number(),
  discount: z.coerce.number(),
  tax: z.coerce.number(),
  total: z.coerce.number(),
  employeeIds: z.array(z.coerce.number()),
  vehicle: preInvoiceVehicleSheetSchema.nullable(),
  lines: z.array(z.object({
    order: z.coerce.number(),
    productId: z.coerce.number(),
    description: z.string(),
    unit: z.string(),
    quantity: z.coerce.number(),
    unitPrice: z.coerce.number(),
    discountPercent: z.coerce.number(),
    amount: z.coerce.number(),
  })),
  requirements: z.array(z.object({
    productId: z.coerce.number(),
    description: z.string(),
    department: z.string(),
    unit: z.string(),
    quantity: z.coerce.number(),
    stock: z.coerce.number(),
  })),
});

export type PreInvoiceHistorySummary = z.infer<typeof preInvoiceHistorySummarySchema>;
export type PagedPreInvoiceHistory = z.infer<typeof pagedPreInvoiceHistorySchema>;
export type PreInvoiceHistory = z.infer<typeof preInvoiceHistorySchema>;

export interface PreInvoiceHistoryFilters {
  plate?: string;
  client?: string;
  model?: string;
  year?: number;
}

export function getPreInvoiceHistory(
  filters: PreInvoiceHistoryFilters,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PagedPreInvoiceHistory> {
  return solicitar(
    {
      method: "GET",
      url: "/api/pre-invoices/history",
      params: {
        plate: filters.plate || undefined,
        client: filters.client || undefined,
        model: filters.model || undefined,
        year: filters.year || undefined,
        page,
        pageSize,
      },
      signal,
    },
    pagedPreInvoiceHistorySchema,
  );
}

export function getPreInvoiceHistoryInvoice(invoiceNumber: string, signal?: AbortSignal): Promise<PreInvoiceHistory> {
  return solicitar(
    { method: "GET", url: `/api/pre-invoices/history/${encodeURIComponent(invoiceNumber)}`, signal },
    preInvoiceHistorySchema,
  );
}
