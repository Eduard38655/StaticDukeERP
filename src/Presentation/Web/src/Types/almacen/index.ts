import { almacenPaginaSchema, almacenSchema } from "@/schema/almacenSchema";
import { z } from "zod";

export type Almacen = z.infer<typeof almacenSchema>;
export type PaginaAlmacen = z.infer<typeof almacenPaginaSchema>;
