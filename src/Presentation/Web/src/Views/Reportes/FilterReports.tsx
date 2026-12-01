import { useEffect, useMemo } from "react";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { useReportStore } from "@/store/useReportStore";

const PERIODOS = [
  ["day", "Día"],
  ["week", "Semana"],
  ["month", "Mes"],
  ["year", "Año"],
  ["custom", "Personalizado"],
] as const;

const dateInputClass =
  "h-10 w-full rounded-xl border border-border bg-background px-3 text-sm outline-none focus:border-primary focus:ring-2 focus:ring-primary/15";

// Filtros del resumen de ventas (QA-UI-033): período segmentado, fechas con etiqueta encima y
// empleados con SearchableSelect en lugar del <select> nativo de 56 opciones.
export default function FilterReports() {
  const period = useReportStore((state) => state.period);
  const referenceDate = useReportStore((state) => state.referenceDate);
  const fromDate = useReportStore((state) => state.fromDate);
  const toDate = useReportStore((state) => state.toDate);
  const empleados = useReportStore((state) => state.empleados);
  const employeeId = useReportStore((state) => state.employeeId);
  const setPeriod = useReportStore((state) => state.setPeriod);
  const setReferenceDate = useReportStore((state) => state.setReferenceDate);
  const setFromDate = useReportStore((state) => state.setFromDate);
  const setToDate = useReportStore((state) => state.setToDate);
  const setEmployeeId = useReportStore((state) => state.setEmployeeId);
  const getEmployees = useReportStore((state) => state.getEmployees);

  useEffect(() => {
    void getEmployees();
  }, [getEmployees]);

  const employeeOptions = useMemo(
    () => [
      { value: "", text: "Todos los empleados" },
      ...empleados.map((empleado) => ({ value: String(empleado.codEmp), text: empleado.nomEmp })),
    ],
    [empleados],
  );

  const handleDateChange = (event: React.ChangeEvent<HTMLInputElement>) => {
    const value = event.target.value;

    if (!value) {
      return;
    }

    setReferenceDate(`${value}T00:00:00`);
  };

  const handleFromDate = (event: React.ChangeEvent<HTMLInputElement>) => {
    const value = event.target.value;

    setFromDate(value ? `${value}T00:00:00` : null);
  };

  const handleToDate = (event: React.ChangeEvent<HTMLInputElement>) => {
    const value = event.target.value;

    setToDate(value ? `${value}T00:00:00` : null);
  };

  const rangoInvalido = Boolean(
    fromDate && toDate && fromDate.substring(0, 10) > toDate.substring(0, 10),
  );

  return (
    <div className="grid min-w-0 gap-4 rounded-2xl border border-border bg-card p-4 shadow-sm sm:p-5">
      <div className="min-w-0">
        <p id="reporte-periodo" className="mb-1.5 text-xs font-semibold text-foreground">Período</p>
        <div
          role="group"
          aria-labelledby="reporte-periodo"
          className="segmented grid w-full max-w-full grid-cols-3 sm:flex sm:w-auto [&>button:last-child]:col-span-2"
        >
          {PERIODOS.map(([value, label]) => (
            <button
              key={value}
              type="button"
              aria-pressed={period === value}
              className="tap-target flex-1 whitespace-nowrap sm:flex-none"
              onClick={() => setPeriod(value)}
            >
              {label}
            </button>
          ))}
        </div>
      </div>

      <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {period !== "custom" ? (
          <div className="field">
            <label className="field-label" htmlFor="reporte-fecha">Fecha</label>
            <input
              id="reporte-fecha"
              type="date"
              value={referenceDate ? referenceDate.substring(0, 10) : ""}
              onChange={handleDateChange}
              className={dateInputClass}
            />
          </div>
        ) : (
          <>
            <div className="field">
              <label className="field-label" htmlFor="reporte-desde">Desde</label>
              <input
                id="reporte-desde"
                type="date"
                value={fromDate ? fromDate.substring(0, 10) : ""}
                onChange={handleFromDate}
                className={dateInputClass}
              />
            </div>

            <div className="field">
              <label className="field-label" htmlFor="reporte-hasta">Hasta</label>
              <input
                id="reporte-hasta"
                type="date"
                value={toDate ? toDate.substring(0, 10) : ""}
                min={fromDate ? fromDate.substring(0, 10) : undefined}
                onChange={handleToDate}
                className={dateInputClass}
              />
            </div>
          </>
        )}

        <div className="field min-w-0">
          <p className="field-label">Empleado</p>
          <SearchableSelect
            label="Filtrar por empleado"
            sheet={{ title: "Empleado", touch: true, showCode: true }}
            placeholder="Todos los empleados"
            value={employeeId === null ? "" : String(employeeId)}
            options={employeeOptions}
            onChange={(value) => setEmployeeId(value ? Number(value) : null)}
          />
        </div>
      </div>

      {period === "custom" && rangoInvalido ? (
        <p role="alert" className="text-sm text-destructive">La fecha Desde no puede ser mayor que la fecha Hasta.</p>
      ) : null}
    </div>
  );
}
