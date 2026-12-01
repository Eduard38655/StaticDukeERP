import { solicitar } from '@/lib/http'
import { z } from 'zod'

export const healthSchema = z.object({ status: z.string() })
export const infoSchema = z.object({ name: z.string(), version: z.string(), environment: z.string(), utcTime: z.string() })
export const obtenerHealth = () => solicitar({ method: 'get', url: '/health/live' }, healthSchema)
export const obtenerInfo = () => solicitar({ method: 'get', url: '/api/system/info' }, infoSchema)
