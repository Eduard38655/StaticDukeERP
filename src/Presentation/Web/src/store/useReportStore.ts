import { create } from "zustand";

let ultimaSolicitud = 0;
let controladorSolicitud: AbortController | null = null;
import { GetAllReportsAsync, GetReportEmployeesAsync, type EmpleadoReporte } from "@/api/Reports";

interface Calculos {
  totalVendido: number;
  totalFacturas: number;
  ticketPromedio: number;
  itbisRecaudado: number;
}

interface ChartItem {
  label: string;
  total: number;
  facturas: number;
}

interface Reporte {
  numfac: string;
  reffac: string | null;
  fecfac: string;
  totfac: number;
  estado: number;
  itbis: number;
  subtotal: number;
  cliente: string | null;
  empleado: string | null;
}

interface ReportStore {
  empleados: EmpleadoReporte[];
  employeeId: number | null;
  reporte: Reporte[];

  calculos: Calculos | null;

  chart: ChartItem[];

  totalItems: number;

  totalPages: number;

  page: number;

  pageSize: number;

  period: "all" | "day" | "week" | "month" | "year" | "custom";

  referenceDate: string | null;

  fromDate: string | null;

  toDate: string | null;

  search: string;

  loading: boolean;

  error: string | null;

  setPeriod: (
    period: "all" | "day" | "week" | "month" | "year" | "custom",
  ) => void;

  setReferenceDate: (date: string | null) => void;

  setFromDate: (date: string | null) => void;

  setToDate: (date: string | null) => void;

  setSearch: (search: string) => void;

  setPage: (page: number) => void;

  getReports: () => Promise<void>;
  getEmployees: () => Promise<void>;
  setEmployeeId: (employeeId: number | null) => void;

  resetFilters: () => void;
}

export const useReportStore = create<ReportStore>((set, get) => ({
  reporte: [],
  empleados: [],
  employeeId: null,

  calculos: null,

  chart: [],

  totalItems: 0,

  totalPages: 0,

  page: 1,

  pageSize: 10,

  period: "week",

  referenceDate: null,

  fromDate: null,

  toDate: null,

  search: "",

  loading: false,

  error: null,

  setPeriod: (period) => {
    set({
      period,
      page: 1,
    });
  },

  setEmployeeId: (employeeId) => {
    set({ employeeId, page: 1 });
  },

  getEmployees: async () => {
    try {
      set({ empleados: await GetReportEmployeesAsync() });
    } catch {
      // Sin la lista el filtro queda en «Todos los empleados»; el reporte sigue funcionando.
      set({ empleados: [] });
    }
  },

  setReferenceDate: (date) => {
    set({
      referenceDate: date,
      page: 1,
    });
  },

  setFromDate: (date) => {
    set({
      fromDate: date,
      page: 1,
    });
  },

  setToDate: (date) => {
    set({
      toDate: date,
      page: 1,
    });
  },

  setSearch: (search) => {
    set({
      search,
      page: 1,
    });
  },

  setPage: (page) => {
    set({
      page,
    });
  },

  getReports: async () => {
    const solicitud = ++ultimaSolicitud;
    controladorSolicitud?.abort();
    controladorSolicitud = new AbortController();

    const {
      period,
      referenceDate,
      fromDate,
      toDate,
      employeeId,
      search,
      page,
      pageSize,
    } = get();

    set({
      loading: true,
      error: null,
      reporte: [],
      calculos: null,
      chart: [],
      totalItems: 0,
      totalPages: 0,
    });

    try {
      const response = await GetAllReportsAsync({
        period,
        referenceDate,
        fromDate,
        toDate,
        employeeId,
        search,
        page,
        pageSize,
        signal: controladorSolicitud.signal,
      });

      if (solicitud !== ultimaSolicitud) {
        return;
      }

      set({
        reporte: response.items ?? [],

        calculos: response.calculos ?? null,

        chart: response.chart ?? [],

        totalItems: response.totalItems ?? 0,

        totalPages: response.totalPages ?? 0,

        page: response.page ?? 1,

        pageSize: response.pageSize ?? pageSize,

        loading: false,

        error: null,
      });
    } catch (error) {
      if (solicitud !== ultimaSolicitud) {
        return;
      }

      if (error instanceof DOMException && error.name === "AbortError") {
        return;
      }

      set({
        reporte: [],

        calculos: null,

        chart: [],

        totalItems: 0,

        totalPages: 0,

        loading: false,

        error:
          error instanceof Error
            ? error.message
            : "Error al cargar los reportes.",
      });
    }
  },

  resetFilters: () => {
    set({
      period: "week",

      referenceDate: null,

      fromDate: null,

      toDate: null,

      search: "",

      page: 1,

      reporte: [],

      calculos: null,

      chart: [],

      totalItems: 0,

      totalPages: 0,

      error: null,
    });
  },
}));
