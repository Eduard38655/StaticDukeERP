import { z } from 'zod'
import {
  cuentaSchema,
  tipoAsientoSchema,
  periodoContableSchema,
  lineaAsientoSchema,
  asientoContableSchema,
  asientoConLineasSchema,
  cierreFiscalSchema,
  nuevaLineaAsientoSchema,
  nuevoAsientoContableSchema,
  nuevoCierreFiscalSchema,
} from './esquemas'

export type Cuenta = z.infer<typeof cuentaSchema>
export type TipoAsiento = z.infer<typeof tipoAsientoSchema>
export type PeriodoContable = z.infer<typeof periodoContableSchema>
export type LineaAsiento = z.infer<typeof lineaAsientoSchema>
export type AsientoContable = z.infer<typeof asientoContableSchema>
export type AsientoConLineas = z.infer<typeof asientoConLineasSchema>
export type CierreFiscal = z.infer<typeof cierreFiscalSchema>

export type NuevaLineaAsiento = z.infer<typeof nuevaLineaAsientoSchema>
export type NuevoAsientoContable = z.infer<typeof nuevoAsientoContableSchema>
export type NuevoCierreFiscal = z.infer<typeof nuevoCierreFiscalSchema>

export interface RangoFechas {
  desde: string
  hasta: string
}
