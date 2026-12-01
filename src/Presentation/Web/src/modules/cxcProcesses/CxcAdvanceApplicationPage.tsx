import { useEffect, useRef, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { FiArrowLeft, FiCheck, FiPlus, FiTrash2 } from "react-icons/fi";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { isRequestCanceled, message } from "@/Views/facturas/components/facturacionShared";
import {
  applyCxcAdvances, getCxcOpenAdvances, getCxcPendingInvoices, type CxcOpenAdvance, type CxcPendingInvoice,
} from "./cxcProcessesApi";
import { formatDate, money, parseAmount, round2, today } from "./cxcProcessLogic";
import { Alert, CustomerPicker, Field, MoneyInput, Panel, buttonClass, inputClass, primaryClass } from "./CxcShared";

interface Line { advance: string; invoice: string; amount: string }

/** Aplicar cobros por adelantado a facturas (proceso 106, pa_cxc_aplicar_depositos). */
export default function CxcAdvanceApplicationPage() {
  const navigate = useNavigate();
  const [customerId, setCustomerId] = useState("");
  const [date, setDate] = useState(today());
  const [note, setNote] = useState("");
  const [advances, setAdvances] = useState<CxcOpenAdvance[]>([]);
  const [invoices, setInvoices] = useState<CxcPendingInvoice[]>([]);
  const [lines, setLines] = useState<Line[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const submitting = useRef(false);

  useEffect(() => {
    setLines([]);
    if (!customerId) { setAdvances([]); setInvoices([]); return; }
    const controller = new AbortController();
    setLoading(true);
    Promise.all([getCxcOpenAdvances(Number(customerId), controller.signal), getCxcPendingInvoices(Number(customerId), null, controller.signal)])
      .then(([openAdvances, pending]) => { setAdvances(openAdvances); setInvoices(pending); })
      .catch((reason: unknown) => { if (!isRequestCanceled(reason)) setError(message(reason, "No se pudieron cargar los anticipos y facturas.")); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [customerId]);

  const usedBy = (key: "advance" | "invoice", value: string) =>
    round2(lines.filter((line) => line[key] === value).reduce((sum, line) => sum + (parseAmount(line.amount) || 0), 0));
  const problems = [
    ...advances.filter((advance) => usedBy("advance", advance.number) > advance.balance).map((advance) => `El anticipo ${advance.number} no tiene balance suficiente.`),
    ...invoices.filter((invoice) => usedBy("invoice", invoice.number) > invoice.balance).map((invoice) => `Lo aplicado a ${invoice.number} supera su balance.`),
  ];
  const total = round2(lines.reduce((sum, line) => sum + (parseAmount(line.amount) || 0), 0));
  const complete = lines.length > 0 && lines.every((line) => line.advance && line.invoice && (parseAmount(line.amount) || 0) > 0);

  const save = async () => {
    if (submitting.current || !complete || problems.length > 0) return;
    submitting.current = true; setBusy(true); setError(null);
    try {
      const result = await applyCxcAdvances({ date, customerId: Number(customerId), sellerId: null, note,
        lines: lines.map((line) => ({ advanceNumber: line.advance, invoiceNumber: line.invoice, amount: parseAmount(line.amount) })) });
      navigate(`/cuentas-x-cobrar/cobros-adelantado/${encodeURIComponent(lines[0].advance)}`, { state: { created: true, ncf: result.number } });
    } catch (reason) {
      setError(message(reason, "No se pudo aplicar el anticipo. Sus datos se conservaron."));
    } finally { submitting.current = false; setBusy(false); }
  };

  return <section className="mx-auto flex max-w-5xl flex-col gap-4 p-3 pb-28 sm:p-5">
    <PageHeader id="cxc-aplicar" context="Cuentas por cobrar" title="Aplicar cobros por adelantado"
      description="Rebaja el balance de las facturas con el balance disponible de los anticipos del cliente."
      action={<Link className={buttonClass} to="/cuentas-x-cobrar/cobros-adelantado"><FiArrowLeft />Volver</Link>} />
    {error ? <Alert>{error}</Alert> : null}
    <Panel title="Cliente">
      <div className="grid gap-3 sm:grid-cols-3">
        <div className="sm:col-span-2"><CustomerPicker value={customerId} onChange={(value) => setCustomerId(value)} /></div>
        <Field label="Fecha"><input type="date" className={inputClass} value={date} onChange={(event) => setDate(event.target.value)} /></Field>
        <Field label="Nota" wide><input className={inputClass} maxLength={100} value={note} onChange={(event) => setNote(event.target.value)} /></Field>
      </div>
    </Panel>
    {loading ? <p className="text-sm text-muted-foreground">Cargando…</p> : null}
    {customerId && !loading && advances.length === 0 ? <Alert tone="info">El cliente no tiene cobros por adelantado con balance.</Alert> : null}
    {advances.length > 0 ? <Panel title="Aplicaciones" action={<button type="button" className={buttonClass}
      onClick={() => setLines([...lines, { advance: advances[0].number, invoice: "", amount: "" }])}><FiPlus />Agregar</button>}>
      <ul className="mb-3 grid gap-1 text-sm sm:grid-cols-2">{advances.map((advance) => <li key={advance.number} className="rounded-lg bg-muted/30 px-3 py-2">
        <strong className="font-mono">{advance.number}</strong> · {formatDate(advance.date)} · disponible {money.format(round2(advance.balance - usedBy("advance", advance.number)))}</li>)}</ul>
      <ul className="flex flex-col gap-2">{lines.map((line, index) => {
        const set = (patch: Partial<Line>) => setLines(lines.map((item, position) => (position === index ? { ...item, ...patch } : item)));
        return <li key={index} className="grid gap-2 rounded-xl border border-border p-3 sm:grid-cols-[1fr_1fr_10rem_auto]">
          <SearchableSelect label="Anticipo" placeholder="Anticipo" value={line.advance}
            options={advances.map((advance) => ({ value: advance.number, text: `${advance.number} · ${money.format(advance.balance)}` }))} onChange={(advance) => set({ advance })} />
          <SearchableSelect label="Factura" placeholder="Factura" value={line.invoice}
            options={invoices.map((invoice) => ({ value: invoice.number, text: `${invoice.number} · balance ${money.format(invoice.balance)}` }))} onChange={(invoice) => set({ invoice })} />
          <Field label="Monto"><MoneyInput label={`Monto ${index + 1}`} value={line.amount} onChange={(amount) => set({ amount })} /></Field>
          <div className="flex items-end"><button type="button" className={buttonClass} aria-label={`Quitar ${index + 1}`} onClick={() => setLines(lines.filter((_, position) => position !== index))}><FiTrash2 /></button></div>
        </li>;
      })}</ul>
      {problems.map((problem) => <p key={problem} className="mt-2 text-sm text-red-700">{problem}</p>)}
    </Panel> : null}
    <div className="sticky bottom-0 z-10 flex flex-wrap items-center justify-end gap-3 rounded-2xl border border-border bg-card/95 p-3 shadow-lg backdrop-blur">
      <span className="text-sm tabular-nums">Total a aplicar {money.format(total)}</span>
      <button type="button" className={primaryClass} disabled={busy || !complete || problems.length > 0} onClick={() => void save()}><FiCheck />{busy ? "Aplicando…" : "Aplicar"}</button>
    </div>
  </section>;
}
