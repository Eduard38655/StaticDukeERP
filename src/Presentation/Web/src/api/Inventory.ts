import { solicitar } from "@/lib/http";

import type { GuardarProducto } from "@/schema/newProductoSchema";

import { z } from "zod";

// =========================================================
// MARCA
// =========================================================

export const marcaSchema = z.object({
  codmar: z.coerce.number(),

  desmar: z.string(),

  nulo: z.coerce.number(),
});

export type Marca = z.infer<typeof marcaSchema>;

// =========================================================
// UNIDAD
// =========================================================

export const unidadSchema = z.object({
  coduni: z.coerce.number(),

  desuni: z.string(),

  abruni: z.string().max(5),

  nulo: z.coerce.number(),
});

export type Unidad = z.infer<typeof unidadSchema>;

// =========================================================
// INVENTARIO
// =========================================================

export const inventorySchema = z.object({
  codPro: z.coerce.number(),

  desPro: z.string(),

  exiPro: z.coerce.number(),

  cosPro: z.coerce.number(),

  refPro: z.string(),

  barPro: z.string(),

  codUni: z.coerce.number(),

  codMar: z.coerce.number(),

  codDep: z.coerce.number(),

  maxPro: z.coerce.number(),

  minPro: z.coerce.number(),

  tipPro: z.coerce.number(),

  codSup: z.coerce.number(),

  locPro: z.string(),

  itbPro: z.coerce.number(),

  benCon: z.coerce.number(),

  benCre: z.coerce.number(),

  benEsp: z.coerce.number(),

  preCon: z.coerce.number(),

  preCre: z.coerce.number(),

  preEsp: z.coerce.number(),

  desMax: z.coerce.number(),

  preCom: z.coerce.number(),

  monCom: z.coerce.number(),

  tipCom: z.coerce.number(),

  nulo: z.coerce.number(),

  prePro: z.coerce.number(),

  // Relaciones
  desUni: z.string(),

  abrUni: z.string(),

  desMar: z.string(),

  desDep: z.string(),

  nomSup: z.string(),
});

export type Inventory = z.infer<typeof inventorySchema>;

// =========================================================
// PAGINACIÓN
// =========================================================

export const inventoryPaginaSchema = z.object({
  items: z.array(inventorySchema),

  page: z.coerce.number(),

  pageSize: z.coerce.number(),

  totalItems: z.coerce.number(),

  totalPages: z.coerce.number(),
});

export type PaginaInventory = z.infer<typeof inventoryPaginaSchema>;

// =========================================================
// RESPUESTA ELIMINAR
// =========================================================

export const eliminarInventoryResponseSchema = z.object({
  success: z.coerce.boolean(),
  message: z.string(),
});

export type EliminarInventoryResponse = z.infer<
  typeof eliminarInventoryResponseSchema
>;

// =========================================================
// RESPUESTA GUARDAR
// =========================================================

export const guardarProductoResponseSchema = z.object({
  success: z.coerce.boolean(),
  message: z.string(),
});

export type GuardarProductoResponse = z.infer<
  typeof guardarProductoResponseSchema
>;

// =========================================================
// OBTENER TODOS
// =========================================================

export function obtenerInventory(
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaInventory> {
  return solicitar(
    {
      method: "GET",

      url: "/api/inventario/obtener-items",

      params: {
        search,
        page,
        pageSize,
      },

      signal,
    },

    inventoryPaginaSchema,
  );
}

// =========================================================
// OBTENER POR ID
// =========================================================

export function obtenerInventoryById(
  productoId: number,
  signal?: AbortSignal,
): Promise<Inventory> {
  return solicitar(
    {
      method: "GET",

      url: `/api/inventario/obtener-item/${productoId}`,

      signal,
    },

    inventorySchema,
  );
}

// =========================================================
// ELIMINAR
// =========================================================

export function eliminarInventoryById(
  productoId: number,
  signal?: AbortSignal,
): Promise<EliminarInventoryResponse> {
  return solicitar(
    {
      method: "DELETE",

      url: `/api/inventario/eliminar-item/${productoId}`,

      signal,
    },

    eliminarInventoryResponseSchema,
  );
}

// =========================================================
// GUARDAR PRODUCTO
// =========================================================

export function guardarInventory(
  producto: GuardarProducto,
  signal?: AbortSignal,
): Promise<GuardarProductoResponse> {
  return solicitar(
    {
      method: "POST",
      url: "/api/inventario/guardar-item",
      data: producto,
      signal,
    },
    guardarProductoResponseSchema,
  );
}
// =========================================================
// ACTUALIZAR
// =========================================================

export function actualizarInventory(
  producto: Inventory,
  signal?: AbortSignal,
): Promise<Inventory> {
  return solicitar(
    {
      method: "PUT",

      url: `/api/inventario/actualizar-item/${producto.codPro}`,

      data: producto,

      signal,
    },

    inventorySchema,
  );
}
