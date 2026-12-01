import { z } from "zod";
import { colorPaginaSchema, colorSchema } from "@/schema/colorSchema";

export type Color = z.infer<typeof colorSchema>;
export type PaginaColor = z.infer<typeof colorPaginaSchema>;
