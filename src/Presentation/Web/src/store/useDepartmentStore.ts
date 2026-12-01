import { create } from "zustand";
import { errorCargaDe, type ErrorCarga } from "./errorCarga";

import {
  GetAllDepartments,
  GetDepartmentById,
  DeleteDepartment,
  CreateDepartment,
  UpdateDepartment,
  type Departamento,
  type PaginaDepartamento,
  type OperationResponse,
} from "@/api/Departments";

interface DepartmentStore {
  departments: PaginaDepartamento | null;
  selectedDepartment: Departamento | null;

  isLoading: boolean;
  error: string | null;
  errorDetalle: ErrorCarga | null;

  getAllDep: (search: string, page: number, pageSize: number) => Promise<void>;

  getDepartmentById: (departmentId: number) => Promise<void>;

  deleteDepartment: (departmentId: number) => Promise<OperationResponse>;

  createDepartment: (
    department: Omit<Departamento, "codDep">,
  ) => Promise<OperationResponse>;

  updateDepartment: (
    departmentId: number,
    department: Partial<Omit<Departamento, "codDep">>,
  ) => Promise<OperationResponse>;
}

export const useDepartmentStore = create<DepartmentStore>((set) => ({
  // ============================================
  // ESTADO
  // ============================================

  departments: null,
  selectedDepartment: null,
  isLoading: false,
  error: null,
  errorDetalle: null,

  // ============================================
  // GET ALL
  // ============================================

  getAllDep: async (search, page, pageSize) => {
    set({
      isLoading: true,
      error: null,
    });

    try {
      const response = await GetAllDepartments(search, page, pageSize);

      set({
        departments: response,
        isLoading: false,
      });
    } catch (err) {
      const message =
        err instanceof Error ? err.message : "Error al cargar departamentos";

      set({
        error: message,
        isLoading: false,
      });
      set((state) => ({ errorDetalle: errorCargaDe(state.error, err) }));

      throw err;
    }
  },

  // ============================================
  // GET BY ID
  // ============================================

  getDepartmentById: async (departmentId) => {
    set({
      isLoading: true,
      error: null,
    });

    try {
      const department = await GetDepartmentById(departmentId);

      set({
        selectedDepartment: department,
        isLoading: false,
      });
    } catch (err) {
      const message =
        err instanceof Error ? err.message : "Error al obtener departamento";

      set({
        error: message,
        isLoading: false,
      });

      throw err;
    }
  },

  // ============================================
  // CREATE
  // ============================================

  createDepartment: async (department) => {
    set({
      isLoading: true,
      error: null,
    });

    try {
      const response = await CreateDepartment(department);

      if (!response.success) {
        set({
          error: response.message,
          isLoading: false,
        });

        return response;
      }

      set({
        isLoading: false,
        error: null,
      });

      return response;
    } catch (err) {
      const message =
        err instanceof Error ? err.message : "Error al crear departamento";

      set({
        error: message,
        isLoading: false,
      });

      throw err;
    }
  },
  // ============================================
  // UPDATE
  // ============================================
  updateDepartment: async (departmentId, department) => {
    set({
      isLoading: true,
      error: null,
    });

    try {
      const response = await UpdateDepartment(departmentId, department);

      if (!response.success) {
        set({
          error: response.message,
          isLoading: false,
        });

        return response;
      }

      set((state) => {
        if (!state.departments) {
          return {
            isLoading: false,
            error: null,
          };
        }

        const items = state.departments.items.map((item) =>
          item.codDep === departmentId
            ? {
                ...item,
                ...department,
                codDep: item.codDep,
              }
            : item,
        );

        return {
          departments: {
            ...state.departments,
            items,
          },
          selectedDepartment:
            state.selectedDepartment?.codDep === departmentId
              ? {
                  ...state.selectedDepartment,
                  ...department,
                  codDep: departmentId,
                }
              : state.selectedDepartment,
          isLoading: false,
          error: null,
        };
      });

      return response;
    } catch (err) {
      const message =
        err instanceof Error ? err.message : "Error al actualizar departamento";

      set({
        error: message,
        isLoading: false,
      });

      throw err;
    }
  },

  // ============================================
  // DELETE
  // ============================================

  deleteDepartment: async (departmentId) => {
    set({
      isLoading: true,
      error: null,
    });

    try {
      const response = await DeleteDepartment(departmentId);

      if (!response.success) {
        set({
          error: response.message,
          isLoading: false,
        });

        return response;
      }

      set((state) => {
        if (!state.departments) {
          return {
            isLoading: false,
          };
        }

        const items = state.departments.items.filter(
          (item) => item.codDep !== departmentId,
        );

        const newTotalItems = Math.max(0, state.departments.totalItems - 1);

        const pageSize = state.departments.pageSize;

        return {
          departments: {
            ...state.departments,
            items,
            totalItems: newTotalItems,
            totalPages: Math.max(1, Math.ceil(newTotalItems / pageSize)),
          },

          selectedDepartment:
            state.selectedDepartment?.codDep === departmentId
              ? null
              : state.selectedDepartment,

          isLoading: false,
          error: null,
        };
      });

      return response;
    } catch (err) {
      const message =
        err instanceof Error ? err.message : "Error al eliminar departamento";

      set({
        error: message,
        isLoading: false,
      });

      throw err;
    }
  },
}));
