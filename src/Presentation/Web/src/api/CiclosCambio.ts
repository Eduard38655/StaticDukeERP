import { api, solicitar } from "@/lib/http";
import { cicloCambioPaginaSchema, cicloCambioSchema } from "@/schema/cicloCambioSchema";
import type { CicloCambio, PaginaCicloCambio } from "@/Types/cicloCambio";
export type CicloInput = Pick<CicloCambio, "desCam" | "kmsCam" | "milCam" | "tieCam" | "nulo">;
export const getCiclosCambio = (search: string, page: number, pageSize: number, signal?: AbortSignal): Promise<PaginaCicloCambio> => solicitar({ method: "GET", url: "/api/vehiculos/ciclos-cambio", params: { search, page, pageSize }, signal }, cicloCambioPaginaSchema);
export const createCicloCambio = (data: CicloInput): Promise<CicloCambio> => solicitar({ method: "POST", url: "/api/vehiculos/ciclos-cambio", data }, cicloCambioSchema);
export const updateCicloCambio = (id: number, data: CicloInput): Promise<CicloCambio> => solicitar({ method: "PUT", url: `/api/vehiculos/ciclos-cambio/${id}`, data }, cicloCambioSchema);
export const deleteCicloCambio = async (id: number): Promise<void> => { await api.delete(`/api/vehiculos/ciclos-cambio/${id}`); };
