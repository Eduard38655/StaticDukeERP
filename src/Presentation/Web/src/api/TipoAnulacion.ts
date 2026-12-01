import { api, solicitar } from "@/lib/http";
import {
  tipoAnulacionPaginaSchema,
  tipoAnulacionSchema,
} from "@/schema/tipoAnulacionSchema";
import type {
  PaginaTipoAnulacion,
  TipoAnulacion,
} from "@/Types/tipoAnulacion";

export const GetAllTiposAnulacion = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaTipoAnulacion> => solicitar(
  {
    method: "GET",
    url: "/api/tipos-anulacion",
    params: { search, page, pageSize },
    signal,
  },
  tipoAnulacionPaginaSchema,
);

export const GetTipoAnulacionById = (
  codigo: number,
  signal?: AbortSignal,
): Promise<TipoAnulacion> => solicitar(
  {
    method: "GET",
    url: `/api/tipos-anulacion/${codigo}`,
    signal,
  },
  tipoAnulacionSchema,
);

export const CreateTipoAnulacion = (
  tipo: Pick<TipoAnulacion, "destip">,
  signal?: AbortSignal,
): Promise<TipoAnulacion> => solicitar(
  {
    method: "POST",
    url: "/api/tipos-anulacion",
    data: tipo,
    signal,
  },
  tipoAnulacionSchema,
);

export const UpdateTipoAnulacion = (
  codigo: number,
  tipo: Pick<TipoAnulacion, "destip" | "nulo">,
  signal?: AbortSignal,
): Promise<TipoAnulacion> => solicitar(
  {
    method: "PUT",
    url: `/api/tipos-anulacion/${codigo}`,
    data: tipo,
    signal,
  },
  tipoAnulacionSchema,
);

export const DeleteTipoAnulacion = async (
  codigo: number,
  signal?: AbortSignal,
): Promise<void> => {
  await api.delete(`/api/tipos-anulacion/${codigo}`, { signal });
};
