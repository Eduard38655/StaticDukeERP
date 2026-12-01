import { z } from 'zod'

/**
 * Los campos numéricos que expone el API llegan tipados como `number | string`
 * (Orval los infiere así por el patrón de decimales/enteros de OpenAPI). Este
 * esquema los normaliza siempre a `number`.
 */
const numeroFlexible = z.union([z.number(), z.string()]).transform((valor) => Number(valor))

export const contextoOperativoSchema = z.object({
  usuario: z.string(),
  sucursal: z.string(),
  terminal: z.string(),
  moneda: z.string().nullable(),
  validado: z.boolean(),
})

export const configuracionGeneralSchema = z.object({
  empresa: z.string(),
  monedaBase: z.string(),
  tasaDolar: numeroFlexible,
})

export const permisoSchema = z.object({
  programa: z.string(),
  consultar: z.boolean(),
  crear: z.boolean(),
  modificar: z.boolean(),
  cancelar: z.boolean(),
  imprimir: z.boolean(),
})

export const registroAuditoriaSchema = z.object({
  usuario: z.string(),
  operacion: z.string(),
  entidad: z.string(),
  fecha: z.string(),
  resultado: z.string(),
})

export const mensajeColaSchema = z.object({
  destinatario: z.string(),
  asunto: z.string(),
  estado: z.string(),
  intentos: numeroFlexible,
  error: z.string().nullable(),
})
