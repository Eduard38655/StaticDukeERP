import { z } from "zod";

export const tipoAnulacionSchema = z.object({
  codTip: z.coerce.number(),
  destip: z.string(),
  nulo: z.coerce.number().default(0),
});

export const tiposAnulacionSchema = z.array(tipoAnulacionSchema);

export const tipoAnulacionPaginaSchema = z.object({
  items: z.array(tipoAnulacionSchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});
