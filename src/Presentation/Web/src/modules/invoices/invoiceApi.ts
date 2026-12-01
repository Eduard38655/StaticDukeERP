import { z } from "zod";
import { solicitar } from "@/lib/http";

// Tipos de e-NCF habilitados para ventas (ncfdbfencf_tipos WHERE UsoVentas = 1).
// El backend valida el mismo conjunto (InvoiceService.SalesNcfTypes); si la DGII
// habilita un tipo nuevo hay que actualizar ambos lados.
export const NCF_TYPE_OPTIONS: { value: string; text: string }[] = [
  { value: "32", text: "32 · Factura de Consumo Electrónica" },
  { value: "31", text: "31 · Factura de Crédito Fiscal Electrónica" },
  { value: "44", text: "44 · Regímenes Especiales Electrónico" },
  { value: "45", text: "45 · Gubernamental Electrónico" },
  { value: "46", text: "46 · Comprobante de Exportaciones Electrónico" },
  { value: "47", text: "47 · Comprobante para Pagos al Exterior Electrónico" },
];

export type InvoicePaymentMethod = "Efectivo" | "Tarjeta" | "Cheque";

export interface InvoicePaymentInput {
  method: InvoicePaymentMethod;
  amount: number;
}

export interface CreateInvoiceInput {
  preInvoiceNumber: number;
  customerId?: number | null;
  ncfType: string;
  /** 0 = contado, 1 = crédito. */
  invoiceKind: number;
  salespersonId: number;
  dueDate: string | null;
  payments: InvoicePaymentInput[];
}

export interface CreateInvoiceLineInput {
  productId: number;
  quantity: number;
  unitPrice: number;
  discountPercent: number;
}

export interface CreateGeneralInvoiceInput {
  customerId: number;
  ncfType: string;
  invoiceKind: number;
  salespersonId: number;
  rnc: string | null;
  dueDate: string | null;
  comment: string;
  payments: InvoicePaymentInput[];
  lines: CreateInvoiceLineInput[];
}

/** Facturar desde cero (pantalla de Facturación), sin partir de una pre-factura existente. */
export interface CreateInvoiceDirectInput {
  vehicleId: number;
  customerId: number | null;
  ncfType: string;
  /** 0 = contado, 1 = crédito. */
  invoiceKind: number;
  salespersonId: number;
  /** RNC/Cédula a facturar; si se omite se usa el del cliente del vehículo. */
  rnc: string | null;
  dueDate: string | null;
  /** KMS / MILLAS. */
  currentMileage: number;
  /** Código de «Cambios cada» (ver modules/vehicles/oilChangeSchedule). */
  changeIntervalCode: number;
  /** Código de «Tiempo». */
  changeTimeCode: number;
  /** Empleados que atendieron el vehículo (máx. 3). */
  employeeIds: number[];
  comment: string;
  /** Número de pre-factura a marcar como procesada (F9); 0 si se factura desde cero. */
  preInvoiceNumber: number;
  payments: InvoicePaymentInput[];
  lines: CreateInvoiceLineInput[];
}

const invoiceCreatedSchema = z.object({
  detailsPending: z.boolean().default(false),
  ownerAssignmentPending: z.boolean().default(false),
  number: z.string(),
  ncf: z.string(),
  ncfDueDate: z.string().nullable(),
  total: z.coerce.number(),
  creditAmount: z.coerce.number(),
  paidAmount: z.coerce.number(),
});

export type InvoiceCreated = z.infer<typeof invoiceCreatedSchema>;

const invoicePrintLineSchema = z.object({
  productCode: z.coerce.number().optional(),
  description: z.string(),
  quantity: z.coerce.number(),
  unit: z.string(),
  unitPrice: z.coerce.number(),
  discountPercent: z.coerce.number(),
  discount: z.coerce.number(),
  tax: z.coerce.number(),
  amount: z.coerce.number(),
});

/** Campos de INVREPVENTAS01 (factura 1/2 página con e-NCF); opcionales para respuestas anteriores. */
export const invoicePrintLegacySchema = z.object({
  time: z.string(), dueDate: z.string().nullable(), orderReference: z.string(), clientPhone: z.string(),
  currencyName: z.string(), currencyAbbreviation: z.string(), exchangeRate: z.coerce.number(), cancelled: z.boolean(),
  taxed: z.coerce.number(), exempt: z.coerce.number(), securityCode: z.string(), signedAt: z.string().nullable(), userName: z.string(),
});

export const invoicePrintSchema = z.object({
  legacy: invoicePrintLegacySchema.nullable().optional(),
  company: z.object({ name: z.string(), taxId: z.string(), address: z.string(), phone: z.string() }).nullable(),
  isWorkshop: z.boolean(),
  number: z.string(),
  date: z.string(),
  ncf: z.string(),
  ncfDueDate: z.string().nullable(),
  invoiceKind: z.coerce.number(),
  clientName: z.string(),
  clientTaxId: z.string(),
  clientAddress: z.string(),
  salespersonName: z.string(),
  plate: z.string(),
  vehicleDescription: z.string(),
  mileage: z.coerce.number(),
  nextChangeDate: z.string().nullable(),
  comment: z.string(),
  subtotal: z.coerce.number(),
  discount: z.coerce.number(),
  tax: z.coerce.number(),
  total: z.coerce.number(),
  cashAmount: z.coerce.number(),
  cardAmount: z.coerce.number(),
  checkAmount: z.coerce.number(),
  lines: z.array(invoicePrintLineSchema),
});

export type InvoicePrint = z.infer<typeof invoicePrintSchema>;

const invoiceSummarySchema = z.object({
  number: z.string(),
  date: z.string(),
  ncf: z.string(),
  clientName: z.string(),
  clientTaxId: z.string(),
  plate: z.string(),
  invoiceKind: z.coerce.number(),
  total: z.coerce.number(),
});

const pagedInvoiceSchema = z.object({
  items: z.array(invoiceSummarySchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});

export type InvoiceSummary = z.infer<typeof invoiceSummarySchema>;
export type PagedInvoice = z.infer<typeof pagedInvoiceSchema>;

export function createInvoiceFromPreInvoice(data: CreateInvoiceInput): Promise<InvoiceCreated> {
  return solicitar({ method: "POST", url: "/api/invoices/from-pre-invoice", data }, invoiceCreatedSchema);
}

/** Factura desde cero (o referenciando una pre-factura vía F9) desde la pantalla de Facturación. */
export function createInvoice(data: CreateInvoiceDirectInput): Promise<InvoiceCreated> {
  return solicitar({ method: "POST", url: "/api/invoices", data }, invoiceCreatedSchema);
}

export function createGeneralInvoice(data: CreateGeneralInvoiceInput): Promise<InvoiceCreated> {
  return solicitar({ method: "POST", url: "/api/invoices/general", data }, invoiceCreatedSchema);
}

export function getInvoice(number: string, signal?: AbortSignal): Promise<InvoicePrint> {
  return solicitar({ method: "GET", url: `/api/invoices/${encodeURIComponent(number)}`, signal }, invoicePrintSchema);
}

export function getInvoiceForPrint(number: string, signal?: AbortSignal): Promise<InvoicePrint> {
  return solicitar({ method: "GET", url: `/api/invoices/${encodeURIComponent(number)}/print`, signal }, invoicePrintSchema);
}

export function getInvoices(
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PagedInvoice> {
  return solicitar(
    { method: "GET", url: "/api/invoices", params: { search, page, pageSize }, signal },
    pagedInvoiceSchema,
  );
}
