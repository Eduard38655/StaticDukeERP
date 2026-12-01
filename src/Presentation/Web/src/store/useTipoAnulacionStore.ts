import { create } from "zustand";
import { errorCargaDe, type ErrorCarga } from "./errorCarga";
import {
  CreateTipoAnulacion,
  DeleteTipoAnulacion,
  GetAllTiposAnulacion,
  GetTipoAnulacionById,
  UpdateTipoAnulacion,
} from "@/api/TipoAnulacion";
import type { TipoAnulacion } from "@/Types/tipoAnulacion";

interface TipoAnulacionState {
  tipos: TipoAnulacion[];
  selectedTipo: TipoAnulacion | null;
  totalItems: number;
  totalPages: number;
  loading: boolean;
  saving: boolean;
  error: string | null;
  errorDetalle: ErrorCarga | null;
  cargarTipos: (search: string, page: number, pageSize: number) => Promise<void>;
  cargarTipo: (codigo: number) => Promise<void>;
  crearTipo: (destip: string) => Promise<boolean>;
  actualizarTipo: (codigo: number, destip: string, nulo: number) => Promise<boolean>;
  eliminarTipo: (codigo: number) => Promise<boolean>;
  limpiarError: () => void;
}

export const useTipoAnulacionStore = create<TipoAnulacionState>((set) => ({
  tipos: [],
  selectedTipo: null,
  totalItems: 0,
  totalPages: 0,
  loading: false,
  saving: false,
  error: null,
  errorDetalle: null,

  cargarTipos: async (search, page, pageSize) => {
    set({ loading: true, error: null });

    try {
      const response = await GetAllTiposAnulacion(search, page, pageSize);
      set({
        tipos: response.items,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        loading: false,
      });
    } catch (error) {
      set({
        loading: false,
        error: error instanceof Error
          ? error.message
          : "No se pudieron cargar los tipos de anulación.",
      });
      set((state) => ({ errorDetalle: errorCargaDe(state.error, error) }));
    }
  },

  cargarTipo: async (codigo) => {
    set({ loading: true, error: null });

    try {
      const tipo = await GetTipoAnulacionById(codigo);
      set({ selectedTipo: tipo, loading: false });
    } catch (error) {
      set({
        loading: false,
        error: error instanceof Error
          ? error.message
          : "No se pudo cargar el tipo de anulación.",
      });
    }
  },

  crearTipo: async (destip) => {
    set({ saving: true, error: null });

    try {
      await CreateTipoAnulacion({ destip });
      set({ saving: false });
      return true;
    } catch (error) {
      set({
        saving: false,
        error: error instanceof Error
          ? error.message
          : "No se pudo crear el tipo de anulación.",
      });
      return false;
    }
  },

  actualizarTipo: async (codigo, destip, nulo) => {
    set({ saving: true, error: null });

    try {
      await UpdateTipoAnulacion(codigo, { destip, nulo });
      set({ saving: false });
      return true;
    } catch (error) {
      set({
        saving: false,
        error: error instanceof Error
          ? error.message
          : "No se pudo actualizar el tipo de anulación.",
      });
      return false;
    }
  },

  eliminarTipo: async (codigo) => {
    set({ saving: true, error: null });

    try {
      await DeleteTipoAnulacion(codigo);
      set((state) => ({
        tipos: state.tipos.filter((tipo) => tipo.codTip !== codigo),
        totalItems: Math.max(state.totalItems - 1, 0),
        saving: false,
      }));
      return true;
    } catch (error) {
      set({
        saving: false,
        error: error instanceof Error
          ? error.message
          : "No se pudo eliminar el tipo de anulación.",
      });
      return false;
    }
  },

  limpiarError: () => set({ error: null }),
}));
