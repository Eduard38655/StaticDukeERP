import { z } from 'zod'
import { solicitar } from '@/lib/http'

const amount = z.number().finite()
const date = z.string()

const option = z.object({ code: z.number().int(), description: z.string() })
export const cxcCatalogsSchema = z.object({
  tiposCliente: z.array(option), vendedores: z.array(option), ciudades: z.array(option),
  rutas: z.array(option), sectores: z.array(option), monedas: z.array(option), tiposIngreso: z.array(option),
  cuentasBanco: z.array(option), condiciones: z.array(option), tiposNcf: z.array(option),
})
export const cxcCustomerSchema = z.object({ code: z.number().int(), name: z.string(), rnc: z.string(), rawStatus: z.number().int() })

const aging = z.object({
  upTo30: amount, days31To45: amount, days46To60: amount, days61To90: amount, days91To120: amount, over120: amount,
})
const balanceDocument = z.object({
  document: z.string(), date, dueDate: date.nullable(), reference: z.string(), ncf: z.string(), recordType: z.number().int(),
  recordTypeDescription: z.string(), days: z.number().int(), total: amount, balance: amount, futureCheck: amount, overdue: z.boolean(),
})
const balanceCustomer = z.object({
  customerId: z.number().int(), name: z.string(), phone: z.string(), cellphone: z.string(), address: z.string(), rnc: z.string(),
  sellerName: z.string(), routeName: z.string(), lastPaymentNumber: z.string(), lastPaymentDate: date.nullable(),
  lastPaymentAmount: amount, documents: z.array(balanceDocument), balance: amount, overdue: amount, notOverdue: amount, aging,
  // Vendedor y ruta del procedimiento (rut.codven, rut.codrut): agrupación de CXCREPBALANCEFECHA006-009.
  sellerId: z.number().int().optional(), routeId: z.number().int().optional(),
})
export const cxcBalanceReportSchema = z.object({
  generatedAt: date, asOf: date, currencyAbbreviation: z.string(), customers: z.array(balanceCustomer),
  documentCount: z.number().int(), balance: amount, overdue: amount, notOverdue: amount, aging,
})
export const cxcStatementReportSchema = z.object({
  generatedAt: date, asOf: date, customer: cxcCustomerSchema, balance: amount, futureCheck: amount,
  lines: z.array(z.object({
    document: z.string(), date, reference: z.string(), dueDate: date.nullable(), days: z.number().int(), ncf: z.string(),
    recordTypeDescription: z.string(), balance: amount, total: amount, running: amount, futureCheck: amount,
  })),
})
export const cxcMovementsReportSchema = z.object({
  generatedAt: date, customer: cxcCustomerSchema, from: date.nullable(), to: date, openingBalance: amount,
  totalDebits: amount, totalCredits: amount, totalPending: amount, closingBalance: amount,
  lines: z.array(z.object({
    document: z.string(), date, typeDescription: z.string(), paymentMethod: z.string(), reference: z.string(),
    debit: amount, credit: amount, pending: amount, futureCheck: amount, running: amount,
  })),
})
export const cxcInvoiceRecordsReportSchema = z.object({
  generatedAt: date, from: date, to: date, activeCount: z.number().int(), exempt: amount, taxed: amount, itbis: amount, total: amount,
  lines: z.array(z.object({
    document: z.string(), date, reference: z.string(), ncf: z.string(), customerId: z.number().int(), customerName: z.string(),
    recordTypeDescription: z.string(), exempt: amount, taxed: amount, itbis: amount, total: amount, balance: amount,
    cancelled: z.boolean(), sellerName: z.string(), currencyAbbreviation: z.string(), dueDate: date.nullable().optional(),
  })),
})
export const cxcCollectionsReportSchema = z.object({
  generatedAt: date, from: date, to: date, activeCount: z.number().int(), subtotal: amount, discount: amount,
  isrRetention: amount, itbisRetention: amount, net: amount, cash: amount, check: amount, card: amount, transfer: amount,
  lines: z.array(z.object({
    document: z.string(), date, reference: z.string(), customerId: z.number().int(), customerName: z.string(),
    sellerId: z.number().int(), sellerName: z.string(), currencyAbbreviation: z.string(), paymentMethod: z.string(),
    subtotal: amount, discount: amount, isrRetention: amount, itbisRetention: amount, net: amount,
    returnedCheck: z.boolean(), cancelled: z.boolean(), paymentNote: z.string().optional(), charge: amount.optional(),
  })),
})

export const cxcNotesReportSchema = z.object({
  generatedAt: date, from: date, to: date, noteType: z.enum(['credit', 'debit']), activeCount: z.number().int(),
  taxed: amount, exempt: amount, itbis: amount, total: amount,
  lines: z.array(z.object({
    document: z.string(), date, invoiceNumber: z.string(), days: z.number().int(), customerId: z.number().int(),
    customerName: z.string(), rnc: z.string(), ncf: z.string(), modifiedNcf: z.string(), concept: z.string(),
    taxed: amount, exempt: amount, itbis: amount, total: amount, isReturn: z.boolean(), cancelled: z.boolean(),
    sellerName: z.string(), currencyAbbreviation: z.string(),
  })),
})
export const cxcOtherIncomeReportSchema = z.object({
  generatedAt: date, from: date, to: date, activeCount: z.number().int(), total: amount,
  cash: amount, check: amount, card: amount, transfer: amount,
  types: z.array(z.object({ typeDescription: z.string(), activeCount: z.number().int(), total: amount })),
  lines: z.array(z.object({
    document: z.string(), date, reference: z.string(), name: z.string(), concept: z.string(), typeDescription: z.string(),
    paymentMethod: z.string(), total: amount, cancelled: z.boolean(), currencyAbbreviation: z.string(),
  })),
})
export const cxcReturnedChecksReportSchema = z.object({
  generatedAt: date, from: date.nullable(), to: date, activeCount: z.number().int(),
  checkAmount: amount, charge: amount, total: amount, balance: amount,
  lines: z.array(z.object({
    document: z.string(), date, checkNumber: z.string(), customerId: z.number().int(), customerName: z.string(),
    bankName: z.string(), accountNumber: z.string(), concept: z.string(), checkAmount: amount, charge: amount,
    total: amount, balance: amount, cancelled: z.boolean(), currencyAbbreviation: z.string(),
  })),
})

export const cxcAdvancesReportSchema = z.object({
  generatedAt: date, from: date, to: date, activeCount: z.number().int(), total: amount, applied: amount, balance: amount,
  lines: z.array(z.object({
    document: z.string(), date, reference: z.string(), customerId: z.number().int(), name: z.string(), concept: z.string(),
    paymentMethod: z.string(), total: amount, applied: amount, balance: amount, cancelled: z.boolean(), currencyAbbreviation: z.string(),
    applications: z.array(z.object({ document: z.string(), date, invoiceNumber: z.string(), amount })),
  })),
})
export const cxcDepositsReportSchema = z.object({
  generatedAt: date, from: date, to: date, activeCount: z.number().int(), cash: amount, check: amount, total: amount,
  lines: z.array(z.object({
    number: z.number().int(), date, accountNumber: z.string(), bankName: z.string(), count: z.number().int(),
    cash: amount, check: amount, total: amount, cancelled: z.boolean(), currencyAbbreviation: z.string(),
  })),
})
export const cxcFutureChecksReportSchema = z.object({
  generatedAt: date, from: date, to: date, dateField: z.enum(['registered', 'deposit']), activeCount: z.number().int(),
  pending: amount, cashed: amount, total: amount,
  lines: z.array(z.object({
    document: z.string(), date, depositDate: date, customerId: z.number().int(), customerName: z.string(), checkNumber: z.string(),
    bankName: z.string(), cashedBy: z.string(), total: amount, cancelled: z.boolean(), currencyAbbreviation: z.string(),
  })),
})

export const cxcCustomerDirectoryReportSchema = z.object({
  generatedAt: date, groupBy: z.enum(['none', 'city', 'type', 'seller', 'route', 'priceLevel']),
  activeCount: z.number().int(), creditLimit: amount,
  lines: z.array(z.object({
    customerId: z.number().int(), name: z.string(), rnc: z.string(), address: z.string(), phone: z.string(),
    cellphone: z.string(), email: z.string(), customerType: z.string(), city: z.string(), route: z.string(),
    sector: z.string(), condition: z.string(), sellerName: z.string(), creditLimit: amount, joinedDate: date,
    priceLevel: z.number().int(), ncfTypeId: z.number().int(), chargesItbis: z.boolean(), uncollectible: z.boolean(),
    cancelled: z.boolean(), lastInvoiceDate: date.nullable(), group: z.string(),
  })),
})
export const cxcPaymentAgreementsReportSchema = z.object({
  generatedAt: date, from: date, to: date, activeCount: z.number().int(), amount,
  lines: z.array(z.object({
    number: z.number().int(), customerId: z.number().int(), customerName: z.string(), date, note: z.string(),
    shift: z.string(), amount, cancelled: z.boolean(), rawSituation: z.number().int().nullable(),
  })),
})

export type CxcCatalogs = z.infer<typeof cxcCatalogsSchema>
export type CxcCustomer = z.infer<typeof cxcCustomerSchema>
export type CxcBalanceReport = z.infer<typeof cxcBalanceReportSchema>
export type CxcStatementReport = z.infer<typeof cxcStatementReportSchema>
export type CxcMovementsReport = z.infer<typeof cxcMovementsReportSchema>
export type CxcInvoiceRecordsReport = z.infer<typeof cxcInvoiceRecordsReportSchema>
export type CxcCollectionsReport = z.infer<typeof cxcCollectionsReportSchema>
export type CxcNotesReport = z.infer<typeof cxcNotesReportSchema>
export type CxcOtherIncomeReport = z.infer<typeof cxcOtherIncomeReportSchema>
export type CxcReturnedChecksReport = z.infer<typeof cxcReturnedChecksReportSchema>
export type CxcAdvancesReport = z.infer<typeof cxcAdvancesReportSchema>
export type CxcDepositsReport = z.infer<typeof cxcDepositsReportSchema>
export type CxcFutureChecksReport = z.infer<typeof cxcFutureChecksReportSchema>

export type CxcCustomerDirectoryReport = z.infer<typeof cxcCustomerDirectoryReportSchema>
export type CxcPaymentAgreementsReport = z.infer<typeof cxcPaymentAgreementsReportSchema>

export type CxcQuery = Record<string, string>

const base = '/api/cxc/reports'
export const getCxcCatalogs = (signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/catalogs`, signal }, cxcCatalogsSchema)
export const searchCxcCustomers = (search: string, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/customers`, params: { search }, signal }, z.array(cxcCustomerSchema))
export const getCxcBalance = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/balance`, params, signal }, cxcBalanceReportSchema)
export const getCxcStatement = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/statement`, params, signal }, cxcStatementReportSchema)
export const getCxcMovements = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/movements`, params, signal }, cxcMovementsReportSchema)
export const getCxcInvoiceRecords = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/invoice-records`, params, signal }, cxcInvoiceRecordsReportSchema)
export const getCxcCollections = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/collections`, params, signal }, cxcCollectionsReportSchema)
export const getCxcNotes = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/notes`, params, signal }, cxcNotesReportSchema)
export const getCxcOtherIncome = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/other-income`, params, signal }, cxcOtherIncomeReportSchema)
export const getCxcReturnedChecks = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/returned-checks`, params, signal }, cxcReturnedChecksReportSchema)
export const getCxcAdvances = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/advances`, params, signal }, cxcAdvancesReportSchema)
export const getCxcDeposits = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/deposits`, params, signal }, cxcDepositsReportSchema)
export const getCxcFutureChecks = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/future-checks`, params, signal }, cxcFutureChecksReportSchema)
export const getCxcCustomerDirectory = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/customer-directory`, params, signal }, cxcCustomerDirectoryReportSchema)
export const getCxcPaymentAgreements = (params: CxcQuery, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `${base}/payment-agreements`, params, signal }, cxcPaymentAgreementsReportSchema)
