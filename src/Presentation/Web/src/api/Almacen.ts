import { api, solicitar } from "@/lib/http";
import { almacenPaginaSchema, almacenSchema } from "@/schema/almacenSchema";
import type { Almacen, PaginaAlmacen } from "@/Types/almacen";

// ============================================
// GET ALL
// ============================================

export const GetAllAlmacen = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaAlmacen> => {
  return solicitar(
    {
      method: "GET",
      url: "/api/whereHouse",
      params: { search, page, pageSize },
      signal,
    },
    almacenPaginaSchema,
  );
};

// ============================================
// CREATE
// ============================================

export const CreateAlmacen = (
  almacen: Pick<Almacen, "desAlm">,
  signal?: AbortSignal,
): Promise<Almacen> => {
  return solicitar(
    {
      method: "POST",
      url: "/api/whereHouse",
      data: almacen,
      signal,
    },
    almacenSchema,
  );
};

// ============================================
// UPDATE
// ============================================

export const UpdateAlmacen = (
  almacenId: number,
  almacen: Pick<Almacen, "desAlm" | "nulo">,
  signal?: AbortSignal,
): Promise<Almacen> => {
  return solicitar(
    {
      method: "PUT",
      url: `/api/whereHouse/${almacenId}`,
      data: almacen,
      signal,
    },
    almacenSchema,
  );
};

// ============================================
// DELETE
// ============================================

export const DeleteAlmacen = async (
  almacenId: number,
  signal?: AbortSignal,
): Promise<void> => {
  await api.delete(`/api/whereHouse/${almacenId}`, { signal });
};
