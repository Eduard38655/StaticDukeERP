import { z } from "zod";
import {
  marcaVehiculoPaginaSchema,
  marcaVehiculoSchema,
} from "@/schema/marcaVehiculoSchema";

export type MarcaVehiculo = z.infer<typeof marcaVehiculoSchema>;
export type PaginaMarcaVehiculo = z.infer<typeof marcaVehiculoPaginaSchema>;
