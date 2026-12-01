import { z } from "zod";

export const cicloCambioSchema = z.object({ codCam: z.coerce.number(), desCam: z.string(), kmsCam: z.coerce.number(), milCam: z.coerce.number(), tieCam: z.coerce.number(), nulo: z.coerce.number() });
export const cicloCambioPaginaSchema = z.object({ items: z.array(cicloCambioSchema), page: z.coerce.number(), pageSize: z.coerce.number(), totalItems: z.coerce.number(), totalPages: z.coerce.number() });
