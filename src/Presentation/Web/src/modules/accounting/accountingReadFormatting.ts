import { esFechaCivil } from '@/Views/contabilidad/lib/fechas'

export function formatAccountingDate(value: string): string {
  const civil = value.slice(0, 10)
  if (!esFechaCivil(civil)) return value
  return new Date(`${civil}T12:00:00Z`).toLocaleDateString('es-DO', { dateStyle: 'medium', timeZone: 'UTC' })
}
