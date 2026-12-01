import { z } from "zod";
import { solicitar } from "@/lib/http";

// Algunos nombres legacy (FoxPro) traen caracteres de control al inicio, p. ej. "\u0002VEGETALES...".
// eslint-disable-next-line no-control-regex
const cleanText = z.string().transform((value) => value.replace(/[\u0000-\u001f\u007f]/g, "").trim());

const salesOrderLineSchema = z.object({
  order: z.coerce.number(),
  productId: z.coerce.number(),
  description: cleanText,
  unitId: z.coerce.number(),
  unit: z.string(),
  quantity: z.coerce.number(),
  unitPrice: z.coerce.number(),
  discountPercent: z.coerce.number(),
  discount: z.coerce.number(),
  tax: z.coerce.number(),
  amount: z.coerce.number(),
});

export const salesOrderStatusSchema = z.enum(["Activo", "Anulado", "Procesado"]);

export const salesOrderSchema = z.object({
  number: z.string(),
  date: z.string(),
  dueDate: z.string(),
  reference: z.string(),
  customerId: z.coerce.number(),
  customerName: cleanText,
  customerTaxId: z.string(),
  customerAddress: z.string(),
  customerPhone: z.string(),
  conditionId: z.coerce.number(),
  conditionName: z.string(),
  salespersonId: z.coerce.number(),
  salespersonName: z.string(),
  routeId: z.coerce.number(),
  routeName: z.string(),
  comment: z.string(),
  subtotal: z.coerce.number(),
  discount: z.coerce.number(),
  tax: z.coerce.number(),
  total: z.coerce.number(),
  status: salesOrderStatusSchema,
  invoiceNumber: z.string(),
  isEditable: z.boolean(),
  lines: z.array(salesOrderLineSchema),
});

const salesOrderSummarySchema = z.object({
  number: z.string(),
  date: z.string(),
  reference: z.string(),
  customerId: z.coerce.number(),
  customerName: cleanText,
  total: z.coerce.number(),
  status: salesOrderStatusSchema,
  isEditable: z.boolean(),
});

const pagedSalesOrderSchema = z.object({
  items: z.array(salesOrderSummarySchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});

const salesOrderFormatSchema = z.object({
  id: z.coerce.number(),
  name: z.string(),
  report: z.string(),
});

export const customerLookupSchema = z.object({
  code: z.coerce.number(),
  name: cleanText,
  phone: z.string(),
  fax: z.string(),
  mobile: z.string(),
  address: z.string(),
  email: z.string(),
  city: z.string(),
  salespersonId: z.coerce.number(),
  salespersonName: z.string(),
  routeId: z.coerce.number(),
  routeName: z.string(),
  taxId: z.string(),
  conditionId: z.coerce.number(),
  taxExempt: z.boolean(),
});

const pagedCustomerLookupSchema = z.object({
  items: z.array(customerLookupSchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});

const nextNumberSchema = z.object({ number: z.string() });

export type SalesOrder = z.infer<typeof salesOrderSchema>;
export type SalesOrderLine = z.infer<typeof salesOrderLineSchema>;
export type SalesOrderStatus = z.infer<typeof salesOrderStatusSchema>;
export type SalesOrderSummary = z.infer<typeof salesOrderSummarySchema>;
export type PagedSalesOrder = z.infer<typeof pagedSalesOrderSchema>;
export type SalesOrderFormat = z.infer<typeof salesOrderFormatSchema>;
export type CustomerLookup = z.infer<typeof customerLookupSchema>;
export type PagedCustomerLookup = z.infer<typeof pagedCustomerLookupSchema>;

/** "Buscar por" de la consulta de clientes legacy. */
export type CustomerSearchBy = "nombre" | "codigo" | "rnc" | "telefono";

export interface SaveSalesOrderInput {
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

const BASE_URL = "/api/sales-orders";

export function createSalesOrder(data: SaveSalesOrderInput): Promise<SalesOrder> {
  return solicitar({ method: "POST", url: BASE_URL, data }, salesOrderSchema);
}

export function updateSalesOrder(number: string, data: SaveSalesOrderInput): Promise<SalesOrder> {
  return solicitar({ method: "PUT", url: `${BASE_URL}/${encodeURIComponent(number)}`, data }, salesOrderSchema);
}

export function cancelSalesOrder(number: string, reason: string): Promise<SalesOrder> {
  return solicitar(
    { method: "POST", url: `${BASE_URL}/${encodeURIComponent(number)}/cancel`, data: { reason } },
    salesOrderSchema,
  );
}

export function getSalesOrder(number: string, signal?: AbortSignal): Promise<SalesOrder> {
  return solicitar({ method: "GET", url: `${BASE_URL}/${encodeURIComponent(number)}`, signal }, salesOrderSchema);
}

export function getSalesOrders(
  search: string,
  customerId: number | null,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PagedSalesOrder> {
  return solicitar(
    {
      method: "GET",
      url: BASE_URL,
      params: { search, page, pageSize, ...(customerId ? { customerId } : {}) },
      signal,
    },
    pagedSalesOrderSchema,
  );
}

export async function getNextSalesOrderNumber(signal?: AbortSignal): Promise<string> {
  const response = await solicitar({ method: "GET", url: `${BASE_URL}/next-number`, signal }, nextNumberSchema);
  return response.number;
}

export function getSalesOrderFormats(signal?: AbortSignal): Promise<SalesOrderFormat[]> {
  return solicitar({ method: "GET", url: `${BASE_URL}/formats`, signal }, z.array(salesOrderFormatSchema));
}

export function searchOrderCustomers(
  search: string,
  searchBy: CustomerSearchBy,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PagedCustomerLookup> {
  return solicitar(
    { method: "GET", url: `${BASE_URL}/customers`, params: { search, searchBy, page, pageSize }, signal },
    pagedCustomerLookupSchema,
  );
}

export function getSalesOrderForPrint(number: string, signal?: AbortSignal) {
  return solicitar({ method: "GET", url: `/api/sales-orders/${encodeURIComponent(number)}/print`, signal }, salesOrderSchema);
}
