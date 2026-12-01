import { solicitar } from "@/lib/http";
import { z } from "zod";

// ============================================
// MARCA (coincide con MarcaDto en C#)
// ============================================
export const marcaSchema = z.object({
  codMar: z.coerce.number(),
  desMar: z.string().min(1, "La descripción es requerida"),
  nulo: z.coerce.number().default(0),
});
export type Marca = z.infer<typeof marcaSchema>;

// ============================================
// PÁGINA DE MARCAS (respuesta paginada)
// ============================================
export const marcaPaginaSchema = z.object({
  items: z.array(marcaSchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});
export type PaginaMarca = z.infer<typeof marcaPaginaSchema>;

// ============================================
// RESPUESTA DE ELIMINACIÓN
// ============================================
export const deleteMarcaResponseSchema = z.object({
  success: z.boolean(),
  message: z.string(),
});
export type DeleteMarcaResponse = z.infer<typeof deleteMarcaResponseSchema>;

// ============================================
// OBTENER TODAS (paginado con búsqueda)
// ============================================
export function GetAllMarcas(
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaMarca> {
  return solicitar(
    {
      method: "GET",
      url: "/api/marcas/get-all-marcas",
      params: { search, page, pageSize },
      signal,
    },
    marcaPaginaSchema,
  );
}

// ============================================
// OBTENER POR ID
// ============================================
export function GetMarcaById(
  marcaId: number,
  signal?: AbortSignal,
): Promise<Marca> {
  return solicitar(
    {
      method: "GET",
      url: `/api/marcas/${marcaId}`,
      signal,
    },
    marcaSchema,
  );
}

// ============================================
// CREAR (POST)
// ============================================
export function CreateMarca(
  marca: Omit<Marca, "codMar">, // el ID lo genera el backend
  signal?: AbortSignal,
): Promise<OperationResponse> {
  return solicitar(
    {
      method: "POST",
      url: "/api/marcas",
      data: marca,
      signal,
    },
    operationResponseSchema,
  );
}

// ============================================
// ACTUALIZAR (PATCH)
// ============================================
export function UpdateMarca(
  marcaId: number,
  marca: Partial<Marca>, // solo campos a modificar
  signal?: AbortSignal,
): Promise<OperationResponse> {
  return solicitar(
    {
      method: "PUT",
      url: `/api/marcas/${marcaId}`,
      data: marca,
      signal,
    },
    operationResponseSchema,
  );
}
export const operationResponseSchema = z.object({
  success: z.boolean(),
  message: z.string(),
});

export type OperationResponse = z.infer<typeof operationResponseSchema>;

// ============================================
// ELIMINAR (DELETE)
// ============================================
export function DeleteMarca(
  marcaId: number,
  signal?: AbortSignal,
): Promise<OperationResponse> {
  return solicitar(
    {
      method: "DELETE",
      url: `/api/marcas/delete-item/${marcaId}`,
      signal,
    },
    operationResponseSchema,
  );
}
