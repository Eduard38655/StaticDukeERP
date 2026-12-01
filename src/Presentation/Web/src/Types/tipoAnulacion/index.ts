import { z } from "zod";
import {
  tipoAnulacionPaginaSchema,
  tipoAnulacionSchema,
} from "@/schema/tipoAnulacionSchema";

export type TipoAnulacion = z.infer<typeof tipoAnulacionSchema>;
export type PaginaTipoAnulacion = z.infer<typeof tipoAnulacionPaginaSchema>;
