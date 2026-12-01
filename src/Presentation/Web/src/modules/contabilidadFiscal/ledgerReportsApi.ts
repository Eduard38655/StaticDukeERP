import { z } from 'zod'
import { solicitar } from '@/lib/http'
import { journalDetailSchema, type JournalDetail, type JournalReportFilter } from '@/modules/accounting/accountingReadApi'

const num = z.coerce.number().pipe(z.number().finite())

export interface LedgerFilter {
  from: string
  to: string
  accountFrom?: string
  accountTo?: string
  level?: number
  includeZero?: boolean
  summary?: boolean
}

export const trialBalanceSchema = z.object({
  generatedAt: z.string(), from: z.string(), to: z.string(),
  rows: z.array(z.object({
    code: z.string(), description: z.string(), parentCode: z.string(), level: num, type: num, nature: num, group: num,
    previousBalance: num, debits: num, credits: num, balance: num,
  })),
  totalDebits: num, totalCredits: num, warnings: z.array(z.string()),
})
export type TrialBalance = z.infer<typeof trialBalanceSchema>

export const generalLedgerSchema = z.object({
  generatedAt: z.string(), from: z.string(), to: z.string(),
  accounts: z.array(z.object({
    code: z.string(), description: z.string(), nature: num, previousBalance: num,
    movements: z.array(z.object({
      date: z.string(), number: z.string(), type: z.string(), reference: z.string(), ncf: z.string(), concept: z.string(),
      debit: num, credit: num, runningBalance: num,
    })),
    debits: num, credits: num, finalBalance: num,
  })),
  totalDebits: num, totalCredits: num, summary: z.boolean(), warnings: z.array(z.string()),
})
export type GeneralLedger = z.infer<typeof generalLedgerSchema>

export const journalPageSchema = z.object({
  generatedAt: z.string(), from: z.string(), to: z.string(), documents: z.array(journalDetailSchema),
  page: num, pageSize: num, totalItems: num, totalPages: num, totalDebits: num, totalCredits: num,
})
export type JournalReportPage = z.infer<typeof journalPageSchema>

const clean = (filter: LedgerFilter) => Object.fromEntries(Object.entries(filter).filter(([, value]) => value !== undefined && value !== ''))

export const getTrialBalance = (filter: LedgerFilter, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/reports/trial-balance', params: clean(filter), signal }, trialBalanceSchema)
export const getGeneralLedger = (filter: LedgerFilter, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/reports/general-ledger', params: clean(filter), signal }, generalLedgerSchema)
export const getAccountActivity = (filter: LedgerFilter, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/reports/account-activity', params: clean(filter), signal }, generalLedgerSchema)
export const getJournalPage = (filter: JournalReportFilter, page: number, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/reports/journal-pages', params: { ...filter, page, pageSize: 100 }, signal }, journalPageSchema)

/** 654 sin tope: recorre todas las páginas del diario y acumula los documentos. */
export async function getWholeJournal(filter: JournalReportFilter, signal?: AbortSignal, progress?: (loaded: number, total: number) => void) {
  const first = await getJournalPage(filter, 1, signal)
  const documents: JournalDetail[] = [...first.documents]
  progress?.(documents.length, first.totalItems)
  for (let page = 2; page <= first.totalPages; page += 1) {
    const next = await getJournalPage(filter, page, signal)
    if (next.totalItems !== first.totalItems || next.totalDebits !== first.totalDebits || next.totalCredits !== first.totalCredits)
      throw new Error('Los asientos cambiaron mientras se preparaba el diario. Vuelve a abrir el reporte.')
    documents.push(...next.documents)
    progress?.(documents.length, first.totalItems)
  }
  return { ...first, documents }
}

/** Valida un filtro de 652/653/655 antes de consultar. */
export function ledgerFilterError(filter: LedgerFilter): string | null {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(filter.from) || !/^\d{4}-\d{2}-\d{2}$/.test(filter.to)) return 'Indica fechas válidas.'
  if (filter.from > filter.to) return 'La fecha inicial no puede ser posterior a la final.'
  if ((filter.accountFrom?.length ?? 0) > 25 || (filter.accountTo?.length ?? 0) > 25) return 'Las cuentas admiten hasta 25 caracteres.'
  if (filter.accountFrom && filter.accountTo && filter.accountFrom > filter.accountTo) return 'La cuenta inicial no puede ser mayor que la final.'
  return null
}

export function ledgerFilterFromParams(params: URLSearchParams, fallback: { from: string; to: string }): LedgerFilter {
  const level = Number(params.get('level'))
  return {
    from: params.get('from') ?? fallback.from, to: params.get('to') ?? fallback.to,
    accountFrom: params.get('accountFrom') || undefined, accountTo: params.get('accountTo') || undefined,
    level: Number.isInteger(level) && level > 0 ? level : undefined,
    includeZero: params.get('includeZero') === 'true', summary: params.get('summary') === 'true',
  }
}

export function ledgerFilterToParams(filter: LedgerFilter) {
  const params = new URLSearchParams({ from: filter.from, to: filter.to })
  if (filter.accountFrom) params.set('accountFrom', filter.accountFrom)
  if (filter.accountTo) params.set('accountTo', filter.accountTo)
  if (filter.level) params.set('level', String(filter.level))
  if (filter.includeZero) params.set('includeZero', 'true')
  if (filter.summary) params.set('summary', 'true')
  return params
}
