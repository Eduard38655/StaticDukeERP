import { z } from "zod";

export const colorSchema = z.object({
  codCol: z.coerce.number(),
  desCol: z.string(),
  nulo: z.coerce.number().default(0),
});

export const coloresSchema = z.array(colorSchema);

export const colorPaginaSchema = z.object({
  items: z.array(colorSchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});
