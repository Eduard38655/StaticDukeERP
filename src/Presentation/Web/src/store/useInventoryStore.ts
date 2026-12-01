import {
  actualizarInventory,
  eliminarInventoryById,
  guardarInventory,
  obtenerInventory,
  obtenerInventoryById,
  type Inventory,
  type PaginaInventory,
} from "@/api/Inventory";

import type { GuardarProducto } from "@/schema/newProductoSchema";

import { create } from "zustand";
import { errorCargaDe, type ErrorCarga } from "./errorCarga";

interface InventoryState {
  inventory: PaginaInventory | null;

  product: Inventory | null;

  loading: boolean;

  error: string | null;
  errorDetalle: ErrorCarga | null;

  cargarInventory: (
    search: string,
    page: number,
    pageSize: number,
  ) => Promise<void>;

  findById: (productoId: number) => Promise<void>;

  deleteProduct: (productoId: number) => Promise<void>;

  guardarProducto: (producto: GuardarProducto) => Promise<boolean>;

  actualizarProducto: (producto: Inventory) => Promise<void>;
}

export const useInventoryStore = create<InventoryState>((set) => ({
  inventory: null,

  product: null,

  loading: false,

  error: null,
  errorDetalle: null,

  // =====================================================
  // OBTENER INVENTARIO
  // =====================================================

  cargarInventory: async (search, page, pageSize) => {
    try {
      set({
        loading: true,
        error: null,
        inventory: null,
      });

      const response = await obtenerInventory(search, page, pageSize);

      set({
        inventory: response,

        loading: false,

        error: null,
      });
    } catch (error) {
      set({
        loading: false,

        error:
          error instanceof Error
            ? error.message
            : "Error al obtener el inventario",
      });
      set((state) => ({ errorDetalle: errorCargaDe(state.error, error) }));
    }
  },

  // =====================================================
  // BUSCAR POR ID
  // =====================================================

  findById: async (productoId) => {
    try {
      set({
        loading: true,
        error: null,
      });

      const response = await obtenerInventoryById(productoId);

      set({
        product: response,

        loading: false,

        error: null,
      });
    } catch (error) {
      set({
        loading: false,

        error:
          error instanceof Error
            ? error.message
            : "Error al obtener el producto",
      });

      throw error;
    }
  },

  // =====================================================
  // ELIMINAR
  // =====================================================

  deleteProduct: async (productoId) => {
    try {
      set({
        loading: true,
        error: null,
      });

      await eliminarInventoryById(productoId);

      set((state) => ({
        loading: false,

        error: null,

        inventory: state.inventory
          ? {
              ...state.inventory,

              items: state.inventory.items.filter(
                (item) => item.codPro !== productoId,
              ),

              totalItems: Math.max(0, state.inventory.totalItems - 1),
            }
          : null,

        product: null,
      }));
    } catch (error) {
      set({
        loading: false,

        error:
          error instanceof Error
            ? error.message
            : "Error al eliminar el producto",
      });

      throw error;
    }
  },

  // =====================================================
  // GUARDAR PRODUCTO
  // =====================================================

  guardarProducto: async (producto) => {
    try {
      set({
        loading: true,
        error: null,
      });

      const response = await guardarInventory(producto);

      if (!response.success) {
        set({ loading: false, error: response.message });
        return false;
      }

      set({
        loading: false,

        error: null,
      });
      return true;
    } catch (error) {
      console.error("ERROR AL GUARDAR PRODUCTO:", error);

      set({
        loading: false,

        error:
          error instanceof Error
            ? error.message
            : "Error al guardar el producto",
      });

      throw error;
    }
  },

  // =====================================================
  // ACTUALIZAR
  // =====================================================

  actualizarProducto: async (producto) => {
    try {
      set({
        loading: true,
        error: null,
      });

      const response = await actualizarInventory(producto);

      set({
        loading: false,

        error: null,

        product: response,
      });
    } catch (error) {
      set({
        loading: false,

        error:
          error instanceof Error
            ? error.message
            : "Error al actualizar el producto",
      });

      throw error;
    }
  },
}));
