import {
  CreateAlmacen,
  DeleteAlmacen,
  GetAllAlmacen,
  UpdateAlmacen,
} from "@/api/Almacen";
import type { Almacen, PaginaAlmacen } from "@/Types/almacen";
import { create } from "zustand";

interface AlmacenState {
  almacenes: Almacen[];
  totalItems: number;
  totalPages: number;
  loading: boolean;
  saving: boolean;
  error: string | null;
  cargarAlmacenes: (page: number, pageSize: number, search: string) => Promise<void>;
  crearAlmacen: (desAlm: string) => Promise<boolean>;
  actualizarAlmacen: (
    almacenId: number,
    desAlm: string,
    nulo: number,
  ) => Promise<boolean>;
  eliminarAlmacen: (almacenId: number) => Promise<boolean>;
  limpiarError: () => void;
}

export const useAlmacenStore = create<AlmacenState>((set) => ({
  almacenes: [],
  totalItems: 0,
  totalPages: 0,
  loading: false,
  saving: false,
  error: null,

  cargarAlmacenes: async (page, pageSize, search) => {
    set({ loading: true, error: null });

    try {
      const response: PaginaAlmacen = await GetAllAlmacen(search, page, pageSize);

      set({
        almacenes: response.items,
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
            : "No se pudieron cargar los almacenes.",
      });
    }
  },

  crearAlmacen: async (desAlm) => {
    set({ saving: true, error: null });

    try {
      const almacen = await CreateAlmacen({ desAlm });

      set((state) => ({
        almacenes: [...state.almacenes, almacen],
        totalItems: state.totalItems + 1,
        saving: false,
      }));

      return true;
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo crear el almacén.",
      });

      return false;
    }
  },

  actualizarAlmacen: async (almacenId, desAlm, nulo) => {
    set({ saving: true, error: null });

    try {
      const almacen = await UpdateAlmacen(almacenId, { desAlm, nulo });

      set((state) => ({
        almacenes: state.almacenes.map((item) =>
          item.codAlm === almacenId ? almacen : item,
        ),
        saving: false,
      }));

      return true;
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo actualizar el almacén.",
      });

      return false;
    }
  },

  eliminarAlmacen: async (almacenId) => {
    set({ saving: true, error: null });

    try {
      await DeleteAlmacen(almacenId);

      set((state) => ({
        almacenes: state.almacenes.filter(
          (almacen) => almacen.codAlm !== almacenId,
        ),
        totalItems: Math.max(state.totalItems - 1, 0),
        saving: false,
      }));

      return true;
    } catch (error) {
      set({
        saving: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo eliminar el almacén.",
      });

      return false;
    }
  },

  limpiarError: () => set({ error: null }),
}));
