import { describe, expect, it } from 'vitest'
import { errorRangoFechas, esFechaCivil, rangoMes } from './fechas'

describe('fechas civiles contables', () => {
  it.each(['', '2026-2-01', '2026-02-29', '1900-02-29', '2026-04-31', '2026-00-01', '2026-13-01', '0000-01-01', '2026-10-01T00:00:00'])('rechaza fecha inválida %j', (fecha) => {
    expect(esFechaCivil(fecha)).toBe(false)
  })
  it.each(['2000-02-29', '2024-02-29', '2026-10-31'])('acepta fecha real %s', (fecha) => {
    expect(esFechaCivil(fecha)).toBe(true)
  })
  it('acepta un solo día y rechaza un rango invertido', () => {
    expect(errorRangoFechas({ desde: '2026-10-23', hasta: '2026-10-23' })).toBeNull()
    expect(errorRangoFechas({ desde: '2026-10-24', hasta: '2026-10-23' })).toContain('mayor')
  })
  it('obtiene límites civiles de meses de distinta duración', () => {
    expect(rangoMes(new Date(2024, 1, 10))).toEqual({ desde: '2024-02-01', hasta: '2024-02-29' })
    expect(rangoMes(new Date(2026, 11, 31))).toEqual({ desde: '2026-12-01', hasta: '2026-12-31' })
  })
})
