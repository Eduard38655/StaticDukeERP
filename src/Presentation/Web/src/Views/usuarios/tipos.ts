import { z } from 'zod'
import { credencialesSchema, sesionSchema } from './esquemas'

export type Credenciales = z.infer<typeof credencialesSchema>
export type Sesion = z.infer<typeof sesionSchema>
