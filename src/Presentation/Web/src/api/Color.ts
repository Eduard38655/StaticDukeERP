import { api, solicitar } from "@/lib/http";
import { colorPaginaSchema, colorSchema } from "@/schema/colorSchema";
import type { Color, PaginaColor } from "@/Types/color";

export const GetAllColores = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaColor> => solicitar(
  {
    method: "GET",
    url: "/api/colores",
    params: { search, page, pageSize },
    signal,
  },
  colorPaginaSchema,
);

export const GetColorById = (
  colorId: number,
  signal?: AbortSignal,
): Promise<Color> => solicitar(
  {
    method: "GET",
    url: `/api/colores/${colorId}`,
    signal,
  },
  colorSchema,
);

export const CreateColor = (
  color: Pick<Color, "desCol">,
  signal?: AbortSignal,
): Promise<Color> => solicitar(
  {
    method: "POST",
    url: "/api/colores",
    data: color,
    signal,
  },
  colorSchema,
);

export const UpdateColor = (
  colorId: number,
  color: Pick<Color, "desCol" | "nulo">,
  signal?: AbortSignal,
): Promise<Color> => solicitar(
  {
    method: "PUT",
    url: `/api/colores/${colorId}`,
    data: color,
    signal,
  },
  colorSchema,
);

export const DeleteColor = async (
  colorId: number,
  signal?: AbortSignal,
): Promise<void> => {
  await api.delete(`/api/colores/${colorId}`, { signal });
};
