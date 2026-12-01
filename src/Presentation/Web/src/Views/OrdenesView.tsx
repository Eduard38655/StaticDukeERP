import { Access } from "@/modules/security/PermissionAccess";
import { useOrderStore } from "@/store/useOrderStore";
import { useEffect, useState } from "react";
import { MdEdit } from "react-icons/md";
import { FiFileText, FiSearch } from "react-icons/fi";
import dayjs from "dayjs";
import { PageHeader } from "@/components/ui/PageHeader";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";
import { errorParaAviso } from "@/store/errorCarga";
import DownloadPDF from "../Views/Ordenes/DownloadOrder";
import Pagination from "./clientes/Pagination";

const money = (value: number) =>
  value.toLocaleString("es-DO", { style: "currency", currency: "DOP" });

// Fechas nulas o centinela del legacy (1900, 2098…) se muestran como «--» (QA-UI-035, igual que QA-UI-017).
function fechaLegacy(value: Date | string | null | undefined): string {
  if (!value) return "--";
  const fecha = dayjs(value);
  if (!fecha.isValid() || fecha.year() <= 1900 || fecha.year() >= 2098) return "--";
  return fecha.format("DD/MM/YYYY");
}

function OrdenesView() {
  const OrdersData = useOrderStore((state) => state.ordenes);
  const CargarOrders = useOrderStore((state) => state.cargarOrdenes);

  const totalItems = useOrderStore((state) => state.totalItems);
  const totalPages = useOrderStore((state) => state.totalPages);
  const calculos = useOrderStore((state) => state.calculos);
  const loading = useOrderStore((state) => state.loading);
  const error = useOrderStore((state) => state.error);
  const errorDetalle = useOrderStore((state) => state.errorDetalle);

  const [page, setPage] = useState(1);
  const [OnEdit, SetEdit] = useState<number[]>([]);
  const [searchInput, setSearchInput] = useState("");
  const [search, setSearch] = useState("");

  // Cada consulta recorre todas las pre-facturas: esperar a que se deje de escribir en vez de lanzar
  // una petición por tecla, que se encolaban hasta el tiempo de espera (QA-UI-001/002).
  useEffect(() => {
    const timer = window.setTimeout(() => {
      setSearch(searchInput.trim());
      setPage(1);
    }, 400);
    return () => window.clearTimeout(timer);
  }, [searchInput]);

  useEffect(() => {
    void CargarOrders(search, page, 10);
  }, [page, CargarOrders, search]);

  useEffect(() => {
    const editables = OrdersData.flatMap((e) => {
      if (e.fecca === null || e.numfac === null) {
        return [];
      }

      const fechaInicial = new Date(e.fecca);
      const ahora = new Date();

      const diferencia = ahora.getTime() - fechaInicial.getTime();

      return diferencia > 24 * 60 * 60 * 1000 ? [e.numfac] : [];
    });

    SetEdit(editables);
  }, [OrdersData]);

  const metrics = [
    { label: "Ticket promedio", value: calculos ? money(calculos.ticketPromedio) : "RD$ 0.00" },
    { label: "Total facturado", value: calculos ? money(calculos.totalFacturado) : "RD$ 0.00" },
    { label: "Total de transacciones", value: calculos?.totalTransacciones.toLocaleString("es-DO") ?? "0" },
    { label: "Transacciones activas", value: calculos?.transaccionesActivas.toLocaleString("es-DO") ?? "0" },
  ];

  return (
    <section className="space-y-4 [&_button:not(:disabled)]:cursor-pointer" aria-labelledby="transacciones-title">
      <PageHeader
        id="transacciones-title"
        context="Comercial"
        title="Transacciones"
        description="Consulta el historial de facturas emitidas, filtra por fecha y descarga el comprobante."
      />

      <div className="grid grid-cols-2 gap-3 sm:gap-4 lg:grid-cols-4" aria-label="Resumen de órdenes">
        {metrics.map((metric) => (
          <article
            key={metric.label}
            className="min-w-0 rounded-2xl border border-border bg-card p-3.5 shadow-[0_8px_24px_rgba(23,32,51,0.03)] sm:p-5"
          >
            <p className="text-xs font-medium text-muted-foreground sm:text-sm">{metric.label}</p>
            <p className="mt-1.5 text-base font-semibold leading-tight tracking-[-0.03em] tabular-nums text-foreground [overflow-wrap:anywhere] sm:mt-3 sm:text-[22px]">
              {metric.value}
            </p>
          </article>
        ))}
      </div>

      <div className="overflow-hidden rounded-2xl border border-border bg-card shadow-sm">
        <div className="flex flex-col gap-3 border-b border-border p-4 lg:flex-row lg:items-center lg:justify-between">
          <div className="flex items-center gap-3">
            <div className="grid size-10 place-items-center rounded-xl bg-primary/[.08] text-primary">
              <FiFileText aria-hidden="true" />
            </div>
            <div>
              <h2 className="font-semibold text-foreground">Historial de facturas</h2>
              <p className="text-xs text-muted-foreground">
                {loading && OrdersData.length === 0 ? "Cargando..." : <><span className="font-semibold text-foreground">{totalItems}</span> transacciones</>}
              </p>
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <label className="flex min-w-0 flex-1 items-center gap-2 text-xs text-muted-foreground sm:flex-none">
              Desde
              <input
                type="date"
                className="h-10 min-w-0 flex-1 rounded-xl border border-border bg-background px-3 text-sm outline-none transition focus:border-primary focus:ring-2 focus:ring-primary/15 sm:flex-none"
              />
            </label>
            <label className="flex min-w-0 flex-1 items-center gap-2 text-xs text-muted-foreground sm:flex-none">
              Hasta
              <input
                type="date"
                className="h-10 min-w-0 flex-1 rounded-xl border border-border bg-background px-3 text-sm outline-none transition focus:border-primary focus:ring-2 focus:ring-primary/15 sm:flex-none"
              />
            </label>
            {/* En móvil el buscador va primero y a todo el ancho; las fechas, debajo (QA-UI-035). */}
            <label className="relative order-first min-w-0 basis-full sm:order-none sm:basis-auto">
              <span className="sr-only">Buscar por Id</span>
              <FiSearch
                className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
                aria-hidden="true"
              />
              <input
                type="text"
                placeholder="Buscar por Id..."
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
                className="h-10 w-full rounded-xl border border-border bg-background pl-9 pr-3 text-sm outline-none transition placeholder:text-muted-foreground focus:border-primary focus:ring-2 focus:ring-primary/15 sm:w-56"
              />
            </label>
          </div>
        </div>

        {error ? (
          <ErrorNotice className="m-4" error={errorParaAviso(error, errorDetalle)} onRetry={() => void CargarOrders(search, page, 10)} retrying={loading} />
        ) : null}

        {loading && OrdersData.length === 0 ? <ListSkeleton rows={6} label="Cargando transacciones..." /> : (
          <ResponsiveTable cardsBelow="lg" wrapperClassName="overflow-x-auto" aria-busy={loading} className="min-w-[1080px] w-full text-left text-[13px] [&_td]:py-2.5 [&_th]:py-2.5">
            <thead className="bg-muted/50 text-xs uppercase text-muted-foreground">
              <tr>
                <th className="px-4" scope="col">Factura</th>
                <th className="px-4" scope="col">Cliente</th>
                <th className="px-4" scope="col">Empleado</th>
                <th className="px-4 text-right" scope="col">Subtotal</th>
                <th className="px-4 text-right" scope="col">Descuento</th>
                <th className="px-4 text-right" scope="col">Itbis</th>
                <th className="px-4 text-right" scope="col">Total</th>
                <th className="px-4" scope="col">Fecha</th>
                <th className="px-4" scope="col">Estado</th>
                <th className="px-4 text-right" scope="col">
                  <span className="sr-only">Acciones</span>
                </th>
              </tr>
            </thead>

            <tbody className="divide-y divide-border">
              {OrdersData.length > 0 ? (
                OrdersData.map((e) => (
                  <tr key={e.numfac ?? `${e.factura}-${e.fecfac.toISOString()}`} className="hover:bg-muted/30">
                    <td className="px-4 font-mono">{e.numfac}</td>
                    <td className="px-4">{e.cliente}</td>
                    <td className="px-4">{e.empleado}</td>
                    <td className="px-4 text-right tabular-nums">{money(e.subtot)}</td>
                    <td className="px-4 text-right tabular-nums">{money(e.totdes)}</td>
                    <td className="px-4 text-right tabular-nums">{money(e.totitb)}</td>
                    <td className="px-4 text-right font-medium tabular-nums">{money(e.totfac)}</td>
                    <td className="px-4 whitespace-nowrap text-xs text-muted-foreground">
                      {fechaLegacy(e.fecca)} - {fechaLegacy(e.fecfac)}
                    </td>
                    <td className="px-4">
                      <span
                        className={`inline-flex items-center rounded-full px-2 py-0.5 text-xs font-medium ${
                          e.nulo ? "bg-amber-50 text-amber-700" : "bg-emerald-50 text-emerald-700"
                        }`}
                      >
                        {e.nulo ? "Abierta" : "Cerrada"}
                      </span>
                    </td>
                    <td className="px-4">
                      <div className="flex items-center justify-end gap-2">
                        {e.numfac !== null && OnEdit.includes(e.numfac) && (
                          <Access capability="modify"><button
                            type="button"
                            className="inline-grid size-9 place-items-center rounded-lg border border-border text-muted-foreground transition hover:border-primary/30 hover:bg-primary/5 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary active:bg-primary/10 pointer-coarse:size-11"
                            aria-label={`Editar factura ${e.numfac}`}
                            title="Editar"
                          >
                            <MdEdit aria-hidden="true" />
                          </button></Access>
                        )}

                        {e.numfac !== null && <DownloadPDF numfac={e.numfac} />}
                      </div>
                    </td>
                  </tr>
                ))
              ) : (
                <tr>
                  <td colSpan={10} className="py-16 text-center text-muted-foreground">
                    {error ? "No se pudieron cargar las transacciones." : "No hay transacciones para mostrar"}
                  </td>
                </tr>
              )}
            </tbody>
          </ResponsiveTable>
        )}

        <Pagination
          page={page}
          totalPages={totalPages || 1}
          totalItems={totalItems}
          currentItems={OrdersData.length}
          cargando={loading}
          onPageChange={setPage}
          countLabel="órdenes"
        />
      </div>
    </section>
  );
}

export default OrdenesView;
