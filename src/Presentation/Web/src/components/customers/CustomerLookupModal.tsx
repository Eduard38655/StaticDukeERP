import { useEffect, useRef, useState, type KeyboardEvent } from "react";
import { FiCheckCircle, FiSearch, FiX } from "react-icons/fi";
import {
  searchOrderCustomers,
  type CustomerLookup,
  type CustomerSearchBy,
} from "@/modules/salesOrders/salesOrderApi";
import Pagination from "@/Views/clientes/Pagination";
import { FieldLabel, isRequestCanceled, message } from "@/Views/facturas/components/facturacionShared";

/**
 * Consulta de clientes (pantalla legacy "Consulta de Clientes"): búsqueda por nombre, código, RNC o
 * teléfono, lista navegable con el teclado (↑ ↓, Enter elige, Esc retorna) y panel con los datos de
 * contacto, vendedor y ruta del cliente resaltado.
 */

const PAGE_SIZE = 25;
const SEARCH_DELAY_MS = 300;

const SEARCH_OPTIONS: Array<{ value: CustomerSearchBy; label: string }> = [
  { value: "nombre", label: "Nombre" },
  { value: "codigo", label: "Código" },
  { value: "rnc", label: "RNC / Cédula" },
  { value: "telefono", label: "Teléfono" },
];

export interface CustomerLookupModalProps {
  /** Código del cliente actual: se resalta si aparece en la primera página. */
  selectedCode?: number | null;
  initialSearch?: string;
  onSelect: (customer: CustomerLookup) => void;
  onCancel: () => void;
}

export default function CustomerLookupModal({ selectedCode = null, initialSearch = "", onSelect, onCancel }: CustomerLookupModalProps) {
  const [search, setSearch] = useState(initialSearch);
  const [searchBy, setSearchBy] = useState<CustomerSearchBy>("nombre");
  const [activeSearch, setActiveSearch] = useState(initialSearch.trim());
  const [page, setPage] = useState(1);
  const [items, setItems] = useState<CustomerLookup[]>([]);
  const [totalItems, setTotalItems] = useState(0);
  const [totalPages, setTotalPages] = useState(1);
  const [highlighted, setHighlighted] = useState(0);
  // Clave de la última consulta resuelta: "cargando" se deriva en el render en vez de fijarse en el efecto.
  const [loadedKey, setLoadedKey] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const listRef = useRef<HTMLTableSectionElement>(null);

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setActiveSearch(search.trim());
      setPage(1);
    }, SEARCH_DELAY_MS);
    return () => window.clearTimeout(timer);
  }, [search]);

  const requestKey = `${searchBy}|${activeSearch}|${page}`;
  const loading = loadedKey !== requestKey;

  useEffect(() => {
    const controller = new AbortController();
    const key = `${searchBy}|${activeSearch}|${page}`;
    void searchOrderCustomers(activeSearch, searchBy, page, PAGE_SIZE, controller.signal)
      .then((response) => {
        setItems(response.items);
        setTotalItems(response.totalItems);
        setTotalPages(response.totalPages || 1);
        const current = response.items.findIndex((item) => item.code === selectedCode);
        setHighlighted(current >= 0 ? current : 0);
        setError(null);
      })
      .catch((reason: unknown) => {
        if (!isRequestCanceled(reason)) setError(message(reason, "No se pudieron cargar los clientes."));
      })
      .finally(() => { if (!controller.signal.aborted) setLoadedKey(key); });
    return () => controller.abort();
  }, [activeSearch, searchBy, page, selectedCode]);

  useEffect(() => {
    listRef.current?.querySelector<HTMLElement>(`[data-index="${highlighted}"]`)?.scrollIntoView({ block: "nearest" });
  }, [highlighted]);

  const current = items[highlighted] ?? null;

  const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (event.key === "ArrowDown") {
      event.preventDefault();
      setHighlighted((index) => Math.min(index + 1, Math.max(items.length - 1, 0)));
    } else if (event.key === "ArrowUp") {
      event.preventDefault();
      setHighlighted((index) => Math.max(index - 1, 0));
    } else if (event.key === "Enter") {
      event.preventDefault();
      if (current) onSelect(current);
    } else if (event.key === "Escape") {
      event.preventDefault();
      event.stopPropagation();
      onCancel();
    }
  };

  return (
    <div className="fixed inset-0 z-50 grid place-items-center overflow-y-auto bg-slate-950/50 p-4 backdrop-blur-[2px]" onMouseDown={(event) => { if (event.target === event.currentTarget) onCancel(); }}>
      <div onKeyDown={handleKeyDown} className="my-auto flex max-h-[90vh] w-full max-w-3xl flex-col overflow-hidden rounded-2xl border border-border bg-card shadow-2xl" role="dialog" aria-modal="true" aria-labelledby="customer-lookup-title">
        <div className="flex items-start justify-between gap-4 border-b border-border px-5 py-3.5">
          <div>
            <p className="text-xs font-semibold uppercase tracking-wider text-primary">Clientes</p>
            <h2 id="customer-lookup-title" className="mt-0.5 text-lg font-bold">Consulta de clientes</h2>
          </div>
          <button type="button" onClick={onCancel} className="grid size-9 shrink-0 place-items-center rounded-lg text-muted-foreground hover:bg-muted" aria-label="Cerrar"><FiX /></button>
        </div>

        <div className="grid gap-2 border-b border-border px-5 py-3 sm:grid-cols-[minmax(0,1fr)_180px]">
          <label className="relative block">
            <span className="sr-only">Buscar cliente</span>
            <FiSearch className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-muted-foreground" />
            <input autoFocus value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Escribe para buscar" className="w-full rounded-xl border border-border py-2 pl-9 pr-3 text-sm" />
          </label>
          <label className="flex items-center gap-2 text-sm">
            <span className="shrink-0 font-medium text-muted-foreground">Buscar por</span>
            <select value={searchBy} onChange={(event) => { setSearchBy(event.target.value as CustomerSearchBy); setPage(1); }} className="w-full rounded-xl border border-border px-2 py-2 text-sm">
              {SEARCH_OPTIONS.map((option) => <option key={option.value} value={option.value}>{option.label}</option>)}
            </select>
          </label>
        </div>

        <div className="min-h-48 flex-1 overflow-y-auto">
          {error ? <p className="m-4 rounded-xl border border-red-100 bg-red-50 px-4 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}
          {!error && !loading && items.length === 0 ? <p className="p-6 text-center text-sm text-muted-foreground">No se encontraron clientes.</p> : null}
          {items.length > 0 ? (
            <table className="w-full text-left text-[13px]">
              <thead className="sticky top-0 bg-muted text-xs uppercase text-muted-foreground">
                <tr><th className="px-4 py-2">Nombre</th><th className="w-24 px-4 py-2 text-right">Código</th><th className="w-36 px-4 py-2">Teléfono</th></tr>
              </thead>
              <tbody ref={listRef} className="divide-y divide-border">
                {items.map((item, index) => (
                  <tr
                    key={item.code}
                    data-index={index}
                    aria-selected={index === highlighted}
                    onClick={() => setHighlighted(index)}
                    onDoubleClick={() => onSelect(item)}
                    className={`cursor-pointer ${index === highlighted ? "bg-primary/10 font-medium text-primary" : "hover:bg-muted/40"}`}
                  >
                    <td className="px-4 py-1.5">{item.name}</td>
                    <td className="px-4 py-1.5 text-right font-mono text-xs">{item.code}</td>
                    <td className="px-4 py-1.5 font-mono text-xs">{item.phone || "—"}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          ) : null}
        </div>

        <Pagination page={page} totalPages={totalPages} totalItems={totalItems} currentItems={items.length} cargando={loading} onPageChange={setPage} countLabel="clientes" />

        <dl className="grid gap-x-4 gap-y-2 border-t border-border bg-muted/30 px-5 py-3 text-sm sm:grid-cols-6">
          <Detail label="Dirección" value={current?.address} className="sm:col-span-3" />
          <Detail label="Email" value={current?.email} className="sm:col-span-3" />
          <Detail label="Ciudad" value={current?.city} className="sm:col-span-3" />
          <Detail label="Teléfono" value={current?.phone} />
          <Detail label="Fax" value={current?.fax} />
          <Detail label="Celular" value={current?.mobile} />
          <Detail label="Vendedor" value={current?.salespersonName} className="sm:col-span-3" />
          <Detail label="Ruta" value={current?.routeName} className="sm:col-span-1" />
          <Detail label="RNC / Cédula" value={current?.taxId} className="sm:col-span-2" />
        </dl>

        <div className="grid grid-cols-2 gap-2 border-t border-border px-5 py-3">
          <button type="button" disabled={!current} onClick={() => { if (current) onSelect(current); }} className="inline-flex items-center justify-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground shadow-sm hover:opacity-90 disabled:opacity-50">
            <FiCheckCircle />Elegir
          </button>
          <button type="button" onClick={onCancel} className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium hover:bg-muted">Retornar</button>
        </div>
      </div>
    </div>
  );
}

function Detail({ label, value, className = "" }: { label: string; value?: string; className?: string }) {
  return (
    <div className={`min-w-0 ${className}`}>
      <dt><FieldLabel>{label}</FieldLabel></dt>
      <dd className="truncate rounded-lg border border-border bg-card px-2.5 py-1.5 text-[13px]" title={value || undefined}>{value || "—"}</dd>
    </div>
  );
}
