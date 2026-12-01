import { z } from "zod";

export const vehiculoSchema = z.object({
  codVeh: z.coerce.number(),
  plaVeh: z.string(),
  codMar: z.coerce.number(),
  codMod: z.coerce.number(),
  codCol: z.coerce.number(),
  anoVeh: z.coerce.number(),
  codCli: z.coerce.number(),
  nulo: z.coerce.number(),
  desVeh: z.string(),
  kmsCam: z.coerce.number(),
  tieCam: z.coerce.number(),
  tipCam: z.coerce.number().nullable(),
  alerta: z.coerce.number().nullable(),
  desMar: z.string(),
  desMod: z.string(),
  desCol: z.string(),
  nomCli: z.string(),
});

export const vehiculoPaginaSchema = z.object({
  items: z.array(vehiculoSchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});
