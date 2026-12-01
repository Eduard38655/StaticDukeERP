import {
  CreateMarcaVehiculo,
  DeleteMarcaVehiculo,
  GetAllMarcasVehiculo,
  UpdateMarcaVehiculo,
} from "@/api/MarcaVehiculo";
import type { MarcaVehiculo } from "@/Types/marcaVehiculo";
import { create } from "zustand";
import { errorCargaDe, type ErrorCarga } from "./errorCarga";

interface MarcaVehiculoState {
  marcas: MarcaVehiculo[];
  totalItems: number;
  totalPages: number;
  loading: boolean;
  saving: boolean;
  error: string | null;
  errorDetalle: ErrorCarga | null;
  cargarMarcas: (search: string, page: number, pageSize: number) => Promise<void>;
  crearMarca: (desMar: string) => Promise<boolean>;
  actualizarMarca: (codMar: number, desMar: string, nulo: number) => Promise<boolean>;
  eliminarMarca: (codMar: number) => Promise<boolean>;
  limpiarError: () => void;
}

export const useMarcaVehiculoStore = create<MarcaVehiculoState>((set) => ({
  marcas: [],
  totalItems: 0,
  totalPages: 0,
  loading: false,
  saving: false,
  error: null,
  errorDetalle: null,

  cargarMarcas: async (search, page, pageSize) => {
    set({ loading: true, error: null });
    try {
      const response = await GetAllMarcasVehiculo(search, page, pageSize);
      set({
        marcas: response.items,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        loading: false,
      });
    } catch (error) {
      set({
        loading: false,
        error: error instanceof Error ? error.message : "No se pudieron cargar las marcas de vehículos.",
      });
      set((state) => ({ errorDetalle: errorCargaDe(state.error, error) }));
    }
  },

  crearMarca: async (desMar) => {
    set({ saving: true, error: null });
    try {
      await CreateMarcaVehiculo({ desMar });
      set({ saving: false });
      return true;
    } catch (error) {
      set({ saving: false, error: error instanceof Error ? error.message : "No se pudo crear la marca." });
      return false;
    }
  },

  actualizarMarca: async (codMar, desMar, nulo) => {
    set({ saving: true, error: null });
    try {
      await UpdateMarcaVehiculo(codMar, { desMar, nulo });
      set({ saving: false });
      return true;
    } catch (error) {
      set({ saving: false, error: error instanceof Error ? error.message : "No se pudo actualizar la marca." });
      return false;
    }
  },

  eliminarMarca: async (codMar) => {
    set({ saving: true, error: null });
    try {
      await DeleteMarcaVehiculo(codMar);
      set({ saving: false });
      return true;
    } catch (error) {
      set({ saving: false, error: error instanceof Error ? error.message : "No se pudo eliminar la marca." });
      return false;
    }
  },

  limpiarError: () => set({ error: null }),
}));
