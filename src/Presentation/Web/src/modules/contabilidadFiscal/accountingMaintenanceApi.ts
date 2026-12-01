import { z } from 'zod'
import { solicitar } from '@/lib/http'

const num = z.coerce.number().pipe(z.number().finite())
const empty = z.unknown()

// ---------- 600 Catálogo ----------
export interface AccountForm {
  code: string
  description: string
  parentCode: string
  type: 1 | 2
  nature: 1 | 2
  initialDebits: string
  initialCredits: string
}

const money = /^\d{1,16}(?:\.\d{1,2})?$/

/** Mismas reglas que AccountingMaintenanceService (la API revalida). */
export function accountFormError(form: AccountForm): string | null {
  const code = form.code.trim()
  const parent = form.parentCode.trim()
  if (!/^\d[\d.]{0,24}$/.test(code)) return 'El código admite dígitos y puntos (máximo 25) y empieza por el dígito del grupo.'
  if (!form.description.trim() || form.description.trim().length > 70) return 'La descripción es obligatoria (máximo 70 caracteres).'
  if (parent === code) return 'La cuenta control no puede ser la misma cuenta.'
  if (parent && !code.startsWith(parent)) return 'El código debe comenzar con el código de su cuenta control.'
  if ((form.initialDebits.trim() && !money.test(form.initialDebits.trim())) || (form.initialCredits.trim() && !money.test(form.initialCredits.trim())))
    return 'Los saldos iniciales admiten hasta dos decimales.'
  return null
}

export const accountRequest = (form: AccountForm) => ({
  codigo: form.code.trim(), descripcion: form.description.trim(), cuentaControl: form.parentCode.trim(),
  tipo: form.type, naturaleza: form.nature,
  debitoInicial: Number(form.initialDebits.trim() || 0), creditoInicial: Number(form.initialCredits.trim() || 0),
})

export const createAccount = (form: AccountForm) => solicitar({ method: 'POST', url: '/api/accounting/accounts', data: accountRequest(form) }, empty)
export const updateAccount = (form: AccountForm) =>
  solicitar({ method: 'PUT', url: `/api/accounting/accounts/${encodeURIComponent(form.code.trim())}`, data: accountRequest(form) }, empty)
export const cancelAccount = (code: string) => solicitar({ method: 'POST', url: `/api/accounting/accounts/${encodeURIComponent(code)}/cancel` }, empty)
export const updateAccountLevels = () =>
  solicitar({ method: 'POST', url: '/api/accounting/accounts/update-levels' }, z.object({ updated: num, unreachable: num }))

// ---------- 601 Tipos ----------
export interface EntryTypeForm { code: string; description: string; allowEdit: boolean; order: string }

export function entryTypeFormError(form: EntryTypeForm): string | null {
  if (!/^[A-Za-z0-9]{2}$/.test(form.code.trim())) return 'El código debe tener dos letras o dígitos.'
  if (!form.description.trim() || form.description.trim().length > 70) return 'La descripción es obligatoria (máximo 70 caracteres).'
  if (!/^\d{1,3}$/.test(form.order.trim() || '0')) return 'El orden debe estar entre 0 y 999.'
  return null
}

const typeRequest = (form: EntryTypeForm) => ({
  codigo: form.code.trim().toUpperCase(), descripcion: form.description.trim(), permiteModificar: form.allowEdit, orden: Number(form.order.trim() || 0),
})
export const createEntryType = (form: EntryTypeForm) => solicitar({ method: 'POST', url: '/api/accounting/entry-types', data: typeRequest(form) }, empty)
export const updateEntryType = (form: EntryTypeForm) =>
  solicitar({ method: 'PUT', url: `/api/accounting/entry-types/${encodeURIComponent(form.code.trim().toUpperCase())}`, data: typeRequest(form) }, empty)
export const cancelEntryType = (code: string) => solicitar({ method: 'POST', url: `/api/accounting/entry-types/${encodeURIComponent(code)}/cancel` }, empty)

// ---------- 602 / 629 Períodos ----------
export const periodMonthSchema = z.object({
  number: num, order: num, description: z.string(), startDate: z.string(), endDate: z.string(), status: num,
})
export type PeriodMonth = z.infer<typeof periodMonthSchema>

export const getPeriodMonths = (signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/period-months', signal }, periodMonthSchema.array())
export const previewPeriod = (numero: number, fechaInicial: string) =>
  solicitar({ method: 'POST', url: '/api/accounting/periods/preview', data: { numero, fechaInicial } }, periodMonthSchema.array())
export const generatePeriod = (numero: number, fechaInicial: string) =>
  solicitar({ method: 'POST', url: '/api/accounting/periods', data: { numero, fechaInicial } }, empty)
export const deletePeriod = (numero: number) => solicitar({ method: 'DELETE', url: `/api/accounting/periods/${numero}` }, empty)
export const closeMonth = (numero: number, orden: number) =>
  solicitar({ method: 'POST', url: `/api/accounting/periods/${numero}/months/${orden}/close` }, empty)
export const reopenMonth = (numero: number, orden: number) =>
  solicitar({ method: 'POST', url: `/api/accounting/periods/${numero}/months/${orden}/reopen` }, empty)

/** Agrupa las filas por número de período, en orden. */
export function groupPeriods(months: PeriodMonth[]) {
  const groups = new Map<number, PeriodMonth[]>()
  for (const month of months) groups.set(month.number, [...(groups.get(month.number) ?? []), month])
  return [...groups.entries()].sort((a, b) => b[0] - a[0]).map(([number, items]) => ({ number, months: items.sort((a, b) => a.order - b.order) }))
}

/** Siguiente mes que puede cerrarse (en orden) y último que puede reabrirse. */
export function monthActions(months: PeriodMonth[]) {
  const nextToClose = months.find((month) => month.status === 0)
  const closed = months.filter((month) => month.status === 1)
  const lastClosed = closed.length ? closed[closed.length - 1] : undefined
  const ordered = !nextToClose || months.filter((month) => month.order < nextToClose.order).every((month) => month.status === 1)
  return { nextToClose: ordered ? nextToClose : undefined, lastClosed }
}

// ---------- 630 / 632 / 633 ----------
export const closingPreviewSchema = z.object({
  period: num, startDate: z.string().nullable(), endDate: z.string().nullable(), closingAccount: z.string(),
  lines: z.array(z.object({ accountCode: z.string(), description: z.string(), group: num, debit: num, credit: num })),
  totalDebits: num, totalCredits: num, difference: num, openMonths: num, alreadyClosed: z.boolean(), blockers: z.array(z.string()),
})
export type ClosingPreview = z.infer<typeof closingPreviewSchema>
export const getClosingPreview = (period: number, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/closing-preview', params: { period }, signal }, closingPreviewSchema)

export const openingBalanceSchema = z.object({
  lines: z.array(z.object({ accountCode: z.string(), description: z.string(), debit: num, credit: num })),
  totalDebits: num, totalCredits: num, existingOpeningEntries: num,
})
export type OpeningBalance = z.infer<typeof openingBalanceSchema>
export const getOpeningBalance = (signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/opening-balance', signal }, openingBalanceSchema)
export const postOpeningBalance = (fecha: string, concepto: string) =>
  solicitar({ method: 'POST', url: '/api/accounting/opening-balance', data: { fecha: `${fecha}T00:00:00`, concepto } }, z.object({ numeroEntrada: z.string() }))

export const pendingPostingSchema = z.object({ source: z.string(), description: z.string(), date: z.string(), documents: num, amount: num })
export type PendingPosting = z.infer<typeof pendingPostingSchema>
export const getPendingPostings = (from: string, to: string, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/pending-postings', params: { from, to }, signal }, pendingPostingSchema.array())
