import { api, solicitar } from "@/lib/http";
import { mantenimientoVehiculoPaginaSchema, mantenimientoVehiculoSchema } from "@/schema/mantenimientoVehiculoSchema";
import type { MantenimientoVehiculo, PaginaMantenimientoVehiculo } from "@/Types/mantenimientoVehiculo";
import { z } from "zod";

export type MantenimientoInput = Pick<MantenimientoVehiculo, "codMod" | "anoVeh" | "anoFin" | "codPro" | "canPro" | "codDep">;
export type MantenimientoKey = Pick<MantenimientoInput, "codMod" | "anoVeh" | "anoFin" | "codPro" | "codDep">;
export const productoVehiculoSchema = z.object({ codPro: z.coerce.number(), desPro: z.string(), codDep: z.coerce.number(), desDep: z.string() });
export type ProductoVehiculo = z.infer<typeof productoVehiculoSchema>;
// Una ruta por pantalla legacy: 121 aceites, 122 filtros de aire, 123 filtros de aceite.
export const segmentoMantenimiento: Record<string, string> = { aceite: "aceites", filtros: "filtros-aire", "filtro-aceite": "filtros-aceite" };
export const codigoMantenimiento: Record<string, number> = { aceite: 121, filtros: 122, "filtro-aceite": 123 };
const base = (categoria: string) => `/api/vehiculos/mantenimientos/${segmentoMantenimiento[categoria] ?? categoria}`;
export const getProductosMantenimiento = (categoria: string, signal?: AbortSignal): Promise<ProductoVehiculo[]> => solicitar({ method: "GET", url: `${base(categoria)}/productos`, signal }, productoVehiculoSchema.array());
export const getMantenimientos = (categoria: string, search: string, page: number, pageSize: number, modelId?: number, year?: number, signal?: AbortSignal): Promise<PaginaMantenimientoVehiculo> => solicitar({ method: "GET", url: base(categoria), params: { search, page, pageSize, codMod: modelId || undefined, anio: year || undefined }, signal }, mantenimientoVehiculoPaginaSchema);
export const createMantenimiento = (categoria: string, data: MantenimientoInput): Promise<MantenimientoVehiculo> => solicitar({ method: "POST", url: base(categoria), data: { ...data, anio: data.anoVeh, anioFin: data.anoFin } }, mantenimientoVehiculoSchema);
export const updateMantenimiento = (categoria: string, key: MantenimientoKey, data: MantenimientoInput): Promise<MantenimientoVehiculo> => solicitar({ method: "PUT", url: base(categoria), data: { codModOriginal: key.codMod, anioOriginal: key.anoVeh, anioFinOriginal: key.anoFin, codProOriginal: key.codPro, codDepOriginal: key.codDep, codMod: data.codMod, anio: data.anoVeh, anioFin: data.anoFin, codPro: data.codPro, canPro: data.canPro, codDep: data.codDep } }, mantenimientoVehiculoSchema);
export const deleteMantenimiento = async (categoria: string, key: MantenimientoKey): Promise<void> => { await api.delete(`${base(categoria)}/${key.codMod}/${key.anoVeh}/${key.anoFin}/${key.codPro}/${key.codDep}`); };
