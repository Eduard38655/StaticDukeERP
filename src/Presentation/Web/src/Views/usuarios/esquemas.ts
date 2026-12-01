import { z } from 'zod'

export const credencialesSchema = z.object({
  username: z.string().min(1, 'El usuario es obligatorio.').max(100),
  password: z.string().min(1, 'La clave es obligatoria.').max(128),
})

export const accessGrantSchema = z.object({
  code: z.number().int(), description: z.string(), consult: z.boolean(), create: z.boolean(),
  modify: z.boolean(), cancel: z.boolean(), print: z.boolean(),
})

export const sesionSchema = z.object({
  employeeCode: z.number().int().positive(), username: z.string(), displayName: z.string(),
  mustChangePassword: z.boolean(), expiresAt: z.string().datetime({ offset: true }),
  permissions: accessGrantSchema.array(),
})

export const errorLoginSchema = z.object({ message: z.string() })
