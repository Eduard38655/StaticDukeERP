import type { RangoFechas } from '../api/tipos'

export function esFechaCivil(valor: string): boolean {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(valor)) return false
  const [anio, mes, dia] = valor.split('-').map(Number)
  if (anio < 1 || mes < 1 || mes > 12 || dia < 1) return false
  const bisiesto = anio % 4 === 0 && (anio % 100 !== 0 || anio % 400 === 0)
  const dias = [31, bisiesto ? 29 : 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31]
  return dia <= dias[mes - 1]
}

export function errorRangoFechas(rango: RangoFechas): string | null {
  if (!esFechaCivil(rango.desde) || !esFechaCivil(rango.hasta)) {
    return 'Selecciona fechas válidas en Desde y Hasta.'
  }
  return rango.desde > rango.hasta ? 'La fecha Desde no puede ser mayor que Hasta.' : null
}

export function rangoMes(fecha: Date): RangoFechas {
  const anio = fecha.getFullYear()
  const mes = fecha.getMonth() + 1
  const prefijo = `${anio.toString().padStart(4, '0')}-${mes.toString().padStart(2, '0')}`
  return { desde: `${prefijo}-01`, hasta: `${prefijo}-${new Date(anio, mes, 0).getDate()}` }
}
