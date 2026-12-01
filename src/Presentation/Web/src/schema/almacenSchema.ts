import { z } from "zod";

export const almacenSchema = z.object({
  codAlm: z.coerce.number(),
  desAlm: z.string(),
  nulo: z.coerce.number().default(0),
});

export const almacenesSchema = z.array(almacenSchema);

export const almacenPaginaSchema = z.object({
  items: z.array(almacenSchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});
