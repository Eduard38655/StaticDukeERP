import { z } from "zod";

export const marcaVehiculoSchema = z.object({
  codMar: z.coerce.number(),
  desMar: z.string(),
  nulo: z.coerce.number().default(0),
});

export const marcaVehiculoPaginaSchema = z.object({
  items: z.array(marcaVehiculoSchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});
