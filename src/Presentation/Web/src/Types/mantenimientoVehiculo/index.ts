import { z } from "zod";
import { mantenimientoVehiculoPaginaSchema, mantenimientoVehiculoSchema } from "@/schema/mantenimientoVehiculoSchema";
export type MantenimientoVehiculo = z.infer<typeof mantenimientoVehiculoSchema>;
export type PaginaMantenimientoVehiculo = z.infer<typeof mantenimientoVehiculoPaginaSchema>;
