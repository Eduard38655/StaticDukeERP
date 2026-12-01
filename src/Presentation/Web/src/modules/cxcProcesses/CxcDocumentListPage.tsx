import { useEffect, useRef, useState } from "react";
import { Link, Navigate, useParams } from "react-router-dom";
import { FiArrowLeft, FiPlus, FiSearch } from "react-icons/fi";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { Access } from "@/modules/security/PermissionAccess";
import { isCxcSlug } from "@/modules/security/routes/cxc";
import { isRequestCanceled, message } from "@/Views/facturas/components/facturacionShared";
import { listCxcDocuments, type CxcListFilter, type CxcListRow } from "./cxcProcessesApi";
import { cxcKinds, formatDate, money, monthStart, today } from "./cxcProcessLogic";
import { Alert, CustomerPicker, Field, buttonClass, inputClass, primaryClass } from "./CxcShared";

const statusOptions = [{ value: "all", text: "Todos" }, { value: "active", text: "Activos" }, { value: "cancelled", text: "Anulados" }];

/** Consultas 59–63, 109 y 110: lista filtrada que reutiliza los endpoints de reportes CxC. */
export default function CxcDocumentListPage() {
  const { slug = "" } = useParams<{ slug: string }>();
  const [filter, setFilter] = useState<CxcListFilter>(() => ({ from: monthStart(today()), to: today(), customerId: "", status: "all", noteType: "credit" }));
  const [rows, setRows] = useState<CxcListRow[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const controller = useRef<AbortController | null>(null);

  const load = (current: CxcListFilter) => {
    if (!isCxcSlug(slug)) return;
    controller.current?.abort();
    const next = new AbortController();
    controller.current = next;
    setLoading(true); setError(null);
    listCxcDocuments(slug, current, next.signal)
      .then((result) => { if (!next.signal.aborted) setRows(result); })
      .catch((reason: unknown) => { if (!isRequestCanceled(reason)) setError(message(reason, "No se pudo consultar los documentos.")); })
      .finally(() => { if (!next.signal.aborted) setLoading(false); });
  };

  useEffect(() => {
    setRows(null);
    load(filter);
    return () => controller.current?.abort();
    // Al cambiar de proceso se vuelve a consultar con los filtros vigentes.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [slug]);

  if (!isCxcSlug(slug)) return <Navigate to="/cuentas-x-cobrar" replace />;
  const info = cxcKinds[slug];
  const total = rows?.filter((row) => !row.cancelled).reduce((sum, row) => sum + row.total, 0) ?? 0;
  const withBalance = rows?.some((row) => row.balance !== null) ?? false;

  return <section className="mx-auto flex max-w-6xl flex-col gap-4 p-3 sm:p-5">
    <PageHeader id="cxc-lista" context="Cuentas por cobrar" title={info.title} description={info.description}
      action={<div className="flex flex-wrap gap-2">
        <Link className={buttonClass} to="/cuentas-x-cobrar"><FiArrowLeft />Procesos</Link>
        {slug === "cobros-adelantado" ? <Access capability="create"><Link className={buttonClass} to="/cuentas-x-cobrar/cobros-adelantado/aplicar">Aplicar a facturas</Link></Access> : null}
        <Access capability="create"><Link className={primaryClass} to={`/cuentas-x-cobrar/${slug}/nuevo`}><FiPlus />Nuevo</Link></Access>
      </div>} />
    <form className="grid gap-3 rounded-2xl border border-border bg-card p-4 shadow-sm sm:grid-cols-2 lg:grid-cols-5"
      onSubmit={(event) => { event.preventDefault(); load(filter); }}>
      <Field label="Desde"><input type="date" className={inputClass} value={filter.from} required onChange={(event) => setFilter({ ...filter, from: event.target.value })} /></Field>
      <Field label="Hasta"><input type="date" className={inputClass} value={filter.to} required onChange={(event) => setFilter({ ...filter, to: event.target.value })} /></Field>
      {slug !== "otros-ingresos" ? <div className="lg:col-span-1"><CustomerPicker value={filter.customerId} label="Cliente (opcional)"
        onChange={(customerId) => setFilter({ ...filter, customerId })} /></div> : null}
      <SearchableSelect label="Estatus" placeholder="Estatus" value={filter.status} options={statusOptions}
        onChange={(status) => setFilter({ ...filter, status: status as CxcListFilter["status"] })} />
      {slug === "notas-debito-credito" ? <SearchableSelect label="Tipo de nota" placeholder="Tipo" value={filter.noteType}
        options={[{ value: "credit", text: "Crédito" }, { value: "debit", text: "Débito" }]}
        onChange={(noteType) => setFilter({ ...filter, noteType: noteType as CxcListFilter["noteType"] })} /> : null}
      <div className="flex items-end gap-2">
        {filter.customerId ? <button type="button" className={buttonClass} onClick={() => setFilter({ ...filter, customerId: "" })}>Quitar cliente</button> : null}
        <button type="submit" className={primaryClass} disabled={loading}><FiSearch />{loading ? "Consultando…" : "Consultar"}</button>
      </div>
    </form>
    {error ? <Alert>{error}</Alert> : null}
    {loading && !rows ? <p className="rounded-2xl border border-border bg-card p-6 text-center text-sm text-muted-foreground">Cargando documentos…</p> : null}
    {rows && rows.length === 0 ? <p className="rounded-2xl border border-border bg-card p-6 text-center text-sm text-muted-foreground">No hay documentos con estos filtros (máximo 366 días por consulta).</p> : null}
    {rows && rows.length > 0 ? <div className="rounded-2xl border border-border bg-card shadow-sm">
      <div className="flex flex-wrap justify-between gap-2 border-b border-border px-4 py-3 text-sm">
        <span>{rows.length} documento(s)</span><span className="font-semibold tabular-nums">Total activos {money.format(total)}</span>
      </div>
      <ul className="divide-y divide-border md:hidden">
        {rows.map((row) => <li key={row.document}><Link className="flex flex-col gap-1 px-4 py-3 hover:bg-muted/40" to={`/cuentas-x-cobrar/${slug}/${encodeURIComponent(row.document)}`}>
          <span className="flex justify-between gap-2 font-mono text-sm font-semibold">{row.document}<span className="tabular-nums">{money.format(row.total)}</span></span>
          <span className="text-sm">{row.name || "—"}</span>
          <span className="flex justify-between gap-2 text-xs text-muted-foreground"><span>{formatDate(row.date)} · {row.detail}</span><Status row={row} /></span>
        </Link></li>)}
      </ul>
      <table className="hidden w-full text-left text-sm md:table">
        <thead className="border-b border-border text-xs uppercase tracking-wide text-muted-foreground"><tr>
          <th className="px-4 py-2">Documento</th><th className="px-4 py-2">Fecha</th><th className="px-4 py-2">Cliente / nombre</th>
          <th className="px-4 py-2">Detalle</th><th className="px-4 py-2 text-right">Total</th>{withBalance ? <th className="px-4 py-2 text-right">Balance</th> : null}<th className="px-4 py-2">Estatus</th>
        </tr></thead>
        <tbody className="divide-y divide-border">{rows.map((row) => <tr key={row.document} className={row.cancelled ? "text-muted-foreground" : ""}>
          <td className="px-4 py-2 font-mono"><Link className="text-primary underline-offset-2 hover:underline" to={`/cuentas-x-cobrar/${slug}/${encodeURIComponent(row.document)}`}>{row.document}</Link></td>
          <td className="px-4 py-2">{formatDate(row.date)}</td><td className="px-4 py-2">{row.name || "—"}</td>
          <td className="max-w-xs truncate px-4 py-2" title={row.detail}>{row.detail || "—"}</td>
          <td className="px-4 py-2 text-right tabular-nums">{money.format(row.total)}</td>
          {withBalance ? <td className="px-4 py-2 text-right tabular-nums">{row.balance === null ? "—" : money.format(row.balance)}</td> : null}
          <td className="px-4 py-2"><Status row={row} /></td>
        </tr>)}</tbody>
      </table>
    </div> : null}
  </section>;
}

function Status({ row }: { row: CxcListRow }) {
  return <span className={`rounded-full px-2 py-0.5 text-xs font-semibold ${row.cancelled ? "bg-red-100 text-red-700" : "bg-muted text-foreground"}`}>{row.status}</span>;
}
