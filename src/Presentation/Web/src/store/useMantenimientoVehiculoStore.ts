import { create } from "zustand";
import { errorCargaDe, type ErrorCarga } from "./errorCarga";
import { createMantenimiento, deleteMantenimiento, getMantenimientos, updateMantenimiento, type MantenimientoInput, type MantenimientoKey } from "@/api/MantenimientoVehiculo";
import type { MantenimientoVehiculo } from "@/Types/mantenimientoVehiculo";

interface MantenimientoState {
  items: MantenimientoVehiculo[]; totalItems: number; totalPages: number; loading: boolean; saving: boolean; error: string | null; errorDetalle: ErrorCarga | null;
  cargar: (categoria: string, search: string, page: number, pageSize: number, modelId?: number, year?: number) => Promise<void>;
  crear: (categoria: string, data: MantenimientoInput) => Promise<boolean>; actualizar: (categoria: string, key: MantenimientoKey, data: MantenimientoInput) => Promise<boolean>; eliminar: (categoria: string, key: MantenimientoKey) => Promise<boolean>; limpiarError: () => void;
}
const message = (error: unknown, fallback: string) => error instanceof Error ? error.message : fallback;

export const useMantenimientoVehiculoStore = create<MantenimientoState>((set) => ({
  items: [], totalItems: 0, totalPages: 0, loading: false, saving: false, error: null, errorDetalle: null,
  cargar: async (categoria, search, page, pageSize, modelId, year) => { set({ loading: true, error: null }); try { const response = await getMantenimientos(categoria, search, page, pageSize, modelId, year); set({ items: response.items, totalItems: response.totalItems, totalPages: response.totalPages, loading: false }); } catch (error) { set({ loading: false, error: message(error, "No se pudieron cargar las compatibilidades.") }); set((state) => ({ errorDetalle: errorCargaDe(state.error, error) })); } },
  crear: async (categoria, data) => { set({ saving: true, error: null }); try { await createMantenimiento(categoria, data); set({ saving: false }); return true; } catch (error) { set({ saving: false, error: message(error, "No se pudo crear la compatibilidad.") }); return false; } },
  actualizar: async (categoria, key, data) => { set({ saving: true, error: null }); try { await updateMantenimiento(categoria, key, data); set({ saving: false }); return true; } catch (error) { set({ saving: false, error: message(error, "No se pudo actualizar la compatibilidad.") }); return false; } },
  eliminar: async (categoria, key) => { set({ saving: true, error: null }); try { await deleteMantenimiento(categoria, key); set({ saving: false }); return true; } catch (error) { set({ saving: false, error: message(error, "No se pudo eliminar la compatibilidad.") }); return false; } },
  limpiarError: () => set({ error: null }),
}));
