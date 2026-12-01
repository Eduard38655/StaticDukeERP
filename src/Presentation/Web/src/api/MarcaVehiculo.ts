import { api, solicitar } from "@/lib/http";
import {
  marcaVehiculoPaginaSchema,
  marcaVehiculoSchema,
} from "@/schema/marcaVehiculoSchema";
import type { MarcaVehiculo, PaginaMarcaVehiculo } from "@/Types/marcaVehiculo";

export const GetAllMarcasVehiculo = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaMarcaVehiculo> => solicitar(
  {
    method: "GET",
    url: "/api/marcas-vehiculos",
    params: { search, page, pageSize },
    signal,
  },
  marcaVehiculoPaginaSchema,
);

export const GetMarcaVehiculoById = (
  marcaId: number,
  signal?: AbortSignal,
): Promise<MarcaVehiculo> => solicitar(
  {
    method: "GET",
    url: `/api/marcas-vehiculos/${marcaId}`,
    signal,
  },
  marcaVehiculoSchema,
);

export const CreateMarcaVehiculo = (
  marca: Pick<MarcaVehiculo, "desMar">,
  signal?: AbortSignal,
): Promise<MarcaVehiculo> => solicitar(
  {
    method: "POST",
    url: "/api/marcas-vehiculos",
    data: marca,
    signal,
  },
  marcaVehiculoSchema,
);

export const UpdateMarcaVehiculo = (
  marcaId: number,
  marca: Pick<MarcaVehiculo, "desMar" | "nulo">,
  signal?: AbortSignal,
): Promise<MarcaVehiculo> => solicitar(
  {
    method: "PUT",
    url: `/api/marcas-vehiculos/${marcaId}`,
    data: marca,
    signal,
  },
  marcaVehiculoSchema,
);

export const DeleteMarcaVehiculo = async (
  marcaId: number,
  signal?: AbortSignal,
): Promise<void> => {
  await api.delete(`/api/marcas-vehiculos/${marcaId}`, { signal });
};
