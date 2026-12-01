import { api, solicitar } from "@/lib/http";
import { catalogosSuplidorSchema, paginaSuplidorSchema, suplidorSchema } from "@/schema/suplidorSchema";
import type { CatalogosSuplidor, PaginaSuplidor, Suplidor } from "@/Types/suplidor";

export type SuplidorInput = Omit<
  Suplidor,
  "codSup" | "balSup" | "fecIng" | "desCiu" | "desTip" | "desCon" | "desGas" | "desTipRet" | "desCueCon" | "desCueGas"
>;

export const getSuplidores = (
  search: string,
  includeInactive: boolean,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaSuplidor> => solicitar(
  { method: "GET", url: "/api/suplidores", params: { search, includeInactive, page, pageSize }, signal },
  paginaSuplidorSchema,
);

export const getSuplidorById = (
  supplierId: number,
  signal?: AbortSignal,
): Promise<Suplidor> =>
  solicitar(
    { method: "GET", url: `/api/suplidores/${supplierId}`, signal },
    suplidorSchema,
  );

export const getCatalogosSuplidor = (signal?: AbortSignal): Promise<CatalogosSuplidor> =>
  solicitar({ method: "GET", url: "/api/suplidores/catalogos", signal }, catalogosSuplidorSchema);

export const createSuplidor = (data: SuplidorInput): Promise<Suplidor> =>
  solicitar({ method: "POST", url: "/api/suplidores", data }, suplidorSchema);

export const updateSuplidor = (id: number, data: SuplidorInput): Promise<Suplidor> =>
  solicitar({ method: "PUT", url: `/api/suplidores/${id}`, data }, suplidorSchema);

export const deleteSuplidor = async (id: number): Promise<void> => {
  await api.delete(`/api/suplidores/${id}`);
};
