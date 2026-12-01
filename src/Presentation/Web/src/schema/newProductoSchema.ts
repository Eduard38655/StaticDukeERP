import { z } from "zod";

// =========================================================
// FORMULARIO - NUEVO PRODUCTO
// =========================================================

export const newProductoInsert = z.object({
  despro: z
    .string()
    .trim()
    .min(1, "La descripción es obligatoria")
    .max(200, "La descripción no puede superar los 200 caracteres"),

  exipro: z
    .number()
    .finite("La existencia debe ser un número válido")
    .min(0, "La existencia no puede ser negativa"),

  cospro: z
    .number()
    .finite("El costo debe ser un número válido")
    .min(0, "El costo no puede ser negativo"),

  refpro: z
    .string()
    .trim()
    .max(50, "La referencia no puede superar los 50 caracteres"),

  barpro: z
    .string()
    .trim()
    .max(50, "El código de barras no puede superar los 50 caracteres"),

  coduni: z
    .number()
    .int("La unidad debe ser un entero")
    .positive("Seleccione una unidad"),

  codmar: z
    .number()
    .int("La marca debe ser un entero")
    .positive("Seleccione una marca"),

  coddep: z
    .number()
    .int("El departamento debe ser un entero")
    .positive("Seleccione un departamento"),

  maxpro: z
    .number()
    .int("El máximo debe ser un entero")
    .min(0, "El máximo no puede ser negativo"),

  minpro: z
    .number()
    .int("El mínimo debe ser un entero")
    .min(0, "El mínimo no puede ser negativo"),

  tippro: z
    .number()
    .int("El tipo debe ser un entero")
    .min(0, "El tipo de producto no puede ser negativo"),

  codusu: z
    .number()
    .int("El usuario debe ser un entero")
    .positive("Seleccione un usuario"),

  codsup: z
    .number()
    .int("El suplidor debe ser un entero")
    .positive("Seleccione un suplidor"),

  locpro: z
    .string()
    .trim()
    .max(100, "La ubicación no puede superar los 100 caracteres"),

  itbpro: z
    .number()
    .int("El ITBIS debe ser un entero")
    .min(0, "El ITBIS no puede ser negativo"),
});

export type NewProductoValidaciones = z.infer<typeof newProductoInsert>;

// =========================================================
// REQUEST POST
// =========================================================

export const guardarProductoSchema = z.object({
  desPro: z.string(),

  exiPro: z.number(),

  cosPro: z.number(),

  refPro: z.string(),

  barPro: z.string(),

  codUni: z.number(),

  codMar: z.number(),

  codDep: z.number(),

  maxPro: z.number(),

  minPro: z.number(),

  tipPro: z.number(),

  codUsu: z.number(),

  codSup: z.number(),

  locPro: z.string(),

  itbPro: z.number(),
});

export type GuardarProducto = z.infer<typeof guardarProductoSchema>;
