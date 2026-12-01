import { solicitar } from "@/lib/http";
import { z } from "zod";

export type ReportPeriod = "all" | "day" | "week" | "month" | "year" | "custom";

export interface GetReportsParams {
  period: ReportPeriod;

  referenceDate?: string | null;

  fromDate?: string | null;

  toDate?: string | null;

  employeeId?: number | null;

  search?: string;

  page?: number;

  pageSize?: number;
}

export interface GetReportsOptions {
  signal?: AbortSignal;
}

export const GetAllReportsAsync = async ({
  period,
  referenceDate = null,
  fromDate = null,
  toDate = null,
  employeeId = null,
  search = "",
  page = 1,
  pageSize = 10,
  signal,
}: GetReportsParams & GetReportsOptions) => {
  return solicitar({ method: "GET", url: "/api/reports", signal,
    params: { period, referenceDate, fromDate, toDate, employeeId, search: search.trim(), page, pageSize },
  }, z.object({
    items: z.array(z.object({ numfac: z.string(), reffac: z.string().nullable(), fecfac: z.string(),
      totfac: z.number(), estado: z.number(), itbis: z.number(), subtotal: z.number(),
      cliente: z.string().nullable(), empleado: z.string().nullable() })),
    calculos: z.object({ totalVendido: z.number(), totalFacturas: z.number(), ticketPromedio: z.number(), itbisRecaudado: z.number() }),
    chart: z.array(z.object({ label: z.string(), total: z.number(), facturas: z.number() })),
    totalItems: z.number(), totalPages: z.number(), page: z.number(), pageSize: z.number(),
  }));
};

const empleadoReporteSchema = z.object({ codEmp: z.number(), nomEmp: z.string() });
export type EmpleadoReporte = z.infer<typeof empleadoReporteSchema>;

/** Vendedores del reporte (permiso 21); no usa el listado de Nómina, que exige otro permiso. */
export const GetReportEmployeesAsync = () =>
  solicitar({ method: "GET", url: "/api/reports/employees" }, z.array(empleadoReporteSchema));
