import { describe, expect, it } from 'vitest'
import { formatAccountingDate } from './accountingReadFormatting'

describe('fecha contable guardada', () => {
  it('conserva el mismo día civil para fecha simple y DateTime sin desplazamiento de zona', () => {
    const expected = new Date('2026-10-23T12:00:00Z').toLocaleDateString('es-DO', { dateStyle: 'medium', timeZone: 'UTC' })
    expect(formatAccountingDate('2026-10-23')).toBe(expected)
    expect(formatAccountingDate('2026-10-23T00:00:00')).toBe(expected)
  })
  it('no convierte una fecha desconocida o inválida en otro día', () => {
    expect(formatAccountingDate('2026-02-29')).toBe('2026-02-29')
    expect(formatAccountingDate('Fecha desconocida')).toBe('Fecha desconocida')
  })
})
