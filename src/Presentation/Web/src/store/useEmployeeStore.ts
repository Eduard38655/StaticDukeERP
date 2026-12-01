import { create } from "zustand";
import { eliminarEmpleado, EncontrarEmpleado } from "@/api/Empleados";
import type { EmpleadoDetalle } from "@/api/Empleados";

interface Employees {
  codEmp: number;
  nomEmp: string;
}

interface DeleteEmployeeResponse {
  success: boolean;
  message: string;
}

interface Userstore {
  users: Employees[];

  employee: EmpleadoDetalle | null;

  loading: boolean;
  error: string | null;

  deleteUser: (EmployeeId: number) => Promise<DeleteEmployeeResponse>;

  findUser: (EmployeeId: number) => Promise<void>;
}

export const useEmployeeStore = create<Userstore>((set) => ({
  users: [],

  employee: null,

  loading: false,
  error: null,

  // ==========================================
  // ELIMINAR
  // ==========================================

  deleteUser: async (EmployeeId) => {
    try {
      set({
        loading: true,
        error: null,
      });

      const response = await eliminarEmpleado(EmployeeId);

      set((state) => ({
        users: state.users.filter((user) => user.codEmp !== EmployeeId),
        loading: false,
      }));

      return response;
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "Error al eliminar el empleado",
      });

      throw error;
    }
  },

  // ==========================================
  // BUSCAR
  // ==========================================

  findUser: async (EmployeeId) => {
    try {
      set({
        loading: true,
        error: null,
      });

      const response = await EncontrarEmpleado(EmployeeId);

      console.log("Empleado encontrado:", response);

      set({
        employee: response,
        loading: false,
      });
    } catch (error) {
      set({
        loading: false,
        error:
          error instanceof Error
            ? error.message
            : "Error al encontrar el empleado",
      });

      throw error;
    }
  },
}));
