import { create } from "zustand";
import { errorCargaDe, type ErrorCarga } from "./errorCarga";
import { GetAllOrdenes, GetOrdenById } from "@/api/Ordenes";
import type {
  CalculosOrdenes,
  Orden,
  OrdenDetalleRespuesta,
} from "@/Types/Ordenes/Ordenes.type";

interface OrderStore {
  ordenes: Orden[];
  getById: OrdenDetalleRespuesta | null;
  totalItems: number;
  totalPages: number;
  calculos: CalculosOrdenes | null;
  loading: boolean;
  error: string | null;
  errorDetalle: ErrorCarga | null;

  cargarOrdenes: (
    search: string,
    page: number,
    pageSize: number,
  ) => Promise<void>;

  ObtenerOrderById: (numfac: number) => Promise<OrdenDetalleRespuesta | null>;
}

export const useOrderStore = create<OrderStore>((set) => ({
  ordenes: [],
  getById: null,
  totalItems: 0,
  totalPages: 1,
  calculos: null,
  loading: false,
  error: null,
  errorDetalle: null,
  cargarOrdenes: async (search, page, pageSize) => {
    set({ loading: true, error: null });

    try {
      const response = await GetAllOrdenes(search, page, pageSize);
      console.log(response, "sss");

      set({
        ordenes: response.items,
        totalItems: response.totalItems,
        totalPages: response.totalPages,
        calculos: response.calculos,
        loading: false,
      });
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudieron cargar las órdenes.",
      });
      set((state) => ({ errorDetalle: errorCargaDe(state.error, error) }));
    }
  },
  ObtenerOrderById: async (numfac) => {
    set({
      loading: true,
      error: null,
    });

    try {
      console.log("dddd");

      const response = await GetOrdenById(numfac);

      console.log("GetOrdenById:", response);

      set({
        getById: response,
        loading: false,
      });

      return response;
    } catch (error) {
      console.error(error);

      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "No se pudo cargar la orden.",
      });

      return null;
    }
  },
}));
