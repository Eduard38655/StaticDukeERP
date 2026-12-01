import { z } from 'zod'
import {
  contextoOperativoSchema,
  configuracionGeneralSchema,
  permisoSchema,
  registroAuditoriaSchema,
  mensajeColaSchema,
} from './esquemas'

export type ContextoOperativo = z.infer<typeof contextoOperativoSchema>
export type ConfiguracionGeneral = z.infer<typeof configuracionGeneralSchema>
export type Permiso = z.infer<typeof permisoSchema>
export type RegistroAuditoria = z.infer<typeof registroAuditoriaSchema>
export type MensajeCola = z.infer<typeof mensajeColaSchema>

export interface RangoAuditoria {
  desde?: string
  hasta?: string
}
