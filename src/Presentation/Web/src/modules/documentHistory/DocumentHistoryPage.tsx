import { useEffect, useMemo, useState, type FormEvent } from "react";
import { FiArrowRight, FiFileText, FiInfo, FiRefreshCw, FiSearch } from "react-icons/fi";
import { PageHeader } from "@/components/ui/PageHeader";
import { AppDialog } from "@/components/ui/AppDialog";
import { SearchableSelect, type SearchableSelectOption } from "@/components/ui/SearchableSelect";
import Pagination from "@/Views/clientes/Pagination";
import { DocumentField } from "./DocumentHistoryContent";
import { formatDocumentDate, formatStoredAmount, formatStoredQuantity } from "./documentHistoryFormatting";
import { DocumentCancellation } from "@/modules/operationalWorkflows/DocumentCancellation";
import { OpeningReferenceEditor } from "@/modules/openingInventory/OpeningReferenceEditor";
import { HistoryCreateAction, HistoryDocumentActions } from "@/modules/inventoryProcesses/HistoryProcessActions";
import { getDocumentHistory, getHistoryDocument, type DocumentDetail, type DocumentFilter, type DocumentKind, type DocumentLine, type DocumentPage, type DocumentSummary } from "./documentHistoryApi";

const screenContent: Record<DocumentKind, { title: string; description: string; partyLabel: string; pending: string }> = {
  purchaseOrders: { title: "Órdenes de compra", description: "Consulta las órdenes guardadas, sus suplidores y el detalle de productos.", partyLabel: "Suplidor", pending: "Registra, modifica, recibe en compra, anula e imprime órdenes desde el detalle." },
  purchases: { title: "Compras", description: "Busca compras registradas y revisa sus documentos, productos e importes.", partyLabel: "Suplidor", pending: "Registra compras, devuelve productos, anula e imprime desde el detalle." },
  purchaseReturns: { title: "Devoluciones de compras", description: "Consulta las devoluciones registradas y sus compras de origen.", partyLabel: "Suplidor", pending: "Registra devoluciones desde una compra; anula e imprime desde el detalle." },
  openingInventory: { title: "Inventario inicial", description: "Revisa los documentos de apertura, sus almacenes y cantidades guardadas.", partyLabel: "Responsable", pending: "Registra el conteo, modifícalo mientras no esté procesado y procésalo para ajustar existencias." },
  cashReconciliation: { title: "Cuadre de caja", description: "Consulta los cuadres guardados, sus importes y documentos asociados.", partyLabel: "Responsable", pending: "Registra un nuevo cuadre; las ventas pendientes quedan marcadas con su número." },
};
const inputClass = "h-11 w-full rounded-lg border border-border bg-background px-3 text-sm outline-none focus:border-primary focus:ring-2 focus:ring-primary/15";
const buttonClass = "inline-flex min-h-11 items-center justify-center gap-2 rounded-lg border border-border bg-card px-4 py-2 text-sm font-medium hover:bg-muted focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary disabled:cursor-not-allowed disabled:opacity-50";
const message = (error: unknown) => error instanceof Error ? error.message : "No se pudo completar la consulta. Intenta de nuevo.";

export default function DocumentHistoryPage({ kind }: { kind: DocumentKind }) {
  const content = screenContent[kind];
  const [search, setSearch] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [rawStatus, setRawStatus] = useState("");
  const [filter, setFilter] = useState<DocumentFilter>({ page: 1 });
  const [revision, setRevision] = useState(0);
  const [page, setPage] = useState<DocumentPage | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [filterError, setFilterError] = useState("");
  const [knownStatuses, setKnownStatuses] = useState<number[]>([]);
  const [selected, setSelected] = useState<DocumentSummary | null>(null);
  const [detail, setDetail] = useState<DocumentDetail | null>(null);
  const [detailLoading, setDetailLoading] = useState(false);
  const [detailError, setDetailError] = useState("");
  const [detailRevision, setDetailRevision] = useState(0);
  const [cancellationBusy, setCancellationBusy] = useState(false);
  const [documentNotice, setDocumentNotice] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    getDocumentHistory(kind, filter, controller.signal).then((result) => {
      if (controller.signal.aborted) return;
      setPage(result);
      setKnownStatuses((current) => [...new Set([...current, ...result.items.map((item) => item.rawStatus)])].sort((a, b) => a - b));
    }).catch((failure: unknown) => { if (!controller.signal.aborted) setError(message(failure)); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [kind, filter, revision]);

  useEffect(() => {
    if (!selected) return;
    const controller = new AbortController();
    getHistoryDocument(kind, selected.number, controller.signal).then((result) => {
      if (!controller.signal.aborted) setDetail(result);
    }).catch((failure: unknown) => { if (!controller.signal.aborted) setDetailError(message(failure)); })
      .finally(() => { if (!controller.signal.aborted) setDetailLoading(false); });
    return () => controller.abort();
  }, [kind, selected, detailRevision]);

  const statusOptions = useMemo<SearchableSelectOption[]>(() => {
    const codes = [...new Set([...knownStatuses, ...(rawStatus ? [Number(rawStatus)] : [])])].sort((a, b) => a - b);
    return [{ value: "", text: "Todos los estados" }, ...codes.map((code) => ({ value: String(code), text: `Código ${code}` }))];
  }, [knownStatuses, rawStatus]);

  const searchStatuses = async (text: string) => {
    const term = text.trim();
    if (/^-?\d+$/.test(term) && Number.isSafeInteger(Number(term))) return [{ value: String(Number(term)), text: `Código ${Number(term)}` }];
    return statusOptions.filter((option) => option.text.toLocaleLowerCase().includes(term.toLocaleLowerCase()));
  };

  const applyFilters = (event: FormEvent) => {
    event.preventDefault();
    if (from && to && from > to) { setFilterError("La fecha desde debe ser anterior o igual a la fecha hasta."); return; }
    setFilterError("");
    setLoading(true);
    setError("");
    setFilter({ search: search.trim() || undefined, from: from || undefined, to: to || undefined, rawStatus: rawStatus === "" ? undefined : Number(rawStatus), page: 1 });
  };

  const openDetail = (item: DocumentSummary) => {
    setDetail(null); setDetailError(""); setDocumentNotice(""); setDetailLoading(true); setSelected(item);
  };

  const refreshCanceledDocument = () => {
    setDocumentNotice("La anulación se registró. El documento se consulta de nuevo para mostrar su estado guardado.");
    setDetailLoading(true);
    setDetailError("");
    setDetailRevision((value) => value + 1);
    setLoading(true);
    setError("");
    setRevision((value) => value + 1);
  };

  return <section className="space-y-4" aria-labelledby={`${kind}-title`}>
    <PageHeader id={`${kind}-title`} context={kind === "cashReconciliation" ? "Caja" : "Inventario · Consultas"} title={content.title} description={content.description}
      action={<div className="flex flex-wrap gap-2"><HistoryCreateAction kind={kind} /><button type="button" className={buttonClass} disabled={loading} onClick={() => { setLoading(true); setError(""); setRevision((value) => value + 1); }}><FiRefreshCw aria-hidden="true" />Actualizar</button></div>} />
    <div className="flex items-start gap-3 rounded-xl border border-sky-200 bg-sky-50 px-4 py-3 text-sm text-sky-950 dark:border-sky-900 dark:bg-sky-950/30 dark:text-sky-100">
      <FiInfo className="mt-0.5 shrink-0" aria-hidden="true" /><p><strong className="font-semibold">Documentos guardados.</strong> {content.pending}</p>
    </div>
    <form onSubmit={applyFilters} className="rounded-2xl border border-border bg-card p-4 sm:p-5" aria-label="Filtros de documentos">
      <div className="grid grid-cols-1 items-end gap-3 sm:grid-cols-2 xl:grid-cols-[minmax(13rem,2fr)_minmax(9rem,1fr)_minmax(9rem,1fr)_minmax(10rem,1fr)_auto]">
        <label className="grid gap-1.5 text-xs font-medium">Buscar<input type="search" maxLength={100} className={inputClass} value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Número, referencia o nombre" /></label>
        <label className="grid min-w-0 gap-1.5 text-xs font-medium">Desde<input type="date" className={`${inputClass} min-w-0`} value={from} onChange={(event) => setFrom(event.target.value)} /></label>
        <label className="grid min-w-0 gap-1.5 text-xs font-medium">Hasta<input type="date" className={`${inputClass} min-w-0`} value={to} onChange={(event) => setTo(event.target.value)} /></label>
        <SearchableSelect label="Estado guardado" value={rawStatus} onChange={setRawStatus} options={statusOptions} searchOptions={searchStatuses} placeholder="Todos los estados" sheet={{ title: "Estado guardado", searchPlaceholder: "Buscar código de estado", touch: true }} />
        <button type="submit" className={`${buttonClass} border-transparent bg-primary text-primary-foreground hover:bg-primary/90`}><FiSearch aria-hidden="true" />Buscar</button>
      </div>
      {filterError ? <p role="alert" className="mt-3 text-sm text-red-600">{filterError}</p> : null}
    </form>
    <div className="overflow-hidden rounded-2xl border border-border bg-card [&_footer_button]:min-h-11 [&_footer_button]:min-w-11" aria-busy={loading}>
      <div className="flex items-center justify-between gap-3 border-b border-border px-4 py-3 sm:px-5"><h2 className="text-sm font-semibold">Historial de documentos</h2><span className="text-xs text-muted-foreground">{loading ? "Consultando…" : page && !error ? `${page.totalItems} documentos` : ""}</span></div>
      {loading ? <p className="p-10 text-center text-sm text-muted-foreground" role="status">Cargando documentos…</p> : error ? <div className="space-y-3 p-6" role="alert"><p className="text-sm text-red-600">{error}</p><button type="button" className={buttonClass} onClick={() => { setLoading(true); setError(""); setRevision((value) => value + 1); }}>Reintentar consulta</button></div> : page?.items.length ? <>
        <div className="hidden overflow-x-auto lg:block"><table className="w-full text-left text-sm"><thead className="bg-muted/40 text-xs text-muted-foreground"><tr>{["Documento", "Fecha", content.partyLabel, "Referencia", "Estado", ...(kind !== "openingInventory" ? ["Total guardado"] : []), "Detalle"].map((label) => <th key={label} className="px-4 py-3 font-medium">{label}</th>)}</tr></thead><tbody className="divide-y divide-border">{page.items.map((item, index) => <tr key={`${item.number}-${index}`} className="hover:bg-muted/30"><td className="px-4 py-3 font-semibold">{item.number}</td><td className="whitespace-nowrap px-4 py-3">{formatDocumentDate(item.date)}</td><td className="max-w-64 break-words px-4 py-3">{item.partyName || "—"}</td><td className="max-w-48 break-words px-4 py-3">{item.reference || "—"}</td><td className="whitespace-nowrap px-4 py-3"><Status value={item.rawStatus} /></td>{kind !== "openingInventory" ? <td className="whitespace-nowrap px-4 py-3 text-right font-medium tabular-nums"><StoredTotal document={item} /></td> : null}<td className="px-4 py-2"><button type="button" className={buttonClass} aria-label={`Ver detalle ${item.number}`} onClick={() => openDetail(item)}>Ver detalle<FiArrowRight aria-hidden="true" /></button></td></tr>)}</tbody></table></div>
        <div className="divide-y divide-border lg:hidden">{page.items.map((item, index) => <article key={`${item.number}-${index}`} className="space-y-3 p-4"><div className="flex items-start justify-between gap-3"><div className="min-w-0"><h3 className="break-words text-sm font-semibold">{item.number}</h3><p className="mt-1 text-xs text-muted-foreground">{formatDocumentDate(item.date)}</p></div><Status value={item.rawStatus} /></div><dl className="grid grid-cols-2 gap-3"><DocumentField label={content.partyLabel}>{item.partyName || "—"}</DocumentField><DocumentField label="Referencia">{item.reference || "—"}</DocumentField>{kind !== "openingInventory" ? <DocumentField label="Total guardado"><span className="tabular-nums"><StoredTotal document={item} /></span></DocumentField> : null}</dl><button type="button" className={`${buttonClass} w-full`} aria-label={`Ver detalle ${item.number}`} onClick={() => openDetail(item)}>Ver detalle<FiArrowRight aria-hidden="true" /></button></article>)}</div>
        <Pagination page={page.page} totalPages={Math.max(1, page.totalPages)} totalItems={page.totalItems} currentItems={page.items.length} cargando={loading} onPageChange={(next) => { setLoading(true); setError(""); setFilter((current) => ({ ...current, page: next })); }} countLabel="documentos" />
      </> : <div className="space-y-2 p-10 text-center">
        <FiFileText className="mx-auto size-6 text-muted-foreground" aria-hidden="true" />
        <p className="text-sm font-medium">No hay documentos para estos filtros.</p>
        {page && page.page > 1 ? <>
          <p className="text-xs text-muted-foreground">Esta página ya no tiene resultados. Vuelve al inicio del listado con los mismos filtros.</p>
          <button type="button" className={buttonClass} onClick={() => {
            setLoading(true);
            setError("");
            setFilter((current) => ({ ...current, page: 1 }));
          }}>Volver a primera página</button>
        </> : <p className="text-xs text-muted-foreground">Prueba con otro número o amplía el rango de fechas.</p>}
      </div>}
    </div>
    {selected ? <AppDialog open title={`${content.title} · ${selected.number}`} description="Detalle del documento guardado" icon={<FiFileText />} size="xl" closeDisabled={cancellationBusy} onClose={() => setSelected(null)} footer={<button type="button" className={buttonClass} disabled={cancellationBusy} onClick={() => setSelected(null)}>Volver al historial</button>}>
      {documentNotice ? <p role="status" className="mb-4 rounded-lg border border-emerald-200 bg-emerald-50 p-3 text-sm text-emerald-950">{documentNotice}</p> : null}
      {detailLoading ? <p role="status" className="p-6 text-sm">Cargando detalle…</p> : detailError ? <div role="alert" className="space-y-3"><p className="text-sm text-red-600">{detailError}</p><button type="button" className={buttonClass} onClick={() => { setDetailLoading(true); setDetailError(""); setDetailRevision((value) => value + 1); }}>Reintentar detalle</button></div> : detail ? <div className="space-y-5">
        <DocumentContent document={detail} kind={kind} partyLabel={content.partyLabel} />
        {kind === "purchaseOrders" || kind === "cashReconciliation" ? <DocumentCancellation key={`${kind}:${detail.header.number}`} kind={kind} number={detail.header.number} onCanceled={refreshCanceledDocument} onBusyChange={setCancellationBusy} /> : null}
        <HistoryDocumentActions kind={kind} number={detail.header.number} rawStatus={detail.header.rawStatus} onChanged={refreshCanceledDocument} />
        {kind === "openingInventory" ? <OpeningReferenceEditor key={`reference:${detail.header.number}`} number={detail.header.number} onBusyChange={setCancellationBusy} onSaved={() => { refreshCanceledDocument(); setDocumentNotice("La referencia se guardó. Se consulta de nuevo el documento actualizado."); }} /> : null}
      </div> : null}
    </AppDialog> : null}
  </section>;
}

function Status({ value }: { value: number }) {
  return <span className="inline-flex shrink-0 rounded-md bg-muted px-2 py-1 text-xs font-medium text-muted-foreground">Código {value}</span>;
}

function StoredTotal({ document }: { document: DocumentSummary }) {
  return <span className="inline-flex flex-col tabular-nums"><span>{formatStoredAmount(document.total)}</span>{document.currencyId !== null ? <span className="mt-0.5 text-xs font-normal text-muted-foreground">Moneda {document.currencyId}</span> : null}</span>;
}

function DocumentContent({ document, kind, partyLabel }: { document: DocumentDetail; kind: DocumentKind; partyLabel: string }) {
  const header = document.header;
  const columns: { key: keyof DocumentLine; label: string; numeric?: boolean; money?: boolean }[] = [
    { key: "reference", label: "Referencia" }, { key: "productId", label: "Código" }, { key: "unitName", label: kind === "cashReconciliation" ? "Tipo" : "Unidad" },
    { key: "date", label: "Fecha" }, { key: "rawStatus", label: "Estado guardado" },
    { key: "previousQuantity", label: "Cantidad anterior", numeric: true }, { key: "quantity", label: "Cantidad", numeric: true },
    { key: "previousConversionFactor", label: "Conversión anterior", numeric: true }, { key: "conversionFactor", label: "Conversión", numeric: true },
    { key: "unitPrice", label: kind === "openingInventory" ? "Costo unitario" : "Valor unitario", numeric: true, money: true }, { key: "discount", label: "Descuento", numeric: true, money: true },
    { key: "tax", label: "Impuesto", numeric: true, money: true }, { key: "amount", label: "Importe", numeric: true, money: true },
  ];
  const visibleColumns = columns.filter((column) => document.lines.some((line) => line[column.key] !== null));
  const lineValue = (line: DocumentLine, column: typeof columns[number]) => {
    const value = line[column.key];
    if (column.key === "date") return formatDocumentDate(line.date);
    if (column.key === "rawStatus") return value === null ? "—" : `Código ${value}`;
    return column.numeric ? (column.money ? formatStoredAmount(value as number | null) : formatStoredQuantity(value as number | null)) : value ?? "—";
  };
  return <div className="space-y-5">
    <dl className="grid grid-cols-2 gap-4 rounded-xl border border-border bg-muted/20 p-4 sm:grid-cols-3"><DocumentField label="Documento">{header.number}</DocumentField><DocumentField label="Fecha">{formatDocumentDate(header.date)}</DocumentField><DocumentField label="Estado guardado"><Status value={header.rawStatus} /></DocumentField><DocumentField label={partyLabel}>{header.partyName || "—"}</DocumentField><DocumentField label="Referencia">{header.reference || "—"}</DocumentField>{header.branchId !== null ? <DocumentField label="Sucursal">{header.branchId}</DocumentField> : null}{header.warehouseId !== null ? <DocumentField label="Almacén">{header.warehouseId}</DocumentField> : null}{header.total !== null ? <DocumentField label="Total guardado"><span className="tabular-nums"><StoredTotal document={header} /></span></DocumentField> : null}</dl>
    {document.fields.length ? <dl className="grid grid-cols-2 gap-x-5 gap-y-4 sm:grid-cols-3">{document.fields.map((field) => <DocumentField key={field.key} label={field.label}>{field.value || "—"}</DocumentField>)}</dl> : null}
    <section aria-label={kind === "cashReconciliation" ? "Documentos asociados" : "Renglones guardados"}><h3 className="mb-3 text-sm font-semibold">{kind === "cashReconciliation" ? "Documentos asociados" : "Renglones guardados"} <span className="font-normal text-muted-foreground">({document.lines.length})</span></h3>
      {!document.lines.length ? <p className="rounded-xl border border-border p-5 text-sm text-muted-foreground">Este documento no tiene renglones guardados.</p> : <>
        <div className="hidden overflow-x-auto rounded-xl border border-border lg:block"><table className="w-full text-left text-xs"><thead className="bg-muted/40 text-muted-foreground"><tr><th className="px-3 py-3 font-medium">Renglón</th><th className="px-3 py-3 font-medium">Descripción</th>{visibleColumns.map((column) => <th key={column.key} className={`whitespace-nowrap px-3 py-3 font-medium ${column.numeric ? "text-right" : ""}`}>{column.label}</th>)}</tr></thead><tbody className="divide-y divide-border">{document.lines.map((line, index) => <tr key={`${line.position}-${index}`}><td className="px-3 py-3">{line.position}</td><td className="min-w-40 px-3 py-3">{line.description || "—"}</td>{visibleColumns.map((column) => <td key={column.key} className={`px-3 py-3 ${column.numeric ? "text-right tabular-nums" : ""}`}>{lineValue(line, column)}</td>)}</tr>)}</tbody></table></div>
        <div className="space-y-3 lg:hidden">{document.lines.map((line, index) => <article key={`${line.position}-${index}`} className="rounded-xl border border-border p-4"><h4 className="text-sm font-semibold"><span className="mr-2 text-xs font-normal text-muted-foreground">{line.position}.</span>{line.description || "Sin descripción"}</h4><dl className="mt-3 grid grid-cols-2 gap-3">{visibleColumns.map((column) => <DocumentField key={column.key} label={column.label}><span className={column.numeric ? "tabular-nums" : ""}>{lineValue(line, column)}</span></DocumentField>)}</dl></article>)}</div>
      </>}
    </section>
    {document.readOnlyReason ? <p className="rounded-xl bg-muted/40 p-3 text-xs leading-5 text-muted-foreground">{document.readOnlyReason}</p> : null}
  </div>;
}
