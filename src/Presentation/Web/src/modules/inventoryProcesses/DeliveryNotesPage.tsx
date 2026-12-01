import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { FiArrowLeft, FiFileText, FiPlus, FiPrinter, FiRefreshCw, FiSearch, FiXCircle } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { PageHeader } from "@/components/ui/PageHeader";
import Pagination from "@/Views/clientes/Pagination";
import { useAccess } from "@/modules/security/useAccess";
import {
  createDeliveryNote, getDeliverableInvoice, getDeliveryNote, getDeliveryNotes,
  type DeliverableInvoice, type DeliveryNote, type DeliveryNoteFilter, type DeliveryNoteSummary,
} from "./processApi";
import { CancelDocumentDialog, Field, Notice, buttonClass, inputClass, panelClass, primaryButtonClass } from "./ProcessUi";
import { errorMessage, formatDate, formatMoney, formatQuantity, parseDecimal, statusLabel, todayInSantoDomingo } from "./processDraft";

type Page = { items: DeliveryNoteSummary[]; page: number; pageSize: number; totalItems: number; totalPages: number };

/** 36 Conduces: consulta, registro desde factura, anulación e impresión. */
export default function DeliveryNotesPage() {
  const canCreate = useAccess(36, "create");
  const canCancel = useAccess(36, "cancel");
  const canPrint = useAccess(36, "print");
  const [search, setSearch] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [filter, setFilter] = useState<DeliveryNoteFilter>({ page: 1 });
  const [revision, setRevision] = useState(0);
  const [page, setPage] = useState<Page | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [selected, setSelected] = useState<string | null>(null);
  const [creating, setCreating] = useState(false);
  const [notice, setNotice] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    getDeliveryNotes(filter, controller.signal).then((result) => { if (!controller.signal.aborted) { setPage(result); setError(""); } })
      .catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [filter, revision]);

  const reload = () => { setLoading(true); setRevision((value) => value + 1); };
  const apply = (event: FormEvent) => {
    event.preventDefault();
    if (from && to && from > to) { setError("La fecha desde debe ser anterior o igual a la fecha hasta."); return; }
    setLoading(true);
    setFilter({ search: search.trim() || undefined, from: from || undefined, to: to || undefined, page: 1 });
  };

  return <section className="space-y-4" aria-labelledby="delivery-notes-title">
    <PageHeader id="delivery-notes-title" context="Ventas · Conduces" title="Conduces"
      description="Entregas de mercancía pendientes de facturas: registra, consulta, anula e imprime conduces."
      action={<div className="flex flex-wrap gap-2">{canCreate ? <button type="button" className={primaryButtonClass} onClick={() => setCreating(true)}><FiPlus aria-hidden="true" />Nuevo conduce</button> : null}<button type="button" className={buttonClass} onClick={reload}><FiRefreshCw aria-hidden="true" />Actualizar</button></div>} />
    {notice ? <Notice tone="success">{notice}</Notice> : null}
    <form onSubmit={apply} className={`${panelClass} grid gap-3 sm:grid-cols-2 lg:grid-cols-[minmax(12rem,2fr)_1fr_1fr_auto] lg:items-end`}>
      <Field label="Buscar"><input type="search" className={inputClass} maxLength={100} value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Número, cliente o referencia" /></Field>
      <Field label="Desde"><input type="date" className={inputClass} value={from} onChange={(event) => setFrom(event.target.value)} /></Field>
      <Field label="Hasta"><input type="date" className={inputClass} value={to} onChange={(event) => setTo(event.target.value)} /></Field>
      <button type="submit" className={primaryButtonClass}><FiSearch aria-hidden="true" />Buscar</button>
    </form>
    <div className="overflow-hidden rounded-2xl border border-border bg-card" aria-busy={loading}>
      {loading ? <p className="p-8 text-center text-sm text-muted-foreground" role="status">Cargando conduces…</p>
        : error ? <div className="space-y-3 p-6" role="alert"><p className="text-sm text-red-600">{error}</p><button type="button" className={buttonClass} onClick={reload}>Reintentar</button></div>
        : page?.items.length ? <>
          <ul className="divide-y divide-border">{page.items.map((item) => <li key={item.number} className="flex flex-col gap-2 p-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="min-w-0"><p className="text-sm font-semibold">{item.number} <span className="ml-2 rounded bg-muted px-2 py-0.5 text-xs font-medium">{statusLabel(item.rawStatus)}</span></p>
              <p className="break-words text-xs text-muted-foreground">{formatDate(item.date)} · {item.customerName}{item.invoiceNumber ? ` · Factura ${item.invoiceNumber}` : ""} · {formatMoney(item.total)}</p></div>
            <button type="button" className={buttonClass} onClick={() => setSelected(item.number)}>Ver detalle</button>
          </li>)}</ul>
          <Pagination page={page.page} totalPages={Math.max(1, page.totalPages)} totalItems={page.totalItems} currentItems={page.items.length} cargando={loading} onPageChange={(next) => { setLoading(true); setFilter((current) => ({ ...current, page: next })); }} countLabel="conduces" />
        </> : <div className="space-y-2 p-10 text-center"><FiFileText className="mx-auto size-6 text-muted-foreground" aria-hidden="true" /><p className="text-sm">No hay conduces para estos filtros.</p></div>}
    </div>
    {selected ? <DeliveryNoteDetail number={selected} canCancel={canCancel} canPrint={canPrint} onClose={() => setSelected(null)} onCanceled={() => { setNotice(`Conduce ${selected} anulado.`); setSelected(null); reload(); }} /> : null}
    {creating ? <DeliveryNoteCreator onClose={() => setCreating(false)} onCreated={(number) => { setCreating(false); setNotice(`Conduce ${number} registrado.`); reload(); }} /> : null}
  </section>;
}

function DeliveryNoteDetail({ number, canCancel, canPrint, onClose, onCanceled }: { number: string; canCancel: boolean; canPrint: boolean; onClose: () => void; onCanceled: () => void }) {
  const [document, setDocument] = useState<DeliveryNote | null>(null);
  const [error, setError] = useState("");
  const [cancelling, setCancelling] = useState(false);
  useEffect(() => {
    const controller = new AbortController();
    getDeliveryNote(number, false, controller.signal).then((result) => { if (!controller.signal.aborted) setDocument(result); })
      .catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); });
    return () => controller.abort();
  }, [number]);
  return <>
    <AppDialog open title={`Conduce ${number}`} description="Detalle guardado" icon={<FiFileText />} size="lg" onClose={onClose}
      footer={<div className="flex flex-wrap justify-end gap-2">
        {document && canPrint ? <Link className={buttonClass} to={`/inventario/conduces/imprimir?numero=${encodeURIComponent(number)}`}><FiPrinter aria-hidden="true" />Imprimir</Link> : null}
        {document && canCancel && document.header.rawStatus === 0 ? <button type="button" className={buttonClass} onClick={() => setCancelling(true)}><FiXCircle aria-hidden="true" />Anular</button> : null}
        <button type="button" className={buttonClass} onClick={onClose}>Cerrar</button></div>}>
      {error ? <Notice tone="error">{error}</Notice> : !document ? <p role="status" className="text-sm">Cargando…</p> : <DeliveryNoteContent document={document} />}
    </AppDialog>
    {cancelling ? <CancelDocumentDialog kind="deliveryNotes" number={number} title="conduce" onClose={() => setCancelling(false)} onCanceled={onCanceled} /> : null}
  </>;
}

export function DeliveryNoteContent({ document }: { document: DeliveryNote }) {
  const header = document.header;
  return <div className="space-y-4 text-sm">
    <dl className="grid grid-cols-2 gap-3 sm:grid-cols-3">
      <div><dt className="text-xs text-muted-foreground">Fecha</dt><dd>{formatDate(header.date)}</dd></div>
      <div><dt className="text-xs text-muted-foreground">Cliente</dt><dd className="break-words">{header.customerId} · {header.customerName}</dd></div>
      <div><dt className="text-xs text-muted-foreground">Factura</dt><dd>{header.invoiceNumber || "—"}</dd></div>
      <div><dt className="text-xs text-muted-foreground">Entregado por</dt><dd>{document.deliveredBy || "—"}</dd></div>
      <div><dt className="text-xs text-muted-foreground">Estado</dt><dd>{statusLabel(header.rawStatus)}{document.canceledAt ? ` · ${formatDate(document.canceledAt)} · ${document.cancellationReason}` : ""}</dd></div>
      <div><dt className="text-xs text-muted-foreground">Envío</dt><dd className="break-words">{[document.shipName, document.shipAddress, document.shipSector, document.shipPhone].filter(Boolean).join(" · ") || "—"}</dd></div>
    </dl>
    <table className="w-full text-left text-xs"><thead className="text-muted-foreground"><tr><th className="py-1">Producto</th><th className="py-1 text-right">Cant.</th><th className="py-1 text-right">Precio</th><th className="py-1 text-right">Importe</th></tr></thead>
      <tbody className="divide-y divide-border">{document.lines.map((line) => <tr key={`${line.position}-${line.productId}`}><td className="py-1 break-words">{line.productId} · {line.description} <span className="text-muted-foreground">{line.unitName}</span></td><td className="py-1 text-right tabular-nums">{formatQuantity(line.quantity)}</td><td className="py-1 text-right tabular-nums">{formatMoney(line.unitPrice)}</td><td className="py-1 text-right tabular-nums">{formatMoney(line.amount + line.tax)}</td></tr>)}</tbody></table>
    <dl className="ml-auto grid w-full max-w-xs grid-cols-2 gap-1"><dt>Subtotal</dt><dd className="text-right tabular-nums">{formatMoney(document.subtotal)}</dd><dt>ITBIS</dt><dd className="text-right tabular-nums">{formatMoney(document.tax)}</dd><dt className="font-semibold">Total</dt><dd className="text-right font-semibold tabular-nums">{formatMoney(header.total)}</dd></dl>
    {document.comment ? <p className="text-xs text-muted-foreground">{document.comment}</p> : null}
  </div>;
}

function DeliveryNoteCreator({ onClose, onCreated }: { onClose: () => void; onCreated: (number: string) => void }) {
  const [invoiceNumber, setInvoiceNumber] = useState("");
  const [invoice, setInvoice] = useState<DeliverableInvoice | null>(null);
  const [loading, setLoading] = useState(false);
  const [quantities, setQuantities] = useState<Record<number, string>>({});
  const [form, setForm] = useState({ date: todayInSantoDomingo(), reference: "", deliveredBy: "", comment: "", shipName: "", shipAddress: "", shipSector: "", shipPhone: "" });
  const [error, setError] = useState("");
  const [saving, setSaving] = useState(false);
  const busy = useRef(false);

  const load = async (event: FormEvent) => {
    event.preventDefault();
    if (!invoiceNumber.trim() || loading) return;
    setLoading(true); setError(""); setInvoice(null);
    try {
      const result = await getDeliverableInvoice(invoiceNumber.trim());
      setInvoice(result);
      setQuantities(Object.fromEntries(result.lines.filter((line) => line.pending > 0).map((line) => [line.position, String(line.pending)])));
    } catch (failure) {
      setError(errorMessage(failure));
    } finally {
      setLoading(false);
    }
  };

  const lines = Object.entries(quantities).filter(([, text]) => text.trim() && text.trim() !== "0").map(([position, text]) => ({ position: Number(position), quantity: parseDecimal(text, 2, { allowZero: false }) }));
  const invalid = lines.some((line) => line.quantity === null || line.quantity > (invoice?.lines.find((item) => item.position === line.position)?.pending ?? 0));

  const save = async () => {
    if (busy.current || !invoice) return;
    if (!lines.length || invalid) { setError("Indica cantidades válidas que no superen el pendiente por entregar."); return; }
    busy.current = true; setSaving(true); setError("");
    try {
      const result = await createDeliveryNote({ ...form, invoiceNumber: invoice.number, lines: lines.map((line) => ({ position: line.position, quantity: line.quantity! })) });
      onCreated(result.number);
    } catch (failure) {
      setError(errorMessage(failure));
    } finally {
      busy.current = false; setSaving(false);
    }
  };

  const text = (key: keyof typeof form, label: string, max: number) => <Field label={label}><input className={inputClass} maxLength={max} value={form[key]} disabled={saving} onChange={(event) => setForm((current) => ({ ...current, [key]: event.target.value }))} /></Field>;

  return <AppDialog open title="Nuevo conduce" description="Entrega de productos pendientes de una factura" icon={<FiPlus />} size="lg" closeDisabled={saving} onClose={onClose}
    footer={<div className="flex flex-wrap justify-end gap-2"><button type="button" className={buttonClass} disabled={saving} onClick={onClose}><FiArrowLeft aria-hidden="true" />Volver</button><button type="button" className={primaryButtonClass} disabled={saving || !invoice || !lines.length || invalid} onClick={() => void save()}>{saving ? "Registrando…" : "Registrar conduce"}</button></div>}>
    <div className="space-y-4">
      <form onSubmit={load} className="flex flex-col gap-3 sm:flex-row sm:items-end">
        <div className="flex-1"><Field label="Factura"><input className={inputClass} maxLength={10} value={invoiceNumber} onChange={(event) => setInvoiceNumber(event.target.value.toUpperCase())} placeholder="A000000000" /></Field></div>
        <button type="submit" className={buttonClass} disabled={loading}><FiSearch aria-hidden="true" />{loading ? "Buscando…" : "Cargar"}</button>
      </form>
      {error ? <Notice tone="error">{error}</Notice> : null}
      {invoice ? <>
        <p className="text-sm"><strong>{invoice.number}</strong> · {formatDate(invoice.date)} · {invoice.customerName}{invoice.rawStatus !== 0 ? " · Anulada" : ""}</p>
        <ul className="divide-y divide-border rounded-xl border border-border">{invoice.lines.map((line) => <li key={line.position} className="grid gap-2 p-3 sm:grid-cols-[minmax(0,2fr)_minmax(7rem,1fr)] sm:items-end">
          <div className="min-w-0"><p className="break-words text-sm font-medium">{line.productId} · {line.description}</p><p className="text-xs text-muted-foreground">Facturado {formatQuantity(line.invoiced)} · Pendiente <strong>{formatQuantity(line.pending)}</strong></p></div>
          <Field label="Entregar"><input inputMode="decimal" className={inputClass} disabled={saving || line.pending <= 0} value={quantities[line.position] ?? ""} onChange={(event) => setQuantities((current) => ({ ...current, [line.position]: event.target.value }))} /></Field>
        </li>)}</ul>
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label="Fecha"><input type="date" className={inputClass} value={form.date} disabled={saving} onChange={(event) => setForm((current) => ({ ...current, date: event.target.value }))} /></Field>
          {text("reference", "Referencia", 15)}{text("deliveredBy", "Entregado por", 100)}{text("shipName", "Recibe", 200)}
          {text("shipAddress", "Dirección de envío", 200)}{text("shipSector", "Sector", 200)}{text("shipPhone", "Teléfono", 40)}{text("comment", "Comentario", 200)}
        </div>
      </> : null}
    </div>
  </AppDialog>;
}

export function DeliveryNotePrintPage() {
  const [params] = useSearchParams();
  const number = params.get("numero")?.trim() ?? "";
  const canPrint = useAccess(36, "print");
  const [document, setDocument] = useState<DeliveryNote | null>(null);
  const [error, setError] = useState("");
  useEffect(() => {
    if (!number || !canPrint) return;
    const controller = new AbortController();
    getDeliveryNote(number, true, controller.signal).then((result) => { if (!controller.signal.aborted) setDocument(result); })
      .catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); });
    return () => controller.abort();
  }, [number, canPrint]);
  return <section className="space-y-4">
    <div className="flex flex-wrap items-center justify-between gap-2 print:hidden"><Link to="/inventario/conduces" className={buttonClass}><FiArrowLeft aria-hidden="true" />Conduces</Link><button type="button" className={primaryButtonClass} disabled={!document} onClick={() => window.print()}><FiPrinter aria-hidden="true" />Imprimir / Guardar PDF</button></div>
    {!canPrint ? <Notice tone="warning">No tienes permiso para imprimir conduces.</Notice> : null}
    {error ? <Notice tone="error">{error}</Notice> : null}
    {document ? <article className="mx-auto w-full max-w-3xl rounded-xl border border-border bg-card p-6 print:border-0 print:p-0"><h1 className="mb-4 text-lg font-semibold">Conduce {document.header.number}</h1><DeliveryNoteContent document={document} /><div className="mt-12 grid grid-cols-2 gap-8 text-center text-xs"><p className="border-t border-border pt-2">Entregado por</p><p className="border-t border-border pt-2">Recibido conforme</p></div></article> : null}
  </section>;
}
