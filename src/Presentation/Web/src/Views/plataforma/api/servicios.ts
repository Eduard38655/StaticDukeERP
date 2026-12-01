import { solicitar } from '@/lib/http'
import { contextoOperativoSchema, configuracionGeneralSchema, permisoSchema, registroAuditoriaSchema, mensajeColaSchema } from './esquemas'
import type { RangoAuditoria } from './tipos'

export const obtenerContexto = () => solicitar({ method: 'get', url: '/api/platform/context' }, contextoOperativoSchema)
export const obtenerConfiguracion = () => solicitar({ method: 'get', url: '/api/platform/configuration' }, configuracionGeneralSchema)
export const obtenerPermisos = () => solicitar({ method: 'get', url: '/api/platform/permissions' }, permisoSchema.array())
export const obtenerAuditoria = (rango: RangoAuditoria) => solicitar({ method: 'get', url: '/api/platform/audit', params: rango }, registroAuditoriaSchema.array())
export const obtenerMensajes = () => solicitar({ method: 'get', url: '/api/platform/messages' }, mensajeColaSchema.array())
