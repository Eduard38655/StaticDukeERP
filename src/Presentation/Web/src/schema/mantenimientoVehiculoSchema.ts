import { z } from "zod";

export const mantenimientoVehiculoSchema = z.object({
  codMod: z.coerce.number(), anoVeh: z.coerce.number(), anoFin: z.coerce.number(), codPro: z.coerce.number(),
  canPro: z.coerce.number(), codDep: z.coerce.number(), desMod: z.string(), desPro: z.string(), desDep: z.string(), categoria: z.string(),
});
export const mantenimientoVehiculoPaginaSchema = z.object({ items: z.array(mantenimientoVehiculoSchema), page: z.coerce.number(), pageSize: z.coerce.number(), totalItems: z.coerce.number(), totalPages: z.coerce.number() });
