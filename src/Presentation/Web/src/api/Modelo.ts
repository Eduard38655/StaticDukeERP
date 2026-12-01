import { api, solicitar } from "@/lib/http";
import {
  modeloMarcasSchema,
  modeloPaginaSchema,
  modeloSchema,
} from "@/schema/modeloSchema";
import type { Modelo, ModeloMarca, PaginaModelo } from "@/Types/modelo";

export const GetAllModelos = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaModelo> => solicitar(
  {
    method: "GET",
    url: "/api/modelos",
    params: { search, page, pageSize },
    signal,
  },
  modeloPaginaSchema,
);

export const GetAllMarcasModelo = (
  signal?: AbortSignal,
): Promise<ModeloMarca[]> => solicitar(
  {
    method: "GET",
    url: "/api/modelos/marcas",
    signal,
  },
  modeloMarcasSchema,
);

export const GetModeloById = (
  modeloId: number,
  signal?: AbortSignal,
): Promise<Modelo> => solicitar(
  {
    method: "GET",
    url: `/api/modelos/${modeloId}`,
    signal,
  },
  modeloSchema,
);

export const CreateModelo = (
  modelo: Pick<Modelo, "codMar" | "desMod">,
  signal?: AbortSignal,
): Promise<Modelo> => solicitar(
  {
    method: "POST",
    url: "/api/modelos",
    data: modelo,
    signal,
  },
  modeloSchema,
);

export const UpdateModelo = (
  modeloId: number,
  modelo: Pick<Modelo, "codMar" | "desMod" | "nulo">,
  signal?: AbortSignal,
): Promise<Modelo> => solicitar(
  {
    method: "PUT",
    url: `/api/modelos/${modeloId}`,
    data: modelo,
    signal,
  },
  modeloSchema,
);

export const DeleteModelo = async (
  modeloId: number,
  signal?: AbortSignal,
): Promise<void> => {
  await api.delete(`/api/modelos/${modeloId}`, { signal });
};
