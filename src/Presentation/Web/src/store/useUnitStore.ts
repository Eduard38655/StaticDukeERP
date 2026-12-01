import { create } from "zustand";
import { errorCargaDe, type ErrorCarga } from "./errorCarga";

import {
  GetAllUnidades,
  GetUnidadById,
  DeleteUnidad,
  CreateUnidad,
  UpdateUnidad,
  type Unidad,
  type PaginaUnidad,
} from "@/api/Unidad";

interface UnidadStore {
  unidades: Unidad[];
  selectedUnidad: Unidad | null;

  totalItems: number;
  totalPages: number;

  isLoading: boolean;
  error: string | null;
  errorDetalle: ErrorCarga | null;

  getAllUnidades: (
    search: string,
    page: number,
    pageSize: number,
  ) => Promise<void>;

  getUnidadById: (unidadId: number) => Promise<void>;

  deleteUnidad: (unidadId: number) => Promise<void>;

  createUnidad: (unidad: Omit<Unidad, "codUni">) => Promise<void>;

  updateUnidad: (unidadId: number, unidad: Partial<Unidad>) => Promise<void>;
}

export const useUnitStore = create<UnidadStore>((set) => ({
  // ESTADO

  unidades: [],
  selectedUnidad: null,

  totalItems: 0,
  totalPages: 0,

  isLoading: false,
  error: null,
  errorDetalle: null,

  // OBTENER TODAS

  getAllUnidades: async (search, page, pageSize) => {
    set({
      isLoading: true,
      error: null,
    });

    try {
      const response: PaginaUnidad = await GetAllUnidades(
        search,
        page,
        pageSize,
      );

      console.log("RESPUESTA DEL BACKEND:", response);

      set({
        unidades: response.items,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        isLoading: false,
      });
    } catch (err) {
      console.error("ERROR GET:", err);

      set({
        error: err instanceof Error ? err.message : "Error al cargar unidades",
        isLoading: false,
      });
      set((state) => ({ errorDetalle: errorCargaDe(state.error, err) }));
    }
  },

  // OBTENER POR ID

  getUnidadById: async (unidadId) => {
    set({
      isLoading: true,
      error: null,
    });

    try {
      const unidad = await GetUnidadById(unidadId);

      set({
        selectedUnidad: unidad,
        isLoading: false,
      });
    } catch (err) {
      set({
        error: err instanceof Error ? err.message : "Error al obtener unidad",
        isLoading: false,
      });
    }
  },

  // ELIMINAR

  deleteUnidad: async (unidadId) => {
    set({
      isLoading: true,
      error: null,
    });

    try {
      const response = await DeleteUnidad(unidadId);

      console.log("RESPUESTA DELETE:", response);

      set((state) => {
        const unidades = state.unidades.filter(
          (unidad) => unidad.codUni !== unidadId,
        );

        return {
          unidades,
          totalItems: Math.max(state.totalItems - 1, 0),
          isLoading: false,
        };
      });
    } catch (err) {
      console.error("ERROR DELETE:", err);

      set({
        error: err instanceof Error ? err.message : "Error al eliminar unidad",
        isLoading: false,
      });
    }
  },

  // CREAR

  createUnidad: async (unidad) => {
    set({
      isLoading: true,
      error: null,
    });

    try {
      const response = await CreateUnidad(unidad);

      console.log("RESPUESTA CREATE:", response);

      if (!response.success) {
        throw new Error(response.message || "Error al crear unidad");
      }

      set((state) => ({
        totalItems: state.totalItems + 1,
        isLoading: false,
        error: null,
      }));
    } catch (err) {
      console.error("ERROR CREATE:", err);

      set({
        error: err instanceof Error ? err.message : "Error al crear unidad",
        isLoading: false,
      });
    }
  },

  // ACTUALIZAR

  updateUnidad: async (unidadId, unidad) => {
    let previousUnidad: Unidad | undefined;

    set((state) => {
      previousUnidad = state.unidades.find((item) => item.codUni === unidadId);

      return {
        unidades: state.unidades.map((item) =>
          item.codUni === unidadId
            ? {
                ...item,
                ...unidad,
              }
            : item,
        ),
        selectedUnidad:
          state.selectedUnidad?.codUni === unidadId
            ? {
                ...state.selectedUnidad,
                ...unidad,
              }
            : state.selectedUnidad,
      };
    });

    try {
      const response = await UpdateUnidad(unidadId, unidad);
      console.log("RESPUESTA PATCH:", response);

      if (!response.success) {
        throw new Error(response.message || "Error al actualizar unidad");
      }

      set({
        isLoading: false,
        error: null,
      });
    } catch (err) {
      console.error("ERROR UPDATE:", err);

      set((state) => ({
        unidades: state.unidades.map((item) =>
          item.codUni === unidadId && previousUnidad ? previousUnidad : item,
        ),
        selectedUnidad:
          state.selectedUnidad?.codUni === unidadId
            ? (previousUnidad ?? state.selectedUnidad)
            : state.selectedUnidad,
        error:
          err instanceof Error ? err.message : "Error al actualizar unidad",
        isLoading: false,
      }));
    }
  },
}));
