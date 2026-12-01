import { api, solicitar } from "@/lib/http";
import { vehiculoPaginaSchema, vehiculoSchema } from "@/schema/vehiculoSchema";
import type { PaginaVehiculo, Vehiculo } from "@/Types/vehiculo";

export type VehiculoInput = Omit<Vehiculo, "codVeh" | "desMar" | "desMod" | "desCol" | "nomCli">;
export const getVehiculos = (search: string, page: number, pageSize: number, signal?: AbortSignal): Promise<PaginaVehiculo> => solicitar({ method: "GET", url: "/api/vehiculos", params: { search, page, pageSize }, signal }, vehiculoPaginaSchema);
export const getVehiculo = (id: number, signal?: AbortSignal): Promise<Vehiculo> => solicitar({ method: "GET", url: `/api/vehiculos/${id}`, signal }, vehiculoSchema);
export const createVehiculo = (data: VehiculoInput): Promise<Vehiculo> => solicitar({ method: "POST", url: "/api/vehiculos", data }, vehiculoSchema);
export const updateVehiculo = (id: number, data: VehiculoInput): Promise<Vehiculo> => solicitar({ method: "PUT", url: `/api/vehiculos/${id}`, data }, vehiculoSchema);
export const deleteVehiculo = async (id: number): Promise<void> => { await api.delete(`/api/vehiculos/${id}`); };
