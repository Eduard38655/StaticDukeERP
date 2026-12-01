import { solicitar } from "@/lib/http";
import { z } from "zod";

// ============================================
// DEPARTAMENTO
// ============================================

export const departamentoSchema = z.object({
  codDep: z.coerce.number(),
  desDep: z.string(),
  nulo: z.coerce.number().default(0),
});

export type Departamento = z.infer<typeof departamentoSchema>;

// ============================================
// PAGINACIÓN
// ============================================

export const departamentoPaginaSchema = z.object({
  items: z.array(departamentoSchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});

export type PaginaDepartamento = z.infer<typeof departamentoPaginaSchema>;

// ============================================
// RESPUESTA DE OPERACIÓN
// ============================================

export const operationResponseSchema = z.object({
  success: z.coerce.boolean(),
  message: z.string(),
});

export type OperationResponse = z.infer<typeof operationResponseSchema>;

// ============================================
// GET ALL
// ============================================

export function GetAllDepartments(
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaDepartamento> {
  return solicitar(
    {
      method: "GET",
      url: "/api/departments/get-all-departments",
      params: {
        search,
        page,
        pageSize,
      },
      signal,
    },
    departamentoPaginaSchema,
  );
}

// ============================================
// GET BY ID
// ============================================

export function GetDepartmentById(
  departmentId: number,
  signal?: AbortSignal,
): Promise<Departamento> {
  return solicitar(
    {
      method: "GET",
      url: `/api/departments/find-byId/${departmentId}`,
      signal,
    },
    departamentoSchema,
  );
}

// ============================================
// CREATE
// ============================================

export function CreateDepartment(
  department: Omit<Departamento, "codDep">,
  signal?: AbortSignal,
): Promise<OperationResponse> {
  return solicitar(
    {
      method: "POST",
      url: "/api/departments/insert-item",
      data: department,
      signal,
    },
    operationResponseSchema,
  );
}

// ============================================
// UPDATE
// ============================================

export function UpdateDepartment(
  departmentId: number,
  department: Partial<Omit<Departamento, "codDep">>,
  signal?: AbortSignal,
): Promise<OperationResponse> {
  return solicitar(
    {
      method: "PATCH",
      url: `/api/departments/actualizar-item/${departmentId}`,
      data: department,
      signal,
    },
    operationResponseSchema,
  );
}

// ============================================
// DELETE
// ============================================

export function DeleteDepartment(
  departmentId: number,
  signal?: AbortSignal,
): Promise<OperationResponse> {
  return solicitar(
    {
      method: "DELETE",
      url: `/api/departments/delete-item/${departmentId}`,
      signal,
    },
    operationResponseSchema,
  );
}
