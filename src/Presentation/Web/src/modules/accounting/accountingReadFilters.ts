import { errorRangoFechas } from '@/Views/contabilidad/lib/fechas'
import type { JournalReportFilter } from './accountingReadApi'

export function journalFilterError(filter: JournalReportFilter): string | null {
  const error = errorRangoFechas({ desde: filter.from, hasta: filter.to })
  if (error) return error
  if (Number(filter.from.slice(0, 4)) < 1753 || Number(filter.to.slice(0, 4)) > 9998) return 'Usa fechas entre los años 1753 y 9998.'
  return null
}

export function fiscalYearError(year: string): string | null {
  return year && (!/^\d{4}$/.test(year) || Number(year) < 1753 || Number(year) > 9998)
    ? 'Indica un año entre 1753 y 9998, o deja el campo vacío.'
    : null
}
