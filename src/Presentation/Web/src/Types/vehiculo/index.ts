import { z } from "zod";
import { vehiculoPaginaSchema, vehiculoSchema } from "@/schema/vehiculoSchema";
export type Vehiculo = z.infer<typeof vehiculoSchema>;
export type PaginaVehiculo = z.infer<typeof vehiculoPaginaSchema>;
