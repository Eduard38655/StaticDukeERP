import { z } from "zod";

export const modeloSchema = z.object({
  codMar: z.coerce.number(),
  codMod: z.coerce.number(),
  desMod: z.string(),
  nulo: z.coerce.number().default(0),
  desMar: z.string(),
});

export const modelosSchema = z.array(modeloSchema);

export const modeloPaginaSchema = z.object({
  items: z.array(modeloSchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});

export const modeloMarcaSchema = z.object({
  codMar: z.coerce.number(),
  desMar: z.string(),
});

export const modeloMarcasSchema = z.array(modeloMarcaSchema);

