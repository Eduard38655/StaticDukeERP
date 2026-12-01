import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useState, type FormEvent } from "react";
import { FiPrinter, FiSearch } from "react-icons/fi";
import { useNavigate } from "react-router-dom";
import { PageHeader } from "@/components/ui/PageHeader";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";
import { getInvoices, type InvoiceSummary } from "@/modules/invoices/invoiceApi";
import { formatInvoiceDate } from "@/modules/invoices/invoiceFormatting";
import Pagination from "../clientes/Pagination";
import { isRequestCanceled, money } from "./components/facturacionShared";

const PAGE_SIZE = 20;

export default function FacturasListView() {
  const navigate = useNavigate();
  const [search, setSearch] = useState("");
  const [activeSearch, setActiveSearch] = useState("");
  const [page, setPage] = useState(1);
  const [items, setItems] = useState<InvoiceSummary[]>([]);
  const [totalItems, setTotalItems] = useState(0);
  const [totalPages, setTotalPages] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<unknown>(null);
  const [reload, setReload] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    void getInvoices(activeSearch, page, PAGE_SIZE, controller.signal)
      .then((response) => {
        if (controller.signal.aborted) return;
        setItems(response.items);
        setTotalItems(response.totalItems);
        setTotalPages(response.totalPages || 1);
        setError(null);
      })
      .catch((reason: unknown) => {
        if (!controller.signal.aborted && !isRequestCanceled(reason)) {
          setItems([]);
          setTotalItems(0);
          setTotalPages(1);
          setError(reason);
        }
      })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [activeSearch, page, reload]);

  const submitSearch = (event: FormEvent) => {
    event.preventDefault();
    setActiveSearch(search.trim());
    setPage(1);
    setReload(current => current + 1);
  };

  return (
    <section className="flex min-h-0 flex-col gap-3 text-[13px] lg:h-full" aria-labelledby="invoices-title">
      <div className="shrink-0">
        <PageHeader
          id="invoices-title"
          context="Inventario · Ventas"
          title="Facturas emitidas"
          description="Busca por número, NCF, placa o cliente para reimprimir una factura."
        />
      </div>
      <form onSubmit={submitSearch} className="shrink-0 flex gap-2 rounded-2xl border border-border bg-card p-3 shadow-sm">
        <input type="search" enterKeyHint="search" value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Buscar por número, NCF, placa o cliente" aria-label="Buscar facturas" className="min-h-9 min-w-0 flex-1 rounded-xl border border-border px-3 py-1.5 text-sm" />
        <button type="submit" className="tap-target inline-flex min-h-9 shrink-0 items-center gap-2 rounded-xl border border-border bg-card px-4 text-sm font-semibold hover:bg-muted active:bg-muted"><FiSearch aria-hidden="true" /><span className="max-sm:sr-only">Buscar</span></button>
      </form>
      <div aria-busy={loading} className="flex min-h-0 flex-1 flex-col overflow-hidden rounded-2xl border border-border bg-card shadow-sm">
        {error ? <ErrorNotice className="m-4" error={error} fallback="No se pudieron cargar las facturas." onRetry={() => setReload(current => current + 1)} retrying={loading} /> : null}
        {!error && !loading && items.length === 0 ? <p className="p-6 text-center text-sm text-muted-foreground">No se encontraron facturas.</p> : null}
        {loading ? <ListSkeleton rows={6} label="Cargando facturas..." /> : null}
        {!loading && items.length > 0 ? (
          <ResponsiveTable cardsBelow="lg" wrapperClassName="min-h-0 flex-1 overflow-auto" className="w-full text-left text-[13px]">
              <thead className="sticky top-0 bg-muted/50 text-xs uppercase text-muted-foreground">
                <tr>
                  <th className="px-4 py-2">Número</th>
                  <th className="px-4 py-2">NCF</th>
                  <th className="px-4 py-2">Cliente</th>
                  <th className="px-4 py-2">RNC</th>
                  <th className="px-4 py-2">Placa</th>
                  <th className="px-4 py-2">Tipo</th>
                  <th className="px-4 py-2 text-right">Total</th>
                  <th className="px-4 py-2"><span className="sr-only">Imprimir</span></th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {items.map((item) => (
                  <tr key={item.number} className="hover:bg-muted/30">
                    <td className="px-4 py-2 font-mono"><button type="button" onClick={() => navigate(`/inventario/factura/${encodeURIComponent(item.number)}`)} className="block text-left font-semibold text-primary underline-offset-2 hover:underline focus-visible:underline pointer-coarse:min-h-11" aria-label={`Consultar factura ${item.number}`}>{item.number}</button><span className="block text-xs font-sans font-normal text-muted-foreground">{formatInvoiceDate(item.date)}</span></td>
                    <td className="px-4 py-2 font-mono text-xs">{item.ncf || "Sin NCF"}</td>
                    <td className="px-4 py-2">{item.clientName}</td>
                    <td className="px-4 py-2 font-mono text-xs">{item.clientTaxId || "—"}</td>
                    <td className="px-4 py-2 font-mono">{item.plate || "—"}</td>
                    <td className="px-4 py-2">{item.invoiceKind === 1 ? "Crédito" : "Contado"}</td>
                    <td className="px-4 py-2 text-right tabular-nums">{money.format(item.total)}</td>
                    <td className="px-4 py-2">
                      <Access capability="print"><button
                        type="button"
                        onClick={() => navigate(`/inventario/factura/${encodeURIComponent(item.number)}/imprimir`)}
                        className="grid size-8 place-items-center rounded-lg text-muted-foreground hover:bg-muted hover:text-primary active:bg-muted pointer-coarse:size-11"
                        aria-label={`Imprimir factura ${item.number}`}
                      >
                        <FiPrinter />
                      </button></Access>
                    </td>
                  </tr>
                ))}
              </tbody>
          </ResponsiveTable>
        ) : null}
        <Pagination page={page} totalPages={totalPages} totalItems={totalItems} currentItems={items.length} cargando={loading} onPageChange={setPage} countLabel="facturas" />
      </div>
    </section>
  );
}
