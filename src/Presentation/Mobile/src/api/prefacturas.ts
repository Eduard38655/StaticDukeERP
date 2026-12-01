import { z } from "zod";
import { solicitar } from "@/lib/http";

const estadoSchema = z.enum(["open", "closed", "invoiced", "canceled"]);
export type EstadoPrefactura = z.infer<typeof estadoSchema>;

export const ETIQUETAS_ESTADO: Record<EstadoPrefactura, string> = {
  open: "Abierta",
  closed: "Cerrada",
  invoiced: "Facturada",
  canceled: "Anulada",
};

const lineaSchema = z.object({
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

export const prefacturaSchema = z.object({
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
  status: estadoSchema,
  invoiceNumber: z.string(),
  employeeIds: z.array(z.coerce.number()),
  lines: z.array(lineaSchema),
});

export type Prefactura = z.infer<typeof prefacturaSchema>;

const resumenSchema = z.object({
  number: z.coerce.number(),
  date: z.string(),
  plate: z.string(),
  clientName: z.string(),
  total: z.coerce.number(),
  isEditable: z.boolean(),
  canInvoice: z.boolean(),
  status: estadoSchema,
  invoiceNumber: z.string(),
});

export type ResumenPrefactura = z.infer<typeof resumenSchema>;

const paginaSchema = <T extends z.ZodType>(item: T) => z.object({
  items: z.array(item),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});

const empleadoSchema = z.object({ code: z.coerce.number(), name: z.string() });
export type EmpleadoPrefactura = z.infer<typeof empleadoSchema>;

export interface GuardarPrefactura {
  vehicleId: number;
  /** KMS / MILLAS. */
  currentMileage: number;
  /** Código de «Cambios cada» (ver lib/cambioAceite). */
  changeIntervalCode: number;
  /** Código de «Tiempo». */
  changeTimeCode: number;
  serviceBay: string;
  employeeIds: number[];
  comment: string;
  printSticker: boolean;
  lines: Array<{ productId: number; quantity: number; unitPrice: number; discountPercent: number }>;
}

export const obtenerPrefacturas = (search: string, page: number, pageSize: number, signal?: AbortSignal) =>
  solicitar({ url: "/api/pre-invoices", params: { search, page, pageSize }, signal }, paginaSchema(resumenSchema));

export const obtenerPrefactura = (numero: number, signal?: AbortSignal) =>
  solicitar({ url: `/api/pre-invoices/${numero}`, signal }, prefacturaSchema);

export const crearPrefactura = (data: GuardarPrefactura) =>
  solicitar({ method: "POST", url: "/api/pre-invoices", data }, prefacturaSchema);

export const actualizarPrefactura = (numero: number, data: GuardarPrefactura) =>
  solicitar({ method: "PUT", url: `/api/pre-invoices/${numero}`, data }, prefacturaSchema);

export const cerrarPrefactura = (numero: number) =>
  solicitar({ method: "POST", url: `/api/pre-invoices/${numero}/close` }, prefacturaSchema);

export async function obtenerEmpleados(signal?: AbortSignal): Promise<EmpleadoPrefactura[]> {
  const empleados: EmpleadoPrefactura[] = [];
  for (let page = 1; ; page++) {
    const respuesta = await solicitar(
      { url: "/api/pre-invoices/employees", params: { page, pageSize: 100 }, signal },
      paginaSchema(empleadoSchema),
    );
    empleados.push(...respuesta.items);
    if (page >= respuesta.totalPages || respuesta.items.length === 0) break;
  }
  return empleados.sort((a, b) => a.name.localeCompare(b.name, "es"));
}
