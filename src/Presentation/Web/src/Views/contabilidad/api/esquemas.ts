import { z } from 'zod'

// El contrato permite números y su representación decimal, siempre finitos.
const numeroFlexible = z.union([
  z.number().finite(),
  z.string().trim().regex(/^[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?$/),
]).transform((valor) => Number(valor)).pipe(z.number().finite())

// --- Modelos de lectura (reflejan lo que devuelve el API) ---

export const cuentaSchema = z.object({
  codigo: z.string(),
  descripcion: z.string(),
  tipo: numeroFlexible,
  naturaleza: numeroFlexible,
  grupo: numeroFlexible,
  nivel: numeroFlexible,
})

export const tipoAsientoSchema = z.object({
  codigo: z.string(),
  descripcion: z.string(),
})

export const estadoPeriodoSchema = numeroFlexible.pipe(z.number().int())

export const periodoContableSchema = z.object({
  anio: numeroFlexible,
  mes: numeroFlexible,
  descripcion: z.string(),
  fechaInicio: z.string(),
  fechaFin: z.string(),
  estado: estadoPeriodoSchema,
})

export const estadoAsientoSchema = z.union([z.literal(0), z.literal(1)])

export const lineaAsientoSchema = z.object({
  cuenta: z.string(),
  debito: numeroFlexible,
  credito: numeroFlexible,
  orden: numeroFlexible,
})

export const asientoContableSchema = z.object({
  numero: z.string(),
  fecha: z.string(),
  referencia: z.string(),
  concepto: z.string(),
  debitos: numeroFlexible,
  creditos: numeroFlexible,
  estado: estadoAsientoSchema,
})

export const asientoConLineasSchema = z.object({
  entry: asientoContableSchema,
  lines: z.array(lineaAsientoSchema),
})

export const cierreFiscalSchema = z.object({
  periodo: numeroFlexible,
  totalDebitos: numeroFlexible,
  totalCreditos: numeroFlexible,
  saldoFinal: numeroFlexible,
  cuentaCierre: z.string(),
  observaciones: z.string().nullable(),
})

// --- Modelos de escritura (para cuando se agreguen los formularios) ---

export const nuevaLineaAsientoSchema = z.object({
  cuenta: z.string().min(1, 'La cuenta es obligatoria.'),
  debito: z.number().min(0, 'El débito no puede ser negativo.'),
  credito: z.number().min(0, 'El crédito no puede ser negativo.'),
  orden: z.number().int().min(1),
})

export const nuevoAsientoContableSchema = z
  .object({
    fecha: z.string().min(1, 'La fecha es obligatoria.'),
    referencia: z.string().min(1, 'La referencia es obligatoria.'),
    tipoEntrada: z.string().min(1, 'El tipo de asiento es obligatorio.'),
    concepto: z.string().min(1, 'El concepto es obligatorio.'),
    concepto2: z.string().nullable().default(null),
    concepto3: z.string().nullable().default(null),
    numeroNcf: z.string().nullable().default(null),
    codigoUsuario: z.number().int().positive(),
    lineas: z.array(nuevaLineaAsientoSchema).min(1, 'El asiento debe tener al menos una línea.'),
  })
  .refine(
    (datos) => {
      const totalDebitos = datos.lineas.reduce((total, linea) => total + linea.debito, 0)
      const totalCreditos = datos.lineas.reduce((total, linea) => total + linea.credito, 0)
      return totalDebitos === totalCreditos
    },
    { message: 'Los débitos y créditos del asiento no cuadran.', path: ['lineas'] },
  )

export const nuevoCierreFiscalSchema = z.object({
  periodo: z.number().int().positive(),
  codigoUsuario: z.number().int().positive(),
  observaciones: z.string().nullable().default(null),
})

export const respuestaAsientoSchema = z.object({ numeroEntrada: z.string() })
