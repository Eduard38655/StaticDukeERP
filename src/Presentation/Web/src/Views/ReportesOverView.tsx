import { useEffect } from "react";
import FilterReports from "./Reportes/FilterReports";
import OverOview from "./Reportes/OverView";
import { useReportStore } from "@/store/useReportStore";
import TableReports from "./Reportes/TableReports";
import Stadistics from "./Reportes/Stadistics";
import Pagination from "./clientes/Pagination";
import { PageHeader } from "@/components/ui/PageHeader";
import { FiSearch } from "react-icons/fi";

function ReportesOverView() {
  const page = useReportStore((state) => state.page);
  const totalItems = useReportStore((state) => state.totalItems);
  const totalPages = useReportStore((state) => state.totalPages);
  const reporte = useReportStore((state) => state.reporte);
  const loading = useReportStore((state) => state.loading);
  const period = useReportStore((state) => state.period);
  const referenceDate = useReportStore((state) => state.referenceDate);
  const fromDate = useReportStore((state) => state.fromDate);
  const toDate = useReportStore((state) => state.toDate);
  const employeeId = useReportStore((state) => state.employeeId);
  const getReports = useReportStore((state) => state.getReports);
  const setPage = useReportStore((state) => state.setPage);
  const search = useReportStore((state) => state.search);
  const setSearch = useReportStore((state) => state.setSearch);

  useEffect(() => {
    if (period === "custom" && (!fromDate || !toDate)) {
      return;
    }

    void getReports();
  }, [
    period,
    referenceDate,
    fromDate,
    toDate,
    employeeId,
    search,
    page,
    getReports,
  ]);

  return (
    <section aria-labelledby="reportes-overview-title" className="min-w-0 space-y-4">
      <PageHeader
        id="reportes-overview-title"
        context="Reportes"
        title="Resumen de ventas"
        description="Ventas, facturas e ITBIS del período, por empleado y cliente."
      />
      <FilterReports />
      <label className="relative block min-w-0 max-w-md">
        <span className="sr-only">Buscar por ID, factura, empleado o cliente</span>
        <FiSearch className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
        <input
          type="search"
          placeholder="Buscar por ID, factura, empleado o cliente..."
          value={search}
          onChange={(event) => {
            setSearch(event.target.value);
          }}
          className="h-10 w-full rounded-xl border border-border bg-card pl-10 text-sm"
        />
      </label>
      <OverOview />
      <Stadistics />
      <TableReports />
      <Pagination
        page={page}
        totalPages={totalPages || 1}
        totalItems={totalItems}
        currentItems={reporte.length}
        cargando={loading}
        onPageChange={setPage}
        countLabel="facturas"
      />
    </section>
  );
}

export default ReportesOverView;
