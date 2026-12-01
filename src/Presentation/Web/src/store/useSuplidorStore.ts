import { create } from "zustand";
import { errorCargaDe, type ErrorCarga } from "./errorCarga";
import {
  createSuplidor,
  deleteSuplidor,
  getCatalogosSuplidor,
  getSuplidores,
  updateSuplidor,
  type SuplidorInput,
} from "@/api/Suplidores";
import type { CatalogosSuplidor, Suplidor } from "@/Types/suplidor";

interface SuplidorState {
  suplidores: Suplidor[];
  catalogos: CatalogosSuplidor | null;
  totalItems: number;
  totalPages: number;
  loading: boolean;
  saving: boolean;
  error: string | null;
  errorDetalle: ErrorCarga | null;
  cargar: (search: string, includeInactive: boolean, page: number, pageSize: number) => Promise<void>;
  cargarCatalogos: () => Promise<void>;
  crear: (data: SuplidorInput) => Promise<boolean>;
  actualizar: (id: number, data: SuplidorInput) => Promise<boolean>;
  eliminar: (id: number) => Promise<boolean>;
  limpiarError: () => void;
}

const message = (error: unknown, fallback: string) => error instanceof Error ? error.message : fallback;

export const useSuplidorStore = create<SuplidorState>((set, get) => ({
  suplidores: [],
  catalogos: null,
  totalItems: 0,
  totalPages: 0,
  loading: false,
  saving: false,
  error: null,
  errorDetalle: null,
  cargar: async (search, includeInactive, page, pageSize) => {
    set({ loading: true, error: null });
    try {
      const response = await getSuplidores(search, includeInactive, page, pageSize);
      set({
        suplidores: response.items,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        loading: false,
      });
    } catch (error) {
      set({ loading: false, error: message(error, "No se pudieron cargar los suplidores.") });
      set((state) => ({ errorDetalle: errorCargaDe(state.error, error) }));
    }
  },
  cargarCatalogos: async () => {
    if (get().catalogos) return;
    try {
      set({ catalogos: await getCatalogosSuplidor() });
    } catch (error) {
      set({ error: message(error, "No se pudieron cargar los catálogos de suplidores.") });
    }
  },
  crear: async (data) => {
    set({ saving: true, error: null });
    try {
      await createSuplidor(data);
      set({ saving: false });
      return true;
    } catch (error) {
      set({ saving: false, error: message(error, "No se pudo crear el suplidor.") });
      return false;
    }
  },
  actualizar: async (id, data) => {
    set({ saving: true, error: null });
    try {
      await updateSuplidor(id, data);
      set({ saving: false });
      return true;
    } catch (error) {
      set({ saving: false, error: message(error, "No se pudo actualizar el suplidor.") });
      return false;
    }
  },
  eliminar: async (id) => {
    set({ saving: true, error: null });
    try {
      await deleteSuplidor(id);
      set({ saving: false });
      return true;
    } catch (error) {
      set({ saving: false, error: message(error, "No se pudo desactivar el suplidor.") });
      return false;
    }
  },
  limpiarError: () => set({ error: null }),
}));
