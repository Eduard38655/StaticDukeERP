import { z } from "zod";
import { cicloCambioPaginaSchema, cicloCambioSchema } from "@/schema/cicloCambioSchema";
export type CicloCambio = z.infer<typeof cicloCambioSchema>;
export type PaginaCicloCambio = z.infer<typeof cicloCambioPaginaSchema>;
