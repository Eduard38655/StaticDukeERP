import { z } from "zod";
import { solicitar } from "@/lib/http";

// UNIDAD

export const unidadSchema = z.object({
  codUni: z.coerce.number(),
  desUni: z.string().min(1, "La descripción es requerida"),
  abrUni: z
    .string()
    .min(1, "La abreviatura es requerida")
    .max(5, "La abreviatura no puede tener más de 5 caracteres"),
  nulo: z.coerce.number().default(0),
});

export type Unidad = z.infer<typeof unidadSchema>;

// RESPUESTA PAGINADA

export const unidadPaginaSchema = z.object({
  items: z.array(unidadSchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});

export type PaginaUnidad = z.infer<typeof unidadPaginaSchema>;

// RESPUESTA DE OPERACIÓN

export const operationResponseSchema = z.object({
  success: z.boolean(),
  message: z.string(),
});

export type OperationResponse = z.infer<typeof operationResponseSchema>;

// GET ALL

export function GetAllUnidades(
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaUnidad> {
  return solicitar(
    {
      method: "GET",
      url: "/api/units/get-all-unit",
      params: {
        search,
        page,
        pageSize,
      },
      signal,
    },
    unidadPaginaSchema,
  );
}

// GET BY ID

export function GetUnidadById(
  unidadId: number,
  signal?: AbortSignal,
): Promise<Unidad> {
  return solicitar(
    {
      method: "GET",
      url: `/api/units/get-unit/${unidadId}`,
      signal,
    },
    unidadSchema,
  );
}

// CREATE

export function CreateUnidad(
  unidad: Omit<Unidad, "codUni">,
  signal?: AbortSignal,
): Promise<OperationResponse> {
  return solicitar(
    {
      method: "POST",
      url: "/api/units/insert-item",
      data: unidad,
      signal,
    },
    operationResponseSchema,
  );
}

// UPDATE

export function UpdateUnidad(
  unidadId: number,
  unidad: Partial<Unidad>,
  signal?: AbortSignal,
): Promise<OperationResponse> {
  return solicitar(
    {
      method: "PATCH",
      url: `/api/units/update-unit/${unidadId}`,
      data: unidad,
      signal,
    },
    operationResponseSchema,
  );
}

// DELETE

export function DeleteUnidad(
  unidadId: number,
  signal?: AbortSignal,
): Promise<OperationResponse> {
  return solicitar(
    {
      method: "DELETE",
      url: `/api/units/delete-unit/${unidadId}`,
      signal,
    },
    operationResponseSchema,
  );
}
