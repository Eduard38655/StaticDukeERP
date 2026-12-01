import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { FiArrowLeft, FiEdit2, FiFileText, FiPlus, FiPrinter, FiSave, FiSearch, FiTrash2, FiXCircle } from "react-icons/fi";
import { useSearchParams } from "react-router-dom";
import { obtenerCustomer } from "@/api/Customer";
import { AppDialog } from "@/components/ui/AppDialog";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect, type SearchableSelectOption } from "@/components/ui/SearchableSelect";
import { getPreInvoiceEmployees } from "@/modules/preInvoices/preInvoiceApi";
import { useAccess } from "@/modules/security/useAccess";
import { Field, Notice, buttonClass, dangerButtonClass, inputClass, panelClass, primaryButtonClass } from "@/modules/inventoryProcesses/ProcessUi";
import { errorMessage, formatDate, formatMoney, todayInSantoDomingo } from "@/modules/inventoryProcesses/processDraft";
import Pagination from "@/Views/clientes/Pagination";
import { loadAllPages } from "@/Views/facturas/components/facturacionShared";
import {
  cancelProforma, createProforma, getProforma, getProformaConcepts, getProformaForPrint, getProformas, updateProforma,
  type ProformaConcept, type ProformaDetail, type ProformaSummary,
} from "./facturacionApi";
import { proformaLine, proformaLineError, proformaTotals, type ProformaDraftLine } from "./facturacionLogic";

export default function ProformasPage() {
  const [params, setParams] = useSearchParams();
  const number = Number(params.get("numero") ?? "0");
  const go = (next: Record<string, string>) => setParams(next);
  const content = params.get("nueva") === "1"
    ? <ProformaEditor number={null} onDone={(saved) => go({ numero: saved })} onBack={() => go({})} />
    : number > 0 && params.get("editar") === "1"
      ? <ProformaEditor number={number} onDone={(saved) => go({ numero: saved })} onBack={() => go({ numero: String(number) })} />
      : number > 0
        ? <ProformaView number={number} print={params.get("imprimir") === "1"} go={go} />
        : <ProformaList go={go} />;
  return <section className="space-y-4 pb-4" aria-labelledby="proformas-title">
    <div className="print:hidden"><PageHeader id="proformas-title" context="Cuentas por cobrar · ProFormas" title="ProFormas"
      description="Facturas proforma por concepto (cxcdbfproforma), registradas con el procedimiento del sistema anterior." /></div>
    {content}
  </section>;
}

function ProformaList({ go }: { go: (next: Record<string, string>) => void }) {
  const canCreate = useAccess(45, "create");
  const [search, setSearch] = useState("");
  const [active, setActive] = useState("");
  const [page, setPage] = useState(1);
  const [data, setData] = useState<{ items: ProformaSummary[]; totalItems: number; totalPages: number }>({ items: [], totalItems: 0, totalPages: 0 });
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async (signal?: AbortSignal) => {
    setLoading(true);
    setError(null);
    try {
      setData(await getProformas(active, page, signal));
    } catch (cause) {
      if (!signal?.aborted) setError(errorMessage(cause));
    } finally {
      if (!signal?.aborted) setLoading(false);
    }
  }, [active, page]);
  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);
    return () => controller.abort();
  }, [load]);

  return <div className="space-y-3">
    <form className={`${panelClass} grid gap-3 sm:grid-cols-[1fr_auto] sm:items-end`} onSubmit={(event) => { event.preventDefault(); setActive(search.trim()); setPage(1); }}>
      <Field label="Buscar"><input className={inputClass} value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Número, cliente o referencia" /></Field>
      <div className="flex gap-2"><button type="submit" className={buttonClass}><FiSearch aria-hidden="true" />Buscar</button>
        {canCreate ? <button type="button" className={primaryButtonClass} onClick={() => go({ nueva: "1" })}><FiPlus aria-hidden="true" />Nueva proforma</button> : null}</div>
    </form>
    {error ? <Notice tone="error">{error} <button type="button" className="ml-2 underline" onClick={() => void load()}>Reintentar</button></Notice> : null}
    {loading ? <p role="status" className={`${panelClass} text-center text-sm text-muted-foreground`}>Cargando proformas…</p> : null}
    {!loading && !error && data.items.length === 0 ? <p className={`${panelClass} text-center text-sm text-muted-foreground`}>No hay proformas registradas.</p> : null}
    {!loading && data.items.length > 0 ? <ul className="grid gap-2 md:grid-cols-2">
      {data.items.map((item) => <li key={item.number}><button type="button" onClick={() => go({ numero: String(item.number) })}
        className={`${panelClass} flex w-full flex-wrap items-center justify-between gap-2 text-left hover:border-primary/40`}>
        <span className="min-w-0"><span className="block font-semibold">#{item.number} · {item.customerName}</span>
          <span className="block text-xs text-muted-foreground">{formatDate(item.date)} · {item.sellerName || "Sin vendedor"}{item.reference ? ` · Ref. ${item.reference}` : ""}
            {item.isCanceled ? " · ANULADA" : item.invoiceNumber ? ` · Facturada ${item.invoiceNumber}` : ""}</span></span>
        <span className="font-semibold tabular-nums">{formatMoney(item.total)}</span>
      </button></li>)}
    </ul> : null}
    {data.totalPages > 1 ? <Pagination page={page} totalPages={data.totalPages} totalItems={data.totalItems} currentItems={data.items.length} cargando={loading} onPageChange={setPage} countLabel="proformas" /> : null}
  </div>;
}

const emptyLine = (concept?: ProformaConcept): ProformaDraftLine => ({
  conceptId: concept?.id ?? 0, description: concept?.name ?? "", quantity: 1, price: 0, discountPercent: 0, taxable: concept?.taxable ?? false,
});

function ProformaEditor({ number, onDone, onBack }: { number: number | null; onDone: (number: string) => void; onBack: () => void }) {
  const canSave = useAccess(45, number === null ? "create" : "modify");
  const [concepts, setConcepts] = useState<ProformaConcept[]>([]);
  const [sellers, setSellers] = useState<SearchableSelectOption[]>([]);
  const [customers, setCustomers] = useState<SearchableSelectOption[]>([]);
  const [customerId, setCustomerId] = useState("");
  const [sellerId, setSellerId] = useState("");
  const [date, setDate] = useState(todayInSantoDomingo);
  const [dueDate, setDueDate] = useState("");
  const [reference, setReference] = useState("");
  const [notes, setNotes] = useState("");
  const [lines, setLines] = useState<ProformaDraftLine[]>([emptyLine()]);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const busy = useRef(false);
  const totals = useMemo(() => proformaTotals(lines), [lines]);

  useEffect(() => {
    const controller = new AbortController();
    const tasks: Promise<unknown>[] = [
      getProformaConcepts(controller.signal).then(setConcepts),
      loadAllPages((page) => getPreInvoiceEmployees(page, controller.signal))
        .then((employees) => setSellers(employees.map((employee) => ({ value: String(employee.code), text: employee.name })))),
    ];
    if (number !== null) tasks.push(getProforma(number, controller.signal).then((detail) => {
      if (!detail.isEditable) throw new Error("La proforma está anulada o ya fue facturada; no se puede modificar.");
      setCustomerId(String(detail.customerId));
      setCustomers([{ value: String(detail.customerId), text: `${detail.customerId} · ${detail.customerName}` }]);
      setSellerId(String(detail.sellerId));
      setDate(detail.date.slice(0, 10));
      setDueDate(detail.dueDate.slice(0, 10));
      setReference(detail.reference);
      setNotes(detail.notes);
      setLines(detail.lines.map((line) => ({ conceptId: line.conceptId, description: line.description, quantity: line.quantity,
        price: line.price, discountPercent: line.discountPercent, taxable: line.taxable })));
    }));
    void Promise.all(tasks).catch((cause) => { if (!controller.signal.aborted) setError(errorMessage(cause)); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [number]);

  const searchCustomers = async (text: string, signal?: AbortSignal) => {
    const page = await obtenerCustomer(text.trim(), 1, 30, signal);
    const options = page.items.filter((item) => item.nulo === 0).map((item) => ({ value: String(item.codcli), text: `${item.codcli} · ${item.nomcli.trim()}` }));
    setCustomers(options);
    return options;
  };
  const update = (index: number, changes: Partial<ProformaDraftLine>) =>
    setLines((current) => current.map((line, position) => position === index ? { ...line, ...changes } : line));

  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (busy.current || !canSave) return;
    if (!customerId) { setError("Selecciona el cliente."); return; }
    const problem = lines.map(proformaLineError).find(Boolean);
    if (problem) { setError(problem); return; }
    if (totals.total <= 0) { setError("El total debe ser mayor que cero."); return; }
    if (dueDate && dueDate < date) { setError("El vencimiento no puede ser anterior a la fecha."); return; }
    busy.current = true;
    setSaving(true);
    setError(null);
    try {
      const payload = { date, dueDate: dueDate || null, customerId: Number(customerId), sellerId: sellerId ? Number(sellerId) : null,
        reference: reference.trim(), notes: notes.trim(), lines };
      const result = number === null ? await createProforma(payload) : await updateProforma(number, payload);
      onDone(result.number);
    } catch (cause) {
      setError(errorMessage(cause));
    } finally {
      busy.current = false;
      setSaving(false);
    }
  };

  const conceptOptions = concepts.map((concept) => ({ value: String(concept.id), text: `${concept.id} · ${concept.name}${concept.taxable ? " · gravado" : ""}` }));
  return <form className="space-y-3" onSubmit={save}>
    <div className="flex flex-wrap items-center justify-between gap-2">
      <h2 className="text-base font-semibold">{number === null ? "Nueva proforma" : `Modificar proforma ${number}`}</h2>
      <button type="button" className={buttonClass} onClick={onBack} disabled={saving}><FiArrowLeft aria-hidden="true" />Volver</button>
    </div>
    {loading ? <p role="status" className={`${panelClass} text-sm text-muted-foreground`}>Cargando…</p> : null}
    {!canSave ? <Notice tone="warning">No tienes permiso para guardar proformas.</Notice> : null}
    <fieldset disabled={saving || loading || !canSave} className="grid min-w-0 gap-3 lg:grid-cols-[minmax(0,1fr)_320px]">
      <div className="min-w-0 space-y-3">
        <div className={`${panelClass} grid gap-3 md:grid-cols-2`}>
          <Field label="Cliente"><SearchableSelect label="Cliente" value={customerId} options={customers} placeholder="Buscar por código o nombre"
            searchOptions={searchCustomers} onChange={setCustomerId} disabled={saving || number !== null} /></Field>
          <Field label="Vendedor" hint="Vacío: el vendedor del cliente."><SearchableSelect label="Vendedor" value={sellerId}
            options={[{ value: "", text: "Vendedor del cliente" }, ...sellers]} placeholder="Vendedor del cliente" onChange={setSellerId} /></Field>
          <Field label="Fecha"><input type="date" className={inputClass} value={date} onChange={(event) => setDate(event.target.value)} required /></Field>
          <Field label="Vencimiento" hint="Vacío: según la condición del cliente."><input type="date" className={inputClass} value={dueDate} onChange={(event) => setDueDate(event.target.value)} /></Field>
          <Field label="Referencia" hint={`${reference.length}/15`}><input className={inputClass} maxLength={15} value={reference} onChange={(event) => setReference(event.target.value)} /></Field>
          <Field label="Notas" hint={`${notes.length}/300`}><textarea className={`${inputClass} min-h-11`} maxLength={300} rows={2} value={notes} onChange={(event) => setNotes(event.target.value)} /></Field>
        </div>
        <div className={`${panelClass} space-y-3`}>
          <div className="flex items-center justify-between"><h3 className="text-sm font-semibold">Conceptos</h3>
            <button type="button" className={buttonClass} onClick={() => setLines((current) => [...current, emptyLine()])} disabled={lines.length >= 200}><FiPlus aria-hidden="true" />Línea</button></div>
          {lines.map((line, index) => {
            const amounts = proformaLine(line);
            return <div key={index} className="grid min-w-0 gap-2 rounded-xl border border-border p-3 md:grid-cols-[minmax(0,1.2fr)_minmax(0,1.5fr)_90px_120px_90px_auto]">
              <Field label="Concepto"><SearchableSelect label={`Concepto de la línea ${index + 1}`} value={line.conceptId ? String(line.conceptId) : ""} options={conceptOptions}
                placeholder="Concepto" onChange={(value) => { const concept = concepts.find((item) => String(item.id) === value);
                  update(index, { conceptId: Number(value), taxable: concept?.taxable ?? line.taxable, description: line.description || concept?.name || "" }); }} /></Field>
              <Field label="Descripción"><input className={inputClass} maxLength={210} value={line.description} onChange={(event) => update(index, { description: event.target.value })} /></Field>
              <Field label="Cantidad"><input type="number" inputMode="decimal" step="0.01" min="0" className={inputClass} value={line.quantity} onChange={(event) => update(index, { quantity: Number(event.target.value) })} /></Field>
              <Field label="Precio"><input type="number" inputMode="decimal" step="0.01" min="0" className={inputClass} value={line.price} onChange={(event) => update(index, { price: Number(event.target.value) })} /></Field>
              <Field label="Desc. %"><input type="number" inputMode="decimal" step="0.01" min="0" max="100" className={inputClass} value={line.discountPercent} onChange={(event) => update(index, { discountPercent: Number(event.target.value) })} /></Field>
              <div className="flex items-end justify-between gap-2 md:flex-col md:items-end">
                <label className="flex min-h-11 items-center gap-2 text-xs"><input type="checkbox" className="size-4" checked={line.taxable} onChange={(event) => update(index, { taxable: event.target.checked })} />ITBIS</label>
                <span className="text-sm font-semibold tabular-nums">{formatMoney(amounts.total)}</span>
                {lines.length > 1 ? <button type="button" aria-label={`Quitar línea ${index + 1}`} className={buttonClass} onClick={() => setLines((current) => current.filter((_, position) => position !== index))}><FiTrash2 aria-hidden="true" /></button> : null}
              </div>
            </div>;
          })}
        </div>
      </div>
      <aside className={`${panelClass} h-fit space-y-2`} aria-label="Totales">
        <h3 className="text-sm font-semibold">Totales</h3>
        <dl className="grid grid-cols-2 gap-y-1 text-sm">
          {([["Gravado", totals.taxed], ["Exento", totals.exempt], ["Descuento", totals.discount], ["ITBIS 18 %", totals.itbis]] as const).map(([label, value]) =>
            <div key={label} className="contents"><dt className="text-muted-foreground">{label}</dt><dd className="text-right tabular-nums">{formatMoney(value)}</dd></div>)}
          <dt className="border-t border-border pt-2 font-semibold">Total</dt><dd className="border-t border-border pt-2 text-right text-lg font-semibold tabular-nums">{formatMoney(totals.total)}</dd>
        </dl>
        <p className="text-xs text-muted-foreground">El servidor recalcula los importes al guardar.</p>
        {canSave ? <button type="submit" className={`${primaryButtonClass} w-full`} disabled={saving || loading}><FiSave aria-hidden="true" />{saving ? "Guardando…" : "Guardar proforma"}</button> : null}
      </aside>
    </fieldset>
    {error ? <Notice tone="error">{error}</Notice> : null}
  </form>;
}

function ProformaView({ number, print, go }: { number: number; print: boolean; go: (next: Record<string, string>) => void }) {
  const canModify = useAccess(45, "modify");
  const canCancel = useAccess(45, "cancel");
  const printConsult = useAccess(59, "print");
  const printProcess = useAccess(45, "print");
  const printReport = useAccess(51, "print");
  const canPrint = printConsult || printProcess || printReport;
  const [detail, setDetail] = useState<ProformaDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [canceling, setCanceling] = useState(false);
  const [reload, setReload] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setDetail(null);
    setError(null);
    void (print ? getProformaForPrint(number, controller.signal) : getProforma(number, controller.signal)).then(setDetail)
      .catch((cause) => { if (!controller.signal.aborted) setError(errorMessage(cause)); });
    return () => controller.abort();
  }, [number, print, reload]);

  return <div className="space-y-3">
    <div className="flex flex-wrap gap-2 print:hidden">
      <button type="button" className={buttonClass} onClick={() => go(print ? { numero: String(number) } : {})}><FiArrowLeft aria-hidden="true" />Volver</button>
      {detail && !print && canPrint ? <button type="button" className={buttonClass} onClick={() => go({ numero: String(number), imprimir: "1" })}><FiFileText aria-hidden="true" />Vista de impresión</button> : null}
      {detail && print ? <button type="button" className={primaryButtonClass} onClick={() => window.print()}><FiPrinter aria-hidden="true" />Imprimir</button> : null}
      {detail && !print && detail.isEditable && canModify ? <button type="button" className={buttonClass} onClick={() => go({ numero: String(number), editar: "1" })}><FiEdit2 aria-hidden="true" />Modificar</button> : null}
      {detail && !print && detail.isEditable && canCancel ? <button type="button" className={buttonClass} onClick={() => setCanceling(true)}><FiXCircle aria-hidden="true" />Anular</button> : null}
    </div>
    {error ? <Notice tone="error">{error}</Notice> : null}
    {!detail && !error ? <p role="status" className={`${panelClass} text-sm text-muted-foreground`}>Cargando proforma…</p> : null}
    {detail ? <article className={`${panelClass} space-y-4 print:border-0 print:p-0`}>
      <header className="flex flex-wrap justify-between gap-3 border-b border-border pb-3">
        <div><p className="text-xs uppercase tracking-wide text-muted-foreground">Factura proforma</p><p className="text-xl font-semibold">No. {detail.number}</p>
          {detail.isCanceled ? <p className="font-semibold text-red-600">ANULADA {detail.cancellationReason ? `· ${detail.cancellationReason}` : ""}</p> : null}
          {detail.invoiceNumber ? <p className="text-sm">Facturada: {detail.invoiceNumber}</p> : null}</div>
        <div className="text-right text-sm"><p>Fecha: {formatDate(detail.date)}</p><p>Vence: {formatDate(detail.dueDate)}</p>{detail.reference ? <p>Ref.: {detail.reference}</p> : null}</div>
      </header>
      <div className="grid gap-1 text-sm sm:grid-cols-2">
        <p><span className="text-muted-foreground">Cliente:</span> {detail.customerId} · {detail.customerName}</p>
        <p><span className="text-muted-foreground">RNC:</span> {detail.customerTaxId || "—"}</p>
        <p><span className="text-muted-foreground">Dirección:</span> {detail.customerAddress || "—"}</p>
        <p><span className="text-muted-foreground">Vendedor:</span> {detail.sellerName || detail.sellerId}</p>
      </div>
      <div className="overflow-x-auto"><table className="w-full min-w-[560px] text-sm">
        <thead className="border-b border-border text-left text-xs text-muted-foreground"><tr><th className="py-2">Concepto</th><th className="py-2 text-right">Cant.</th><th className="py-2 text-right">Precio</th>
          <th className="py-2 text-right">Desc.</th><th className="py-2 text-right">ITBIS</th><th className="py-2 text-right">Importe</th></tr></thead>
        <tbody>{detail.lines.map((line) => <tr key={line.order} className="border-b border-border/60">
          <td className="py-2">{line.description}</td><td className="py-2 text-right tabular-nums">{line.quantity}</td><td className="py-2 text-right tabular-nums">{formatMoney(line.price)}</td>
          <td className="py-2 text-right tabular-nums">{formatMoney(line.discount)}</td><td className="py-2 text-right tabular-nums">{formatMoney(line.itbis)}</td>
          <td className="py-2 text-right tabular-nums">{formatMoney(line.amount + line.itbis)}</td></tr>)}</tbody>
      </table></div>
      <dl className="ml-auto grid max-w-xs grid-cols-2 gap-y-1 text-sm">
        {([["Gravado", detail.taxed], ["Exento", detail.exempt], ["Descuento", detail.discount], ["ITBIS", detail.itbis]] as const).map(([label, value]) =>
          <div key={label} className="contents"><dt className="text-muted-foreground">{label}</dt><dd className="text-right tabular-nums">{formatMoney(value)}</dd></div>)}
        <dt className="border-t border-border pt-1 font-semibold">Total</dt><dd className="border-t border-border pt-1 text-right font-semibold tabular-nums">{formatMoney(detail.total)}</dd>
      </dl>
      {detail.notes ? <p className="text-sm"><span className="text-muted-foreground">Notas:</span> {detail.notes}</p> : null}
    </article> : null}
    {canceling && detail ? <CancelProformaDialog number={detail.number} onClose={() => setCanceling(false)} onCanceled={() => { setCanceling(false); setReload((value) => value + 1); }} /> : null}
  </div>;
}

function CancelProformaDialog({ number, onClose, onCanceled }: { number: number; onClose: () => void; onCanceled: () => void }) {
  const [date, setDate] = useState(todayInSantoDomingo);
  const [reason, setReason] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const busy = useRef(false);
  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (busy.current) return;
    if (!reason.trim()) { setError("Escribe el motivo de la anulación."); return; }
    busy.current = true;
    setSaving(true);
    setError(null);
    try {
      await cancelProforma(number, { date, reason: reason.trim(), cancellationTypeId: 0 });
      onCanceled();
    } catch (cause) {
      setError(errorMessage(cause));
    } finally {
      busy.current = false;
      setSaving(false);
    }
  };
  return <AppDialog open size="sm" tone="danger" icon={<FiXCircle />} title={`Anular proforma ${number}`} onClose={onClose} closeDisabled={saving}
    footer={<div className="flex justify-end gap-2"><button type="button" className={buttonClass} onClick={onClose} disabled={saving}>Volver</button>
      <button type="submit" form="cancel-proforma" className={dangerButtonClass} disabled={saving}>{saving ? "Anulando…" : "Anular"}</button></div>}>
    <form id="cancel-proforma" className="space-y-3" onSubmit={submit}>
      <Field label="Fecha de anulación"><input type="date" className={inputClass} value={date} onChange={(event) => setDate(event.target.value)} required disabled={saving} /></Field>
      <Field label="Motivo" hint={`${reason.length}/100`}><textarea className={`${inputClass} min-h-20`} maxLength={100} value={reason} onChange={(event) => setReason(event.target.value)} disabled={saving} /></Field>
      {error ? <Notice tone="error">{error}</Notice> : null}
    </form>
  </AppDialog>;
}
