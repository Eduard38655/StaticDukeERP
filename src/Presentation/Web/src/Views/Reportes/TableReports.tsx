import { useReportStore } from "@/store/useReportStore";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";

const money = new Intl.NumberFormat("es-DO", { style: "currency", currency: "DOP" });
const dateTime = new Intl.DateTimeFormat("es-DO", { dateStyle: "short", timeStyle: "short" });

export default function ReportsTable() {
  const reporte = useReportStore((state) => state.reporte);

  const loading = useReportStore((state) => state.loading);

  const error = useReportStore((state) => state.error);

  const getReports = useReportStore((state) => state.getReports);

  if (loading) {
    return (
      <div className="rounded-2xl border border-border bg-card">
        <ListSkeleton rows={5} label="Cargando reportes..." />
      </div>
    );
  }

  if (error) {
    return <ErrorNotice error={error} onRetry={() => void getReports()} />;
  }

  if (reporte.length === 0) {
    return (
      <p className="rounded-2xl border border-dashed border-border bg-card p-6 text-center text-sm text-muted-foreground">
        No hay información para el período seleccionado.
      </p>
    );
  }

  return (
    <div className="rounded-2xl border border-border bg-card">
      <ResponsiveTable wrapperClassName="overflow-x-auto rounded-2xl" className="w-full text-sm">
        <thead>
          <tr>
            <th>Factura</th>

            <th>Referencia</th>

            <th>Fecha</th>

            <th>Cliente</th>

            <th>Empleado</th>

            <th className="text-right">Subtotal</th>

            <th className="text-right">ITBIS</th>

            <th className="text-right">Total</th>
          </tr>
        </thead>

        <tbody>
          {reporte.map((item) => (
            <tr key={item.numfac}>
              <td className="font-mono">{item.numfac}</td>

              <td>{item.reffac}</td>

              <td className="whitespace-nowrap">{dateTime.format(new Date(item.fecfac))}</td>

              <td>{item.cliente ?? "Sin cliente"}</td>

              <td>{item.empleado ?? "Sin empleado"}</td>

              <td className="num">{money.format(item.subtotal)}</td>

              <td className="num">{money.format(item.itbis)}</td>

              <td className="num font-semibold">{money.format(item.totfac)}</td>
            </tr>
          ))}
        </tbody>
      </ResponsiveTable>
    </div>
  );
}
