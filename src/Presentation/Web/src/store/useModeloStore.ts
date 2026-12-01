import {
  CreateModelo,
  DeleteModelo,
  GetAllMarcasModelo,
  GetAllModelos,
  UpdateModelo,
} from "@/api/Modelo";
import type { Modelo, ModeloMarca } from "@/Types/modelo";
import { create } from "zustand";
import { errorCargaDe, type ErrorCarga } from "./errorCarga";

interface ModeloState {
  modelos: Modelo[];
  marcas: ModeloMarca[];
  totalItems: number;
  totalPages: number;
  loading: boolean;
  saving: boolean;
  error: string | null;
  errorDetalle: ErrorCarga | null;
  cargarModelos: (search: string, page: number, pageSize: number) => Promise<void>;
  cargarMarcas: () => Promise<void>;
  crearModelo: (codMar: number, desMod: string) => Promise<boolean>;
  actualizarModelo: (codMod: number, codMar: number, desMod: string, nulo: number) => Promise<boolean>;
  eliminarModelo: (codMod: number) => Promise<boolean>;
  limpiarError: () => void;
}

export const useModeloStore = create<ModeloState>((set) => ({
  modelos: [],
  marcas: [],
  totalItems: 0,
  totalPages: 0,
  loading: false,
  saving: false,
  error: null,
  errorDetalle: null,

  cargarModelos: async (search, page, pageSize) => {
    set({ loading: true, error: null });
    try {
      const response = await GetAllModelos(search, page, pageSize);
      set({
        modelos: response.items,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        loading: false,
      });
    } catch (error) {
      set({
        loading: false,
        error: error instanceof Error ? error.message : "No se pudieron cargar los modelos.",
      });
      set((state) => ({ errorDetalle: errorCargaDe(state.error, error) }));
    }
  },

  cargarMarcas: async () => {
    try {
      const marcas = await GetAllMarcasModelo();
      set({ marcas });
    } catch (error) {
      set({
        error: error instanceof Error ? error.message : "No se pudieron cargar las marcas de vehículos.",
      });
    }
  },

  crearModelo: async (codMar, desMod) => {
    set({ saving: true, error: null });
    try {
      await CreateModelo({ codMar, desMod });
      set({ saving: false });
      return true;
    } catch (error) {
      set({
        saving: false,
        error: error instanceof Error ? error.message : "No se pudo crear el modelo.",
      });
      return false;
    }
  },

  actualizarModelo: async (codMod, codMar, desMod, nulo) => {
    set({ saving: true, error: null });
    try {
      await UpdateModelo(codMod, { codMar, desMod, nulo });
      set({ saving: false });
      return true;
    } catch (error) {
      set({
        saving: false,
        error: error instanceof Error ? error.message : "No se pudo actualizar el modelo.",
      });
      return false;
    }
  },

  eliminarModelo: async (codMod) => {
    set({ saving: true, error: null });
    try {
      await DeleteModelo(codMod);
      set({ saving: false });
      return true;
    } catch (error) {
      set({
        saving: false,
        error: error instanceof Error ? error.message : "No se pudo eliminar el modelo.",
      });
      return false;
    }
  },

  limpiarError: () => set({ error: null }),
}));
