import { useEffect, useState, type FormEvent } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { FiArrowLeft, FiPrinter, FiSearch } from "react-icons/fi";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { getHistoryDocument, type DocumentDetail, type DocumentKind } from "@/modules/documentHistory/documentHistoryApi";
import { useAccess } from "@/modules/security/useAccess";
import { getSalesStatistics, type SalesStatistics, type StatisticsFilter } from "./processApi";
import { Field, Notice, buttonClass, inputClass, panelClass, primaryButtonClass } from "./ProcessUi";
import { addDays, errorMessage, formatDate, formatMoney, formatQuantity, todayInSantoDomingo } from "./processDraft";

const groups = [
  { value: "product", text: "Por producto" }, { value: "customer", text: "Por cliente" },
  { value: "month", text: "Por mes" }, { value: "day", text: "Por día" },
];

/** 111 Estadísticas de ventas (legacy invconconduce) sobre view_inv_movimiento_ventas. */
export default function SalesStatisticsPage() {
  const today = todayInSantoDomingo();
  const [form, setForm] = useState<StatisticsFilter>({ from: addDays(today, -30), to: today, groupBy: "product", search: "", top: 100 });
  const [filter, setFilter] = useState<StatisticsFilter | null>(null);
  const [data, setData] = useState<SalesStatistics | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!filter) return;
    const controller = new AbortController();
    getSalesStatistics({ ...filter, search: filter.search?.trim() || undefined }, controller.signal)
      .then((result) => { if (!controller.signal.aborted) { setData(result); setError(""); } })
      .catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [filter]);

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (form.from > form.to) { setError("La fecha desde debe ser anterior o igual a la fecha hasta."); return; }
    setLoading(true); setFilter({ ...form });
  };

  return <section className="space-y-4" aria-labelledby="statistics-title">
    <PageHeader id="statistics-title" context="Ventas · Consultas" title="Estadísticas de ventas"
      description="Cantidades, ventas sin ITBIS, costo y margen de facturas no anuladas, agrupados por producto, cliente o período." />
    <form onSubmit={submit} className={`${panelClass} grid gap-3 sm:grid-cols-2 lg:grid-cols-[1fr_1fr_minmax(10rem,1fr)_minmax(12rem,2fr)_7rem_auto] lg:items-end`}>
      <Field label="Desde"><input type="date" className={inputClass} value={form.from} onChange={(event) => setForm((current) => ({ ...current, from: event.target.value }))} required /></Field>
      <Field label="Hasta"><input type="date" className={inputClass} value={form.to} onChange={(event) => setForm((current) => ({ ...current, to: event.target.value }))} required /></Field>
      <Field label="Agrupar"><SearchableSelect label="Agrupar" placeholder="Agrupar" value={form.groupBy} options={groups} onChange={(value) => setForm((current) => ({ ...current, groupBy: value }))} /></Field>
      <Field label="Producto o cliente"><input type="search" className={inputClass} maxLength={100} value={form.search ?? ""} onChange={(event) => setForm((current) => ({ ...current, search: event.target.value }))} /></Field>
      <Field label="Máximo"><input inputMode="numeric" className={inputClass} value={String(form.top ?? 100)} onChange={(event) => setForm((current) => ({ ...current, top: Math.min(1000, Math.max(1, Number(event.target.value.replace(/\D/g, "")) || 1)) }))} /></Field>
      <button type="submit" className={primaryButtonClass} disabled={loading}><FiSearch aria-hidden="true" />{loading ? "Consultando…" : "Consultar"}</button>
    </form>
    {error ? <Notice tone="error">{error}</Notice> : null}
    {data ? <div className={`${panelClass} overflow-x-auto`}>
      <p className="mb-3 text-xs text-muted-foreground">{formatDate(data.from)} – {formatDate(data.to)} · {data.rows.length} filas</p>
      {!data.rows.length ? <p className="text-sm">No hay ventas para estos filtros.</p> : <table className="w-full min-w-[44rem] text-left text-sm">
        <thead className="text-xs text-muted-foreground"><tr><th className="py-2">Grupo</th><th className="py-2 text-right">Facturas</th><th className="py-2 text-right">Cantidad</th><th className="py-2 text-right">Ventas</th><th className="py-2 text-right">ITBIS</th><th className="py-2 text-right">Costo</th><th className="py-2 text-right">Margen</th></tr></thead>
        <tbody className="divide-y divide-border">{data.rows.map((row) => <tr key={row.key}><td className="py-2 break-words">{data.groupBy === "product" ? `${row.key} · ${row.label}` : row.label}</td><td className="py-2 text-right tabular-nums">{row.documents}</td><td className="py-2 text-right tabular-nums">{formatQuantity(row.quantity)}</td><td className="py-2 text-right tabular-nums">{formatMoney(row.sales)}</td><td className="py-2 text-right tabular-nums">{formatMoney(row.tax)}</td><td className="py-2 text-right tabular-nums">{formatMoney(row.cost)}</td><td className="py-2 text-right tabular-nums">{formatMoney(row.margin)}</td></tr>)}</tbody>
        <tfoot className="font-semibold"><tr><td className="py-2">Total</td><td /><td className="py-2 text-right tabular-nums">{formatQuantity(data.totals.quantity)}</td><td className="py-2 text-right tabular-nums">{formatMoney(data.totals.sales)}</td><td className="py-2 text-right tabular-nums">{formatMoney(data.totals.tax)}</td><td className="py-2 text-right tabular-nums">{formatMoney(data.totals.cost)}</td><td className="py-2 text-right tabular-nums">{formatMoney(data.totals.margin)}</td></tr></tfoot>
      </table>}
    </div> : !loading ? <Notice>Elige el período y consulta.</Notice> : null}
  </section>;
}

const printKinds: Record<string, { kind: DocumentKind; title: string; back: string; code: number; alternative: number }> = {
  purchaseOrders: { kind: "purchaseOrders", title: "Orden de compra", back: "/inventario/ordenes-compra", code: 12, alternative: 102 },
  purchases: { kind: "purchases", title: "Compra", back: "/inventario/compras", code: 13, alternative: 37 },
  purchaseReturns: { kind: "purchaseReturns", title: "Devolución de compra", back: "/inventario/devoluciones-compra", code: 14, alternative: 38 },
};

/** Impresión de órdenes, compras y devoluciones de compras desde el documento guardado (nunca el borrador). */
export function PurchaseDocumentPrintPage() {
  const [params] = useSearchParams();
  const config = printKinds[params.get("tipo") ?? ""];
  const number = params.get("numero")?.trim() ?? "";
  const allowed = useAccess(config?.code ?? -1, "print");
  const alternative = useAccess(config?.alternative ?? -1, "print");
  const [document, setDocument] = useState<DocumentDetail | null>(null);
  const [error, setError] = useState("");
  useEffect(() => {
    if (!config || !number) return;
    const controller = new AbortController();
    getHistoryDocument(config.kind, number, controller.signal).then((result) => { if (!controller.signal.aborted) setDocument(result); })
      .catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); });
    return () => controller.abort();
  }, [config, number]);
  if (!config) return <Notice tone="error">Tipo de documento no válido.</Notice>;
  const header = document?.header;
  return <section className="space-y-4">
    <div className="flex flex-wrap items-center justify-between gap-2 print:hidden"><Link to={config.back} className={buttonClass}><FiArrowLeft aria-hidden="true" />Historial</Link><button type="button" className={primaryButtonClass} disabled={!document || !(allowed || alternative)} onClick={() => window.print()}><FiPrinter aria-hidden="true" />Imprimir / Guardar PDF</button></div>
    {!(allowed || alternative) ? <Notice tone="warning">No tienes permiso para imprimir este documento.</Notice> : null}
    {error ? <Notice tone="error">{error}</Notice> : null}
    {document && header ? <article className="mx-auto w-full max-w-4xl rounded-xl border border-border bg-card p-6 text-sm print:border-0 print:p-0">
      <h1 className="text-lg font-semibold">{config.title} {header.number}</h1>
      <p className="text-muted-foreground">{formatDate(header.date)} · {header.partyName ?? "—"}{header.reference ? ` · Ref. ${header.reference}` : ""}{header.rawStatus === 1 ? " · ANULADO" : ""}</p>
      <dl className="my-4 grid grid-cols-2 gap-2 sm:grid-cols-3">{document.fields.filter((field) => field.value).map((field) => <div key={field.key}><dt className="text-xs text-muted-foreground">{field.label}</dt><dd className="break-words">{field.value}</dd></div>)}</dl>
      <table className="w-full text-left text-xs"><thead className="text-muted-foreground"><tr><th className="py-1">#</th><th className="py-1">Producto</th><th className="py-1 text-right">Cantidad</th><th className="py-1 text-right">Precio</th><th className="py-1 text-right">Desc.</th><th className="py-1 text-right">ITBIS</th><th className="py-1 text-right">Importe</th></tr></thead>
        <tbody className="divide-y divide-border">{document.lines.map((line, index) => <tr key={`${line.position}-${index}`}><td className="py-1">{line.position}</td><td className="py-1 break-words">{line.productId ?? ""} {line.description} <span className="text-muted-foreground">{line.unitName ?? ""}</span></td><td className="py-1 text-right tabular-nums">{line.quantity === null ? "—" : formatQuantity(line.quantity)}</td><td className="py-1 text-right tabular-nums">{line.unitPrice === null ? "—" : formatMoney(line.unitPrice)}</td><td className="py-1 text-right tabular-nums">{line.discount === null ? "—" : formatMoney(line.discount)}</td><td className="py-1 text-right tabular-nums">{line.tax === null ? "—" : formatMoney(line.tax)}</td><td className="py-1 text-right tabular-nums">{line.amount === null ? "—" : formatMoney(line.amount)}</td></tr>)}</tbody></table>
      <p className="mt-4 text-right text-base font-semibold">Total {header.total === null ? "—" : formatMoney(header.total)}</p>
    </article> : null}
  </section>;
}
