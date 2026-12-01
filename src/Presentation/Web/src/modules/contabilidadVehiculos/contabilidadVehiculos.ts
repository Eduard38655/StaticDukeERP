import type { PostingPreview, RuleLabel } from './postingApi'

/** Clases con regla de pase reconstruida (633). El resto registra su asiento con el propio documento. */
export const POSTABLE_CLASSES = ['VE', 'CP', 'IG', 'DV'] as const

export const isPostableClass = (source: string) => (POSTABLE_CLASSES as readonly string[]).includes(source.trim().toUpperCase())

export const ruleLabelText = (label: RuleLabel) => (label === 0 ? 'Confirmada' : 'Inferida')

/**
 * Motivo por el que no se puede enviar el pase, o null si se puede. Repite las guardas de la API para no enviar
 * peticiones que fallarán; la API vuelve a validar todo bajo bloqueo.
 */
export function postingSubmitError(preview: PostingPreview | null, acceptInferred: boolean, confirmed: boolean): string | null {
  if (!preview) return 'Calcule primero la vista previa del asiento.'
  if (preview.blockers.length) return 'El asiento tiene bloqueos: corríjalos antes de postear.'
  if (preview.documents <= 0) return 'No hay documentos pendientes de pase en esa fecha.'
  if (Math.round(preview.totalDebits * 100) !== Math.round(preview.totalCredits * 100)) return 'El asiento no cuadra.'
  if (preview.hasInferredRules && !acceptInferred) return 'Acepte las reglas inferidas marcadas en el asiento.'
  if (!confirmed) return 'Confirme que desea postear el asiento.'
  return null
}

const isoDate = /^\d{4}-\d{2}-\d{2}$/

/** Filtro del estado de resultados: fechas válidas, desde ≤ hasta, máximo 10 años y nivel 1–20 (igual que la balanza). */
export function incomeFilterError(from: string, to: string, level: number): string | null {
  if (!isoDate.test(from) || !isoDate.test(to)) return 'Indique las fechas desde y hasta.'
  if (from > to) return 'La fecha desde no puede ser posterior a la fecha hasta.'
  const days = (Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86_400_000
  if (days > 3660) return 'El rango máximo es de 10 años.'
  return levelError(level)
}

export function balanceFilterError(asOf: string, level: number): string | null {
  if (!isoDate.test(asOf)) return 'Indique la fecha de corte.'
  return levelError(level)
}

const levelError = (level: number) => (Number.isInteger(level) && level >= 1 && level <= 20 ? null : 'El nivel debe estar entre 1 y 20.')

/** Parámetros de la URL de impresión de estados financieros. */
export function statementParams(params: URLSearchParams, today: string) {
  const level = Number(params.get('level') ?? 3)
  return {
    from: params.get('from') ?? `${today.slice(0, 4)}-01-01`,
    to: params.get('to') ?? today,
    asOf: params.get('asOf') ?? today,
    level: Number.isFinite(level) ? level : 3,
  }
}

// ---------------- SPEC 15 vehículos ----------------

/** 0 fecha registrada en la factura · 1 tiempo del vehículo · 2 ciclo de cambio (inferido). */
export const alertCriterionText = (criterion: number) =>
  criterion === 0 ? 'Fecha registrada en la factura' : criterion === 1 ? 'Tiempo configurado en el vehículo' : 'Ciclo de cambio (inferido)'

export function dueText(daysRemaining: number): string {
  if (daysRemaining === 0) return 'Vence hoy'
  if (daysRemaining > 0) return `Vence en ${daysRemaining} ${daysRemaining === 1 ? 'día' : 'días'}`
  const late = -daysRemaining
  return `Vencido hace ${late} ${late === 1 ? 'día' : 'días'}`
}

export function alertFilterError(days: number, overdueDays: number, search: string): string | null {
  if (!Number.isInteger(days) || days < 0 || days > 365) return 'Los días de anticipación van de 0 a 365.'
  if (!Number.isInteger(overdueDays) || overdueDays < 0 || overdueDays > 730) return 'Los días de atraso van de 0 a 730.'
  if (search.trim().length > 40) return 'La búsqueda admite hasta 40 caracteres.'
  return null
}
