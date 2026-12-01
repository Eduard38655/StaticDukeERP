import { z } from 'zod'
import { solicitar } from '@/lib/http'

const base = '/api/inventory/reports'
const option = z.object({ code: z.number().int(), description: z.string() })

export const invCatalogsSchema = z.object({
  almacenes: z.array(option), departamentos: z.array(option), marcas: z.array(option), suplidores: z.array(option),
  vendedores: z.array(option), rutas: z.array(option), tiposAjuste: z.array(option), listasProductos: z.array(option),
})
export const invProductOptionSchema = z.object({
  code: z.number().int(), description: z.string(), reference: z.string(), barcode: z.string(), rawStatus: z.number().int(),
})
export const invCustomerOptionSchema = z.object({ code: z.number().int(), name: z.string(), rnc: z.string(), rawStatus: z.number().int() })

export const invColumnKinds = ['text', 'date', 'amount', 'quantity', 'integer', 'percent'] as const
const column = z.object({ key: z.string(), label: z.string(), kind: z.enum(invColumnKinds), total: z.boolean() })
const summaryItem = z.object({ label: z.string(), value: z.number(), kind: z.string() })
const cell = z.union([z.string(), z.number(), z.boolean(), z.null()])
const group = z.object({
  title: z.string(), rows: z.array(z.record(z.string(), cell)), totals: z.record(z.string(), z.number()),
  activeCount: z.number().int(), cancelledCount: z.number().int(), summary: z.array(summaryItem),
})
/** Resultado tabular común de los reportes de inventario (columnas, grupos y totales del FRX legacy). */
export const invReportSchema = z.object({
  report: z.string(), format: z.string(), title: z.string(), orientation: z.enum(['portrait', 'landscape']),
  generatedAt: z.string(), criteria: z.array(z.string()), columns: z.array(column), groups: z.array(group),
  totals: z.record(z.string(), z.number()), summary: z.array(summaryItem), rowCount: z.number().int(),
  activeCount: z.number().int(), cancelledCount: z.number().int(),
})
export const invLabelsSchema = z.object({
  generatedAt: z.string(), source: z.string(), totalCopies: z.number().int(),
  labels: z.array(z.object({
    productId: z.number().int(), description: z.string(), reference: z.string(), barcode: z.string(),
    cashPrice: z.number(), creditPrice: z.number(), unit: z.string(), copies: z.number().int(),
  })),
})

export type InvCatalogs = z.infer<typeof invCatalogsSchema>
export type InvProductOption = z.infer<typeof invProductOptionSchema>
export type InvCustomerOption = z.infer<typeof invCustomerOptionSchema>
export type InvReport = z.infer<typeof invReportSchema>
export type InvReportColumn = InvReport['columns'][number]
export type InvReportRow = InvReport['groups'][number]['rows'][number]
export type InvLabels = z.infer<typeof invLabelsSchema>
export type InvQuery = Record<string, string>

export const getInvCatalogs = (signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/catalogs`, signal }, invCatalogsSchema)
export const searchInvProducts = (search: string, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/products/search`, params: { search }, signal }, z.array(invProductOptionSchema))
export const searchInvCustomers = (search: string, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/customers/search`, params: { search }, signal }, z.array(invCustomerOptionSchema))
export const getInvReport = (endpoint: string, params: InvQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/${endpoint}`, params, signal }, invReportSchema)
export const getInvLabels = (params: InvQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/labels`, params, signal }, invLabelsSchema)
