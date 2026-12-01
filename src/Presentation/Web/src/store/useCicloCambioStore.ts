import { create } from "zustand";
import { errorCargaDe, type ErrorCarga } from "./errorCarga";
import { createCicloCambio, deleteCicloCambio, getCiclosCambio, updateCicloCambio, type CicloInput } from "@/api/CiclosCambio";
import type { CicloCambio } from "@/Types/cicloCambio";
interface CicloState { ciclos: CicloCambio[]; totalItems: number; totalPages: number; loading: boolean; saving: boolean; error: string | null; errorDetalle: ErrorCarga | null; cargar: (search: string, page: number, pageSize: number) => Promise<void>; crear: (data: CicloInput) => Promise<boolean>; actualizar: (id: number, data: CicloInput) => Promise<boolean>; eliminar: (id: number) => Promise<boolean>; limpiarError: () => void; }
const message = (error: unknown, fallback: string) => error instanceof Error ? error.message : fallback;
export const useCicloCambioStore = create<CicloState>((set) => ({
  ciclos: [], totalItems: 0, totalPages: 0, loading: false, saving: false, error: null, errorDetalle: null,
  cargar: async (search, page, pageSize) => { set({ loading: true, error: null }); try { const response = await getCiclosCambio(search, page, pageSize); set({ ciclos: response.items, totalItems: response.totalItems, totalPages: response.totalPages, loading: false }); } catch (error) { set({ loading: false, error: message(error, "No se pudieron cargar los ciclos.") }); set((state) => ({ errorDetalle: errorCargaDe(state.error, error) })); } },
  crear: async (data) => { set({ saving: true, error: null }); try { await createCicloCambio(data); set({ saving: false }); return true; } catch (error) { set({ saving: false, error: message(error, "No se pudo crear el ciclo.") }); return false; } },
  actualizar: async (id, data) => { set({ saving: true, error: null }); try { await updateCicloCambio(id, data); set({ saving: false }); return true; } catch (error) { set({ saving: false, error: message(error, "No se pudo actualizar el ciclo.") }); return false; } },
  eliminar: async (id) => { set({ saving: true, error: null }); try { await deleteCicloCambio(id); set({ saving: false }); return true; } catch (error) { set({ saving: false, error: message(error, "No se pudo eliminar el ciclo.") }); return false; } },
  limpiarError: () => set({ error: null }),
}));
