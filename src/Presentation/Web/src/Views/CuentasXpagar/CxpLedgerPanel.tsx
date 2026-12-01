import type { ReactNode } from "react";
import { FiSearch } from "react-icons/fi";
import Pagination from "../clientes/Pagination";

interface CxpLedgerPanelProps {
  title: string;
  description: string;
  search: string;
  onSearch: (value: string) => void;
  placeholder: string;
  page: number;
  onPageChange: (page: number) => void;
  totalPages: number;
  totalItems: number;
  currentItems: number;
  loading: boolean;
  children: ReactNode;
}

export function CxpLedgerPanel({ title, description, search, onSearch, placeholder, page, onPageChange, totalPages, totalItems, currentItems, loading, children }: CxpLedgerPanelProps) {
  return (
    <section className="cxp-card" aria-label={title}>
      <header className="cxp-card-heading"><div><h2>{title}</h2><p>{description}</p></div><span className="badge badge-neutral">{totalItems} registros</span></header>
      <form role="search" className="border-b border-border p-4" onSubmit={(event) => event.preventDefault()}>
        <label className="relative block max-w-lg">
          <span className="sr-only">Buscar {title.toLocaleLowerCase("es-DO")}</span>
          <FiSearch className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
          <input type="search" className="w-full !pl-10 text-sm" value={search} onChange={(event) => onSearch(event.target.value)} placeholder={placeholder} />
        </label>
      </form>
      <div className="cxp-table-scroll" tabIndex={0} role="region" aria-label={`Listado de ${title.toLocaleLowerCase("es-DO")}`} aria-busy={loading}>{children}</div>
      <Pagination page={page} totalPages={Math.max(totalPages, 1)} totalItems={totalItems} currentItems={currentItems} cargando={loading} onPageChange={onPageChange} />
    </section>
  );
}
