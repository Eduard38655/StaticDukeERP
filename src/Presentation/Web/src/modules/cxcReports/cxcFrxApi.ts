import { z } from 'zod'
import { solicitar } from '@/lib/http'
import {
  cxcBalanceReportSchema, cxcCustomerDirectoryReportSchema, type CxcQuery,
} from './cxcReportsApi'

// Contratos de los formatos FRX de la tercera ola (CxcFrxReportsController).
const amount = z.number().finite()
const date = z.string()
const text = z.string()

export const cxcCompanySchema = z.object({ name: text, address: text, phone: text, rnc: text })

export const cxcCustomerProfileSchema = z.object({
  customerId: z.number().int(), name: text, reference: text, address: text, phone: text, cellphone: text, fax: text, rnc: text,
  representative: text, email: text, creditLimit: amount, customerConditionDays: z.number().int(), conditionDays: z.number().int(),
  conditionName: text, interestRate: z.number().int(), routeSellerId: z.number().int(), routeSellerName: text, routeId: z.number().int(),
  routeName: text, sellerId: z.number().int(), sellerName: text, ncfTypeId: z.number().int(), ncfTypeName: text,
  companyBalance: amount, lastInvoiceDate: date.nullable(), city: text,
})

export const cxcCollectionDetailsReportSchema = z.object({
  generatedAt: date, from: date, to: date, collections: z.number().int(), activeCollections: z.number().int(),
  amount, discount: amount, charge: amount, net: amount,
  lines: z.array(z.object({
    collection: text, collectionDate: date, reference: text, customerId: z.number().int(), customerName: text, phone: text,
    sellerId: z.number().int(), sellerName: text, invoice: text, invoiceReference: text, invoiceDate: date.nullable(),
    days: z.number().int(), period: text, amount, discount: amount, charge: amount, isrRetention: amount, itbisRetention: amount,
    net: amount, commission: amount, collectionTotal: amount, cancelled: z.boolean(), currencyAbbreviation: text,
  })),
})

export const cxcCustomerHistoryReportSchema = z.object({
  generatedAt: date, customer: cxcCustomerProfileSchema, section: z.enum(['sales', 'notes', 'orders']), from: date.nullable(), to: date,
  activeCount: z.number().int(), subtotal: amount, discount: amount, total: amount,
  lines: z.array(z.object({
    document: text, date, reference: text, ncf: text, type: text, related: text, concept: text, branch: text,
    subtotal: amount, discount: amount, itbis: amount, total: amount, cancelled: z.boolean(),
  })),
})

export const cxcBalanceMovementsReportSchema = z.object({
  balance: cxcBalanceReportSchema,
  movements: z.array(z.object({ invoice: text, document: text, date, type: text, amount })),
})

export const cxcBalanceProfilesReportSchema = z.object({
  balance: cxcBalanceReportSchema, profiles: z.array(cxcCustomerProfileSchema),
})

export const cxcCustomerCardsReportSchema = z.object({
  directory: cxcCustomerDirectoryReportSchema, profiles: z.array(cxcCustomerProfileSchema),
})

export const cxcSummaryReportSchema = z.object({
  generatedAt: date, from: date, to: date, currencyAbbreviation: text, opening: amount, closing: amount, difference: amount,
  lines: z.array(z.object({ description: text, total: amount, sign: z.number().int() })),
})

export type CxcCompany = z.infer<typeof cxcCompanySchema>
export type CxcCustomerProfile = z.infer<typeof cxcCustomerProfileSchema>
export type CxcCollectionDetailsReport = z.infer<typeof cxcCollectionDetailsReportSchema>
export type CxcCustomerHistoryReport = z.infer<typeof cxcCustomerHistoryReportSchema>
export type CxcBalanceMovementsReport = z.infer<typeof cxcBalanceMovementsReportSchema>
export type CxcBalanceProfilesReport = z.infer<typeof cxcBalanceProfilesReportSchema>
export type CxcCustomerCardsReport = z.infer<typeof cxcCustomerCardsReportSchema>
export type CxcSummaryReport = z.infer<typeof cxcSummaryReportSchema>

const base = '/api/cxc/reports'
export const getCxcCompany = (signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/company`, signal }, cxcCompanySchema)
export const getCxcCollectionDetails = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/collection-details`, params, signal }, cxcCollectionDetailsReportSchema)
export const getCxcCustomerHistory = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/customer-history`, params, signal }, cxcCustomerHistoryReportSchema)
export const getCxcBalanceMovements = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/balance-movements`, params, signal }, cxcBalanceMovementsReportSchema)
export const getCxcBalanceProfiles = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/balance-profiles`, params, signal }, cxcBalanceProfilesReportSchema)
export const getCxcCustomerCards = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/customer-cards`, params, signal }, cxcCustomerCardsReportSchema)
export const getCxcSummary = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/summary`, params, signal }, cxcSummaryReportSchema)
