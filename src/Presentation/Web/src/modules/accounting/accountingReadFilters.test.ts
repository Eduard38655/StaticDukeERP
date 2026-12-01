import { describe, expect, it } from 'vitest'
import { fiscalYearError, journalFilterError } from './accountingReadFilters'

describe('filtros de lectura contables', () => {
  const filter = { from: '2026-10-01', to: '2026-10-31', status: 'all' as const, page: 1, pageSize: 25 }
  it('acepta rango civil y rechaza fechas imposibles e invertidas', () => {
    expect(journalFilterError(filter)).toBeNull()
    expect(journalFilterError({ ...filter, from: '2026-02-29' })).not.toBeNull()
    expect(journalFilterError({ ...filter, from: '2026-11-01' })).not.toBeNull()
    expect(journalFilterError({ ...filter, from: '' })).not.toBeNull()
  })
  it('respeta los límites de año publicados', () => {
    expect(journalFilterError({ ...filter, from: '1752-12-31' })).not.toBeNull()
    expect(journalFilterError({ ...filter, to: '9999-01-01' })).not.toBeNull()
    expect(fiscalYearError('1753')).toBeNull()
    expect(fiscalYearError('9998')).toBeNull()
    expect(fiscalYearError('')).toBeNull()
    expect(fiscalYearError('2e03')).not.toBeNull()
    expect(fiscalYearError('1752')).not.toBeNull()
    expect(fiscalYearError('9999')).not.toBeNull()
  })
})
