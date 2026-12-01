import { z } from "zod";
import {
  modeloMarcaSchema,
  modeloPaginaSchema,
  modeloSchema,
} from "@/schema/modeloSchema";

export type Modelo = z.infer<typeof modeloSchema>;
export type PaginaModelo = z.infer<typeof modeloPaginaSchema>;
export type ModeloMarca = z.infer<typeof modeloMarcaSchema>;
