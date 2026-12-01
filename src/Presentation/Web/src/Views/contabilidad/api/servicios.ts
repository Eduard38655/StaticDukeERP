import { solicitar } from '@/lib/http'
import { cuentaSchema, tipoAsientoSchema, periodoContableSchema, asientoConLineasSchema, nuevoAsientoContableSchema, nuevoCierreFiscalSchema, respuestaAsientoSchema, cierreFiscalSchema } from './esquemas'
import type { RangoFechas, NuevoAsientoContable, NuevoCierreFiscal } from './tipos'

export const obtenerCuentas = () => solicitar({ method: 'get', url: '/api/accounting/accounts' }, cuentaSchema.array())
export const obtenerTiposAsiento = () => solicitar({ method: 'get', url: '/api/accounting/entry-types' }, tipoAsientoSchema.array())
export const obtenerPeriodosContables = () => solicitar({ method: 'get', url: '/api/accounting/periods' }, periodoContableSchema.array())
export const obtenerAsientosContables = (rango: RangoFechas) => solicitar({ method: 'get', url: '/api/accounting/journal-entries', params: rango }, asientoConLineasSchema.array())
export function crearAsientoContable(datos: NuevoAsientoContable) { return solicitar({ method: 'post', url: '/api/accounting/journal-entries', data: nuevoAsientoContableSchema.parse(datos) }, respuestaAsientoSchema) }
export function crearCierreFiscal(datos: NuevoCierreFiscal) { return solicitar({ method: 'post', url: '/api/accounting/fiscal-closes', data: nuevoCierreFiscalSchema.parse(datos) }, cierreFiscalSchema) }
