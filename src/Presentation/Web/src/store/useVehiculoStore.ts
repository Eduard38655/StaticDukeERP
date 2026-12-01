import { create } from "zustand";
import { errorCargaDe, type ErrorCarga } from "./errorCarga";
import { createVehiculo, deleteVehiculo, getVehiculos, updateVehiculo, type VehiculoInput } from "@/api/Vehiculos";
import type { Vehiculo } from "@/Types/vehiculo";

interface VehiculoState {
  vehiculos: Vehiculo[]; totalItems: number; totalPages: number; loading: boolean; saving: boolean; error: string | null; errorDetalle: ErrorCarga | null;
  cargar: (search: string, page: number, pageSize: number) => Promise<void>;
  crear: (data: VehiculoInput) => Promise<boolean>; actualizar: (id: number, data: VehiculoInput) => Promise<boolean>; eliminar: (id: number) => Promise<boolean>; limpiarError: () => void;
}

const message = (error: unknown, fallback: string) => error instanceof Error ? error.message : fallback;

export const useVehiculoStore = create<VehiculoState>((set) => ({
  vehiculos: [], totalItems: 0, totalPages: 0, loading: false, saving: false, error: null, errorDetalle: null,
  cargar: async (search, page, pageSize) => {
    set({ loading: true, error: null });
    try { const response = await getVehiculos(search, page, pageSize); set({ vehiculos: response.items, totalItems: response.totalItems, totalPages: response.totalPages, loading: false }); }
    catch (error) { set({ loading: false, error: message(error, "No se pudieron cargar los vehículos.") }); set((state) => ({ errorDetalle: errorCargaDe(state.error, error) })); }
  },
  crear: async (data) => { set({ saving: true, error: null }); try { await createVehiculo(data); set({ saving: false }); return true; } catch (error) { set({ saving: false, error: message(error, "No se pudo crear el vehículo.") }); return false; } },
  actualizar: async (id, data) => { set({ saving: true, error: null }); try { await updateVehiculo(id, data); set({ saving: false }); return true; } catch (error) { set({ saving: false, error: message(error, "No se pudo actualizar el vehículo.") }); return false; } },
  eliminar: async (id) => { set({ saving: true, error: null }); try { await deleteVehiculo(id); set({ saving: false }); return true; } catch (error) { set({ saving: false, error: message(error, "No se pudo eliminar el vehículo.") }); return false; } },
  limpiarError: () => set({ error: null }),
}));
