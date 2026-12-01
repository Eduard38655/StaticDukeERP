import { create } from "zustand";
import {
  cancelGasto,
  createGasto,
  createReposicion,
  getGastos,
  getGastosElegibles,
  getReposiciones,
  updateGasto,
  type GastoCajaChica,
  type GastoCajaChicaInput,
  type GastoElegibleCajaChica,
  type ReposicionCajaChica,
  type ReposicionCajaChicaInput,
} from "@/modules/cajaChica/cajaChicaApi";

interface Pagina<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

interface CajaChicaState {
  gastos: Pagina<GastoCajaChica> | null;
  elegibles: GastoElegibleCajaChica[];
  reposiciones: Pagina<ReposicionCajaChica> | null;
  loading: boolean;
  saving: boolean;
  error: string | null;
  cargarGastos: (
    search: string,
    page: number,
    pageSize: number,
  ) => Promise<void>;
  cargarElegibles: (search?: string) => Promise<void>;
  cargarReposiciones: (
    search: string,
    page: number,
    pageSize: number,
  ) => Promise<void>;
  crearGasto: (data: GastoCajaChicaInput) => Promise<void>;
  actualizarGasto: (numero: string, data: GastoCajaChicaInput) => Promise<void>;
  cancelarGasto: (
    numero: string,
    usuario: number,
    motivo: string,
  ) => Promise<void>;
  crearReposicion: (data: ReposicionCajaChicaInput) => Promise<void>;
}

const errorMessage = (error: unknown, fallback: string) =>
  error instanceof Error ? error.message : fallback;

export const useCajaChicaStore = create<CajaChicaState>((set) => ({
  gastos: null,
  elegibles: [],
  reposiciones: null,
  loading: false,
  saving: false,
  error: null,

  cargarGastos: async (search, page, pageSize) => {
    set({ loading: true, error: null });
    try {
      const gastos = await getGastos(search, page, pageSize);
      set({ gastos, loading: false });
    } catch (error) {
      set({
        loading: false,
        error: errorMessage(error, "No se pudieron cargar los gastos."),
      });
    }
  },

  cargarElegibles: async (search = "") => {
    set({ loading: true, error: null });
    try {
      const pagina = await getGastosElegibles(search);
      set({ elegibles: pagina.items, loading: false });
    } catch (error) {
      set({
        loading: false,
        error: errorMessage(
          error,
          "No se pudieron cargar los gastos pendientes.",
        ),
      });
    }
  },

  cargarReposiciones: async (search, page, pageSize) => {
    set({ loading: true, error: null });
    try {
      const reposiciones = await getReposiciones(search, page, pageSize);
      set({ reposiciones, loading: false });
    } catch (error) {
      set({
        loading: false,
        error: errorMessage(error, "No se pudieron cargar las reposiciones."),
      });
    }
  },

  crearGasto: async (data) => {
    set({ saving: true, error: null });
    try {
      await createGasto(data);
      set({ saving: false });
    } catch (error) {
      set({
        saving: false,
        error: errorMessage(error, "No se pudo crear el gasto."),
      });
    }
  },

  actualizarGasto: async (numero, data) => {
    set({ saving: true, error: null });
    try {
      await updateGasto(numero, data);
      set({ saving: false });
    } catch (error) {
      set({
        saving: false,
        error: errorMessage(error, "No se pudo actualizar el gasto."),
      });
    }
  },

  cancelarGasto: async (numero, usuario, motivo) => {
    set({ saving: true, error: null });
    try {
      await cancelGasto(numero, usuario, motivo);
      set({ saving: false });
    } catch (error) {
      set({
        saving: false,
        error: errorMessage(error, "No se pudo cancelar el gasto."),
      });
    }
  },

  crearReposicion: async (data) => {
    set({ saving: true, error: null });
    try {
      await createReposicion(data);
      set({ saving: false });
    } catch (error) {
      set({
        saving: false,
        error: errorMessage(error, "No se pudo crear la reposición."),
      });
    }
  },
}));
