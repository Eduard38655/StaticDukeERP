import { create } from "zustand";
import { errorCargaDe, type ErrorCarga } from "./errorCarga";
import {
  GetAllMarcas,
  GetMarcaById,
  DeleteMarca,
  CreateMarca,
  UpdateMarca,
  type Marca,
  type PaginaMarca,
} from "@/api/Marcas";

interface MarcaStore {
  // Estado
  marcas: Marca[];
  selectedMarca: Marca | null;
  totalItems: number;
  totalPages: number;
  isLoading: boolean;
  error: string | null;
  errorDetalle: ErrorCarga | null;

  // Acciones
  getAllMarcas: (
    search: string,
    page: number,
    pageSize: number,
  ) => Promise<void>;

  getMarcaById: (marcaId: number) => Promise<void>;

  deleteMarca: (marcaId: number) => Promise<boolean>;

  createMarca: (marca: Omit<Marca, "codMar">) => Promise<boolean>;

  updateMarca: (marcaId: number, marca: Partial<Marca>) => Promise<boolean>;
}

export const useMarcaStore = create<MarcaStore>((set) => ({
  marcas: [],
  selectedMarca: null,
  totalItems: 0,
  totalPages: 0,
  isLoading: false,
  error: null,
  errorDetalle: null,

  // ==========================================
  // OBTENER TODAS
  // ==========================================

  getAllMarcas: async (search, page, pageSize) => {
    set({
      isLoading: true,
      error: null,
    });

    try {
      const response: PaginaMarca = await GetAllMarcas(search, page, pageSize);

      set({
        marcas: response.items,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        isLoading: false,
      });
    } catch (err) {
      set({
        error: err instanceof Error ? err.message : "Error al cargar marcas",
        isLoading: false,
      });
      set((state) => ({ errorDetalle: errorCargaDe(state.error, err) }));
    }
  },

  // ==========================================
  // OBTENER POR ID
  // ==========================================

  getMarcaById: async (marcaId) => {
    set({
      isLoading: true,
      error: null,
    });

    try {
      const marca = await GetMarcaById(marcaId);

      set({
        selectedMarca: marca,
        isLoading: false,
      });
    } catch (err) {
      set({
        error: err instanceof Error ? err.message : "Error al obtener marca",
        isLoading: false,
      });
    }
  },

  // ==========================================
  // ELIMINAR
  // ==========================================

  deleteMarca: async (marcaId) => {
    set({
      isLoading: true,
      error: null,
    });

    try {
      const response = await DeleteMarca(marcaId);

      if (!response.success) {
        set({ error: response.message, isLoading: false });
        return false;
      }

      set((state) => ({
        marcas: state.marcas.filter((marca) => marca.codMar !== marcaId),

        totalItems: Math.max(state.totalItems - 1, 0),

        isLoading: false,
      }));
      return true;
    } catch (err) {
      set({
        error: err instanceof Error ? err.message : "Error al eliminar marca",
        isLoading: false,
      });
      return false;
    }
  },

  // ==========================================
  // CREAR
  // ==========================================

  createMarca: async (marca) => {
    set({
      isLoading: true,
      error: null,
    });

    try {
      const response = await CreateMarca(marca);

      if (!response.success) {
        set({ error: response.message, isLoading: false });
        return false;
      }

      set({ isLoading: false });
      return true;
    } catch (err) {
      set({
        error: err instanceof Error ? err.message : "Error al crear marca",
        isLoading: false,
      });
      return false;
    }
  },

  // ==========================================
  // ACTUALIZAR
  // ==========================================

  updateMarca: async (marcaId, marca) => {
    set({
      isLoading: true,
      error: null,
    });

    try {
      const response = await UpdateMarca(marcaId, marca);

      if (!response.success) {
        set({ error: response.message, isLoading: false });
        return false;
      }

      set((state) => ({
        marcas: state.marcas.map((item) =>
          item.codMar === marcaId ? { ...item, ...marca } : item,
        ),

        selectedMarca:
          state.selectedMarca?.codMar === marcaId
            ? { ...state.selectedMarca, ...marca }
            : state.selectedMarca,

        isLoading: false,
      }));
      return true;
    } catch (err) {
      set({
        error: err instanceof Error ? err.message : "Error al actualizar marca",
        isLoading: false,
      });
      return false;
    }
  },
}));
