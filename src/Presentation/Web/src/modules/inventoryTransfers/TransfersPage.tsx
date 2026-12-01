import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { FiAlertTriangle, FiArrowLeft, FiFileText, FiPlus, FiPrinter, FiRefreshCw, FiSearch, FiShuffle, FiTrash2, FiXCircle } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import Pagination from "@/Views/clientes/Pagination";
import { useAccess } from "@/modules/security/useAccess";
import { ProductPicker } from "@/modules/inventoryProcesses/ProductPicker";
import { CancelDocumentDialog, Field, Notice, buttonClass, inputClass, panelClass, primaryButtonClass } from "@/modules/inventoryProcesses/ProcessUi";
import type { CatalogOption } from "@/modules/inventoryProcesses/processApi";
import { errorMessage, formatDate, formatMoney, formatQuantity, statusLabel, todayInSantoDomingo } from "@/modules/inventoryProcesses/processDraft";
import { createTransfer, getTransfer, getTransferWarehouses, getTransfers, transferLookups, type Transfer, type TransferFilter, type TransferPage } from "./transfersApi";
import { buildTransferCommand, draftTotal, lineAmount, receptionLabel, stockWarnings, type TransferDraft } from "./transferLogic";

/** Transferencias entre almacenes (INVPROTRANSFERENCIAS; permisos 9 proceso / 34 consulta, inferidos de ajustes). */
export default function TransfersPage() {
  const canCreate = useAccess(9, "create");
  const cancelConsult = useAccess(34, "cancel");
  const cancelProcess = useAccess(9, "cancel");
  const printConsult = useAccess(34, "print");
  const printProcess = useAccess(9, "print");
  const canCancel = cancelConsult || cancelProcess;
  const canPrint = printConsult || printProcess;
  const [search, setSearch] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [filter, setFilter] = useState<TransferFilter>({ page: 1 });
  const [revision, setRevision] = useState(0);
  const [page, setPage] = useState<TransferPage | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [selected, setSelected] = useState<string | null>(null);
  const [creating, setCreating] = useState(false);
  const [notice, setNotice] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    getTransfers(filter, controller.signal).then((result) => { if (!controller.signal.aborted) { setPage(result); setError(""); } })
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

  return <section className="space-y-4" aria-labelledby="transfers-title">
    <PageHeader id="transfers-title" context="Inventario · Transferencias" title="Transferencias entre almacenes"
      description="Salida de mercancía de un almacén hacia otro: registra, consulta, anula e imprime transferencias."
      action={<div className="flex flex-wrap gap-2">{canCreate ? <button type="button" className={primaryButtonClass} onClick={() => setCreating(true)}><FiPlus aria-hidden="true" />Nueva transferencia</button> : null}<button type="button" className={buttonClass} onClick={reload}><FiRefreshCw aria-hidden="true" />Actualizar</button></div>} />
    {notice ? <Notice tone="success">{notice}</Notice> : null}
    <form onSubmit={apply} className={`${panelClass} grid gap-3 sm:grid-cols-2 lg:grid-cols-[minmax(12rem,2fr)_1fr_1fr_auto] lg:items-end`}>
      <Field label="Buscar"><input type="search" className={inputClass} maxLength={100} value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Número o nota" /></Field>
      <Field label="Desde"><input type="date" className={inputClass} value={from} onChange={(event) => setFrom(event.target.value)} /></Field>
      <Field label="Hasta"><input type="date" className={inputClass} value={to} onChange={(event) => setTo(event.target.value)} /></Field>
      <button type="submit" className={primaryButtonClass}><FiSearch aria-hidden="true" />Buscar</button>
    </form>
    <div className="overflow-hidden rounded-2xl border border-border bg-card" aria-busy={loading}>
      {loading ? <p className="p-8 text-center text-sm text-muted-foreground" role="status">Cargando transferencias…</p>
        : error ? <div className="space-y-3 p-6" role="alert"><p className="text-sm text-red-600">{error}</p><button type="button" className={buttonClass} onClick={reload}>Reintentar</button></div>
        : page?.items.length ? <>
          <ul className="divide-y divide-border">{page.items.map((item) => <li key={item.number} className="flex flex-col gap-2 p-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="min-w-0"><p className="text-sm font-semibold">{item.number} <span className="ml-2 rounded bg-muted px-2 py-0.5 text-xs font-medium">{statusLabel(item.rawStatus)}</span></p>
              <p className="break-words text-xs text-muted-foreground">{formatDate(item.date)} · {item.originName || item.originId} → {item.destinationName || item.destinationId} · {formatMoney(item.total)}{item.note ? ` · ${item.note}` : ""}</p></div>
            <button type="button" className={buttonClass} onClick={() => setSelected(item.number)}>Ver detalle</button>
          </li>)}</ul>
          <Pagination page={page.page} totalPages={Math.max(1, page.totalPages)} totalItems={page.totalItems} currentItems={page.items.length} cargando={loading} onPageChange={(next) => { setLoading(true); setFilter((current) => ({ ...current, page: next })); }} countLabel="transferencias" />
        </> : <div className="space-y-2 p-10 text-center"><FiShuffle className="mx-auto size-6 text-muted-foreground" aria-hidden="true" /><p className="text-sm">No hay transferencias para estos filtros.</p></div>}
    </div>
    {selected ? <TransferDetail number={selected} canCancel={canCancel} canPrint={canPrint} onClose={() => setSelected(null)} onCanceled={() => { setNotice(`Transferencia ${selected} anulada.`); setSelected(null); reload(); }} /> : null}
    {creating ? <TransferCreator onClose={() => setCreating(false)} onCreated={(number) => { setCreating(false); setNotice(`Transferencia ${number} registrada.`); reload(); }} /> : null}
  </section>;
}

function TransferDetail({ number, canCancel, canPrint, onClose, onCanceled }: { number: string; canCancel: boolean; canPrint: boolean; onClose: () => void; onCanceled: () => void }) {
  const [document, setDocument] = useState<Transfer | null>(null);
  const [error, setError] = useState("");
  const [cancelling, setCancelling] = useState(false);
  useEffect(() => {
    const controller = new AbortController();
    getTransfer(number, false, controller.signal).then((result) => { if (!controller.signal.aborted) setDocument(result); })
      .catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); });
    return () => controller.abort();
  }, [number]);
  const cancellable = document && document.header.rawStatus === 0 && document.header.receptionStatus !== 1;
  return <>
    <AppDialog open title={`Transferencia ${number}`} description="Detalle guardado" icon={<FiFileText />} size="lg" onClose={onClose}
      footer={<div className="flex flex-wrap justify-end gap-2">
        {document && canPrint ? <Link className={buttonClass} to={`/inventario/transferencias/imprimir?numero=${encodeURIComponent(number)}`}><FiPrinter aria-hidden="true" />Imprimir</Link> : null}
        {cancellable && canCancel ? <button type="button" className={buttonClass} onClick={() => setCancelling(true)}><FiXCircle aria-hidden="true" />Anular</button> : null}
        <button type="button" className={buttonClass} onClick={onClose}>Cerrar</button></div>}>
      {error ? <Notice tone="error">{error}</Notice> : !document ? <p role="status" className="text-sm">Cargando…</p> : <TransferContent document={document} />}
    </AppDialog>
    {cancelling ? <CancelDocumentDialog kind="transfers" number={number} title="transferencia" onClose={() => setCancelling(false)} onCanceled={onCanceled} /> : null}
  </>;
}

export function TransferContent({ document }: { document: Transfer }) {
  const header = document.header;
  return <div className="space-y-4 text-sm">
    <dl className="grid grid-cols-2 gap-3 sm:grid-cols-3">
      <div><dt className="text-xs text-muted-foreground">Fecha</dt><dd>{formatDate(header.date)}</dd></div>
      <div><dt className="text-xs text-muted-foreground">Origen</dt><dd className="break-words">{header.originId} · {header.originName}</dd></div>
      <div><dt className="text-xs text-muted-foreground">Destino</dt><dd className="break-words">{header.destinationId} · {header.destinationName}</dd></div>
      <div><dt className="text-xs text-muted-foreground">Estado</dt><dd>{statusLabel(header.rawStatus)}{document.canceledAt ? ` · ${formatDate(document.canceledAt)} · ${document.cancellationReason}` : ""}</dd></div>
      <div><dt className="text-xs text-muted-foreground">Recepción</dt><dd>{receptionLabel(header.receptionStatus)}</dd></div>
      <div><dt className="text-xs text-muted-foreground">Registrada por</dt><dd className="break-words">{document.userName || document.userId}</dd></div>
    </dl>
    {header.note ? <p className="text-xs text-muted-foreground">{header.note}</p> : null}
    <div className="overflow-x-auto"><table className="w-full min-w-[480px] text-left text-xs"><thead className="text-muted-foreground"><tr><th className="py-1">Producto</th><th className="py-1">Unidad</th><th className="py-1 text-right">Cantidad</th><th className="py-1 text-right">Costo</th><th className="py-1 text-right">Importe</th></tr></thead>
      <tbody className="divide-y divide-border">{document.lines.map((line) => <tr key={`${line.position}-${line.productId}`}><td className="py-1 break-words">{line.productId} · {line.description}</td><td className="py-1">{line.unitName}</td><td className="py-1 text-right tabular-nums">{formatQuantity(line.quantity)}</td><td className="py-1 text-right tabular-nums">{formatMoney(line.unitCost)}</td><td className="py-1 text-right tabular-nums">{formatMoney(line.amount)}</td></tr>)}</tbody>
      <tfoot><tr className="font-semibold"><td colSpan={4} className="py-1">Total ({document.lines.length} renglones)</td><td className="py-1 text-right tabular-nums">{formatMoney(header.total)}</td></tr></tfoot></table></div>
  </div>;
}

function TransferCreator({ onClose, onCreated }: { onClose: () => void; onCreated: (number: string) => void }) {
  const [warehouses, setWarehouses] = useState<CatalogOption[]>([]);
  const [draft, setDraft] = useState<TransferDraft>({ date: todayInSantoDomingo(), originId: "", destinationId: "", note: "", lines: [] });
  const [error, setError] = useState("");
  const [saving, setSaving] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const busy = useRef(false);

  useEffect(() => {
    const controller = new AbortController();
    getTransferWarehouses(controller.signal).then((values) => { if (!controller.signal.aborted) setWarehouses(values); })
      .catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); });
    return () => controller.abort();
  }, []);

  const update = (patch: Partial<TransferDraft>) => { setDraft((current) => ({ ...current, ...patch })); setConfirming(false); };
  const warnings = stockWarnings(draft.lines);
  const options = warehouses.map((warehouse) => ({ value: String(warehouse.id), text: `${warehouse.id} · ${warehouse.name}` }));

  const save = async () => {
    if (busy.current) return;
    const built = buildTransferCommand(draft);
    if ("error" in built) { setError(built.error); return; }
    if (!confirming) { setConfirming(true); setError(""); return; }
    busy.current = true; setSaving(true); setError("");
    try {
      const result = await createTransfer(built.command);
      onCreated(result.number);
    } catch (failure) {
      setError(errorMessage(failure));
      setConfirming(false);
    } finally {
      busy.current = false; setSaving(false);
    }
  };

  return <AppDialog open title="Nueva transferencia" description="Salida de productos del almacén de origen hacia el de destino" icon={<FiShuffle />} size="lg" closeDisabled={saving} onClose={onClose}
    footer={<div className="flex flex-wrap justify-end gap-2"><button type="button" className={buttonClass} disabled={saving} onClick={onClose}><FiArrowLeft aria-hidden="true" />Volver</button><button type="button" className={primaryButtonClass} disabled={saving || !draft.lines.length} onClick={() => void save()}>{saving ? "Registrando…" : confirming ? "Confirmar transferencia" : "Registrar transferencia"}</button></div>}>
    <div className="space-y-4">
      <div className="grid gap-3 sm:grid-cols-3">
        <Field label="Fecha"><input type="date" className={inputClass} value={draft.date} disabled={saving} onChange={(event) => update({ date: event.target.value })} /></Field>
        <Field label="Almacén de origen"><SearchableSelect label="Almacén de origen" placeholder="Origen" value={draft.originId} disabled={saving || draft.lines.length > 0} onChange={(value) => update({ originId: value })} options={options} /></Field>
        <Field label="Almacén de destino"><SearchableSelect label="Almacén de destino" placeholder="Destino" value={draft.destinationId} disabled={saving} onChange={(value) => update({ destinationId: value })} options={options} /></Field>
      </div>
      <Field label="Nota" hint={`${draft.note.length}/100`}><input className={inputClass} maxLength={100} value={draft.note} disabled={saving} onChange={(event) => update({ note: event.target.value })} /></Field>
      {draft.originId ? <ProductPicker warehouseId={Number(draft.originId)} disabled={saving} lookups={transferLookups} onAdd={(product, unit) => {
        if (draft.lines.some((line) => line.productId === product.id)) { setError(`El producto ${product.id} ya está en la transferencia.`); return; }
        setError("");
        update({ lines: [...draft.lines, { productId: product.id, unitId: unit.unitId, description: product.name, unitName: unit.unitName, factor: unit.factor, unitCost: unit.cost, stock: product.stock, quantityText: "1" }] });
      }} /> : <Notice>Selecciona el almacén de origen para buscar productos con su existencia.</Notice>}
      {draft.lines.length ? <ul className="divide-y divide-border rounded-xl border border-border">{draft.lines.map((line, index) => <li key={line.productId} className="grid gap-2 p-3 sm:grid-cols-[minmax(0,2fr)_minmax(7rem,1fr)_auto] sm:items-end">
        <div className="min-w-0"><p className="break-words text-sm font-medium">{line.productId} · {line.description}</p><p className="text-xs text-muted-foreground">{line.unitName} · costo {formatMoney(line.unitCost)} · existencia {formatQuantity(line.stock)} · importe {formatMoney(lineAmount(line))}</p></div>
        <Field label="Cantidad"><input inputMode="decimal" className={inputClass} disabled={saving} value={line.quantityText} onChange={(event) => update({ lines: draft.lines.map((item, position) => position === index ? { ...item, quantityText: event.target.value } : item) })} /></Field>
        <button type="button" className={buttonClass} aria-label={`Quitar ${line.description}`} disabled={saving} onClick={() => update({ lines: draft.lines.filter((_, position) => position !== index) })}><FiTrash2 aria-hidden="true" /></button>
      </li>)}</ul> : null}
      <p className="text-right text-sm font-semibold">Total estimado: {formatMoney(draftTotal(draft.lines))}</p>
      {warnings.length ? <Notice tone="warning"><ul className="list-disc space-y-1 pl-4">{warnings.map((warning) => <li key={warning}>{warning}</li>)}</ul></Notice> : null}
      {confirming ? <Notice tone="warning"><span className="inline-flex items-start gap-2"><FiAlertTriangle className="mt-0.5 shrink-0" aria-hidden="true" />El procedimiento del sistema anterior solo descuenta la mercancía del almacén de origen; la entrada al destino no se registra. Confirma para continuar.</span></Notice> : null}
      {error ? <Notice tone="error">{error}</Notice> : null}
    </div>
  </AppDialog>;
}

export function TransferPrintPage() {
  const [params] = useSearchParams();
  const number = params.get("numero")?.trim() ?? "";
  const printConsult = useAccess(34, "print");
  const printProcess = useAccess(9, "print");
  const canPrint = printConsult || printProcess;
  const [document, setDocument] = useState<Transfer | null>(null);
  const [error, setError] = useState("");
  useEffect(() => {
    if (!number || !canPrint) return;
    const controller = new AbortController();
    getTransfer(number, true, controller.signal).then((result) => { if (!controller.signal.aborted) setDocument(result); })
      .catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); });
    return () => controller.abort();
  }, [number, canPrint]);
  return <section className="space-y-4">
    <div className="flex flex-wrap items-center justify-between gap-2 print:hidden"><Link to="/inventario/transferencias" className={buttonClass}><FiArrowLeft aria-hidden="true" />Transferencias</Link><button type="button" className={primaryButtonClass} disabled={!document} onClick={() => window.print()}><FiPrinter aria-hidden="true" />Imprimir / Guardar PDF</button></div>
    {!canPrint ? <Notice tone="warning">No tienes permiso para imprimir transferencias.</Notice> : null}
    {!number ? <Notice tone="error">Falta el número de la transferencia.</Notice> : null}
    {error ? <Notice tone="error">{error}</Notice> : null}
    {document ? <article className="mx-auto w-full max-w-3xl rounded-xl border border-border bg-card p-6 print:border-0 print:p-0"><h1 className="mb-4 text-lg font-semibold">Transferencia de inventario {document.header.number}</h1><TransferContent document={document} /><div className="mt-12 grid grid-cols-2 gap-8 text-center text-xs"><p className="border-t border-border pt-2">Despachado por</p><p className="border-t border-border pt-2">Recibido por</p></div></article> : null}
  </section>;
}
