import {
  CreateColor,
  DeleteColor,
  GetAllColores,
  UpdateColor,
} from "@/api/Color";
import type { Color } from "@/Types/color";
import { create } from "zustand";
import { errorCargaDe, type ErrorCarga } from "./errorCarga";

interface ColorState {
  colores: Color[];
  totalItems: number;
  totalPages: number;
  loading: boolean;
  saving: boolean;
  error: string | null;
  errorDetalle: ErrorCarga | null;
  cargarColores: (
    search: string,
    page: number,
    pageSize: number,
  ) => Promise<void>;
  crearColor: (desCol: string) => Promise<boolean>;
  actualizarColor: (
    codCol: number,
    desCol: string,
    nulo: number,
  ) => Promise<boolean>;
  eliminarColor: (codCol: number) => Promise<boolean>;
  limpiarError: () => void;
}

export const useColorStore = create<ColorState>((set) => ({
  colores: [],
  totalItems: 0,
  totalPages: 0,
  loading: false,
  saving: false,
  error: null,
  errorDetalle: null,

  cargarColores: async (search, page, pageSize) => {
    set({ loading: true, error: null });

    try {
      const response = await GetAllColores(search, page, pageSize);
      set({
        colores: response.items,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        loading: false,
      });
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron cargar los colores.",
      });
      set((state) => ({ errorDetalle: errorCargaDe(state.error, error) }));
    }
  },

  crearColor: async (desCol) => {
    set({ saving: true, error: null });

    try {
      await CreateColor({ desCol });
      set({ saving: false });
      return true;
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error ? error.message : "No se pudo crear el color.",
      });
      return false;
    }
  },

  actualizarColor: async (codCol, desCol, nulo) => {
    set({ saving: true, error: null });

    try {
      await UpdateColor(codCol, { desCol, nulo });
      set({ saving: false });
      return true;
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo actualizar el color.",
      });
      return false;
    }
  },

  eliminarColor: async (codCol) => {
    set({ saving: true, error: null });

    try {
      await DeleteColor(codCol);
      set({ saving: false });
      return true;
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo eliminar el color.",
      });
      return false;
    }
  },

  limpiarError: () => set({ error: null }),
}));
