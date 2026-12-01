import { z } from 'zod'
import { solicitar } from '@/lib/http'

const finite = z.union([
  z.number().finite(),
  z.string().trim().regex(/^[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?$/),
]).transform(Number).pipe(z.number().finite())

export const accountCatalogSchema = z.object({
  code: z.string(), description: z.string(), parentCode: z.string(), type: finite, nature: finite,
  group: finite, level: finite, initialDebits: finite, initialCredits: finite, rawStatus: finite, createdAt: z.string(),
})
export const entryTypeCatalogSchema = z.object({
  code: z.string(), description: z.string(), rawStatus: finite, lastSequence: finite,
  version: finite.nullable(), displayOrder: finite.nullable(),
})
export const journalHeaderSchema = z.object({
  number: z.string(), date: z.string(), reference: z.string(), type: z.string(), concept: z.string(),
  debits: finite, credits: finite, rawCancellationStatus: finite, rawPostingStatus: finite,
})
export const accountConfigurationSchema = z.object({
  code: finite.pipe(z.number().int()), description: z.string(),
  inventoryAccountCode: z.string(), costAccountCode: z.string(), rawStatus: finite,
  inventoryAccountDescription: z.string().nullable(), costAccountDescription: z.string().nullable(),
  warnings: z.array(z.string()),
})
export const journalDetailSchema = z.object({
  header: journalHeaderSchema, concept2: z.string().nullable(), concept3: z.string().nullable(), ncf: z.string(),
  userId: finite, createdAt: z.string().nullable(), cancelledAt: z.string(), cancelledBy: finite,
  cancellationReason: z.string(), typeDescription: z.string().nullable(),
  lines: z.array(z.object({ id: finite, order: finite, accountCode: z.string(), accountDescription: z.string().nullable(), debit: finite, credit: finite })),
  detailDebits: finite, detailCredits: finite, warnings: z.array(z.string()),
})
export const fiscalCloseSchema = z.object({
  id: finite, year: finite, userId: finite, entryNumber: z.string(), startDate: z.string(), endDate: z.string(),
  totalDebits: finite, totalCredits: finite, finalBalance: finite, closingAccount: z.string(), createdAt: z.string(),
  observations: z.string(), rawStatus: finite, cancelledAt: z.string(), cancelledBy: finite, cancellationReason: z.string(),
})
const page = <T extends z.ZodType>(item: T) => z.object({
  items: z.array(item), page: finite, pageSize: finite, totalItems: finite, totalPages: finite,
})
export const journalPageSchema = page(journalHeaderSchema)
export const fiscalPageSchema = page(fiscalCloseSchema)
export const journalReportSchema = z.object({
  generatedAt: z.string(), from: z.string(), to: z.string(), documents: z.array(journalDetailSchema),
  totalDebits: finite, totalCredits: finite,
})

export type AccountCatalog = z.infer<typeof accountCatalogSchema>
export type AccountConfiguration = z.infer<typeof accountConfigurationSchema>
export type EntryTypeCatalog = z.infer<typeof entryTypeCatalogSchema>
export type JournalHeader = z.infer<typeof journalHeaderSchema>
export type JournalDetail = z.infer<typeof journalDetailSchema>
export type JournalPage = z.infer<typeof journalPageSchema>
export type FiscalClose = z.infer<typeof fiscalCloseSchema>
export type JournalReport = z.infer<typeof journalReportSchema>
export interface JournalFilter { from: string; to: string; number?: string; reference?: string; type?: string; status: 'all' | 'active' | 'cancelled'; page: number; pageSize: number }
export interface FiscalFilter { year?: number; includeCancelled: boolean; page: number; pageSize: number }
export type JournalReportFilter = Omit<JournalFilter, 'page' | 'pageSize'>

export const getAccountCatalog = (search: string, includeInactive: boolean, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/catalog', params: { search, includeInactive }, signal }, accountCatalogSchema.array())
export const getAccountConfigurations = (includeInactive: boolean, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/account-configurations', params: { includeInactive }, signal }, accountConfigurationSchema.array())
export const getEntryTypeCatalog = (includeInactive: boolean, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/entry-type-catalog', params: { includeInactive }, signal }, entryTypeCatalogSchema.array())
export const getJournalHistory = (filter: JournalFilter, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/journal-history', params: filter, signal }, journalPageSchema)
export const getJournalDetail = (number: string, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `/api/accounting/journal-entries/${encodeURIComponent(number)}`, signal }, journalDetailSchema)
export const getFiscalCloses = (filter: FiscalFilter, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/fiscal-closes', params: filter, signal }, fiscalPageSchema)
export const getCatalogReport = (search: string, includeInactive: boolean, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/reports/catalog', params: { search, includeInactive }, signal }, accountCatalogSchema.array())
export const getJournalReport = (filter: JournalReportFilter, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/reports/journal', params: filter, signal }, journalReportSchema)
