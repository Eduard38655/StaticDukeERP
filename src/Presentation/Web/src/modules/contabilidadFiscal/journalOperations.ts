import { z } from 'zod'
import { solicitar } from '@/lib/http'

/** Línea editable de un asiento: importes como texto para validar centavos exactos. */
export interface EditableLine { account: string; debit: string; credit: string }

export interface JournalEditInput {
  date: string
  reference: string
  concept: string
  concept2: string
  concept3: string
  ncf: string
  lines: EditableLine[]
}

export function toCents(value: string): bigint | null {
  const text = value.trim()
  if (text === '') return 0n
  const match = text.match(/^(\d{1,16})(?:\.(\d{1,2}))?$/)
  if (!match) return null
  return BigInt(match[1]) * 100n + BigInt((match[2] ?? '').padEnd(2, '0'))
}

export function centsText(value: bigint): string {
  const negative = value < 0n
  const abs = negative ? -value : value
  const units = (abs / 100n).toString().replace(/\B(?=(\d{3})+(?!\d))/g, ',')
  return `${negative ? '-' : ''}${units}.${(abs % 100n).toString().padStart(2, '0')}`
}

export function lineTotals(lines: EditableLine[]) {
  let debits = 0n
  let credits = 0n
  let invalid = false
  for (const line of lines) {
    const debit = toCents(line.debit)
    const credit = toCents(line.credit)
    if (debit === null || credit === null || (debit > 0n && credit > 0n)) { invalid = true; continue }
    debits += debit
    credits += credit
  }
  return { debits, credits, invalid }
}

/** Mismas reglas que JournalEntryRules en la API (se revalidan en el servidor). */
export function validateJournalEdit(input: JournalEditInput): string | null {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(input.date)) return 'Indica una fecha válida.'
  if (!input.concept.trim()) return 'El concepto es obligatorio.'
  if (input.reference.trim().length > 15 || input.concept.trim().length > 70 || input.concept2.trim().length > 100
    || input.concept3.trim().length > 100 || input.ncf.trim().length > 19) return 'Uno o más campos exceden el límite aceptado por contabilidad.'
  if (input.lines.length === 0) return 'Agrega al menos un renglón.'
  if (input.lines.some((line) => !line.account || line.account.length > 25)) return 'Selecciona una cuenta para cada renglón.'
  const totals = lineTotals(input.lines)
  if (totals.invalid) return 'Cada renglón lleva un débito o un crédito (no ambos) con máximo dos decimales.'
  if (input.lines.some((line) => (toCents(line.debit) ?? 0n) === 0n && (toCents(line.credit) ?? 0n) === 0n)) return 'Hay renglones sin importe.'
  if (totals.debits <= 0n || totals.debits !== totals.credits) return 'Los débitos y créditos deben cuadrar y ser mayores que cero.'
  return null
}

export function toUpdateRequest(input: JournalEditInput) {
  return {
    fecha: `${input.date}T00:00:00`,
    referencia: input.reference.trim(),
    concepto: input.concept.trim(),
    concepto2: input.concept2.trim() || null,
    concepto3: input.concept3.trim() || null,
    numeroNcf: input.ncf.trim() || null,
    lineas: input.lines.map((line, index) => ({
      cuenta: line.account,
      debito: Number(line.debit || 0),
      credito: Number(line.credit || 0),
      orden: index + 1,
    })),
  }
}

const updatedSchema = z.object({ numeroEntrada: z.string() })

export const updateJournalEntry = (number: string, input: JournalEditInput) =>
  solicitar({ method: 'PUT', url: `/api/accounting/journal-entries/${encodeURIComponent(number)}`, data: toUpdateRequest(input) }, updatedSchema)

export const cancelJournalEntry = (number: string, reason: string) =>
  solicitar({ method: 'POST', url: `/api/accounting/journal-entries/${encodeURIComponent(number)}/cancel`, data: { motivo: reason.trim() } }, z.unknown())
