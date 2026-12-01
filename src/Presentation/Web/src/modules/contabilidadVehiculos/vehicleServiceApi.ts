import { z } from 'zod'
import { solicitar } from '@/lib/http'

const num = z.coerce.number().pipe(z.number().finite())
const text = z.string().nullable().transform((value) => value ?? '')

const productSchema = z.object({ productCode: num, description: text, quantity: num, price: num })
const serviceSchema = z.object({
  invoice: z.string(), date: z.string(), total: num, nextChangeMileage: num, nextChangeDate: z.string().nullable(),
  vehicleDescription: text, products: z.array(productSchema),
})
export const vehicleHistorySchema = z.object({
  vehicleId: num, plate: z.string(), description: text, customer: text, serviceCount: num, services: z.array(serviceSchema),
})
export type VehicleHistory = z.infer<typeof vehicleHistorySchema>

export const modelUsageSchema = z.array(z.object({
  productCode: num, description: text, departmentCode: num, department: text, uses: num, stock: num,
}))
export type ModelUsage = z.infer<typeof modelUsageSchema>

const alertSchema = z.object({
  vehicleId: num, plate: z.string(), vehicle: text, customerId: num, customer: text, phone: text, lastInvoice: text,
  lastServiceDate: z.string(), nextChangeMileage: num, dueDate: z.string(), daysRemaining: num, status: z.string(),
  criterion: num, criterionDetail: text,
})
export type MaintenanceAlert = z.infer<typeof alertSchema>

export const alertPageSchema = z.object({
  today: z.string(), daysAhead: num, overdueDays: num,
  cycle: z.object({ code: num, description: text, kilometers: num, months: num }).nullable(),
  overdue: num, upcoming: num,
  alerts: z.object({ items: z.array(alertSchema), page: num, pageSize: num, totalItems: num, totalPages: num }),
})
export type AlertPage = z.infer<typeof alertPageSchema>

export interface AlertFilter { days: number; overdueDays: number; cycleId: number | null; search: string; page: number }

export const getVehicleHistory = (vehicleId: number, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `/api/vehiculos/${vehicleId}/historial`, params: { max: 50 }, signal }, vehicleHistorySchema)

export const getModelUsage = (modelId: number, year: number, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/vehiculos/historial-uso', params: { modelId, year }, signal }, modelUsageSchema)

export const getMaintenanceAlerts = (filter: AlertFilter, signal?: AbortSignal) =>
  solicitar({
    method: 'GET', url: '/api/vehiculos/alertas',
    params: { days: filter.days, overdueDays: filter.overdueDays, cycleId: filter.cycleId ?? undefined, search: filter.search.trim() || undefined, page: filter.page, pageSize: 20 },
    signal,
  }, alertPageSchema)
