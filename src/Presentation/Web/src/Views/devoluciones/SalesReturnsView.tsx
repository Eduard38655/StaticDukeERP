import { useAccess } from "@/modules/security/useAccess";
import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useMemo, useState, type FormEvent } from "react";
import { FiArrowRight, FiCheck, FiFileText, FiPlus, FiPrinter, FiRotateCcw, FiSearch, FiTrash2 } from "react-icons/fi";
import { useNavigate } from "react-router-dom";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { AppDialog } from "@/components/ui/AppDialog";
import { calculateSalesReturn, validateReturnQuantities } from "@/modules/salesReturns/salesReturnCalculations";
import Pagination from "@/Views/clientes/Pagination";
import { isRequestCanceled, message } from "@/Views/facturas/components/facturacionShared";
import {
  createSalesReturn,
  cancelSalesReturn,
  getAccountingAccounts,
  getSalesReturnInvoice,
  getSalesReturnInvoices,
  getSalesReturns,
  type AccountingAccount,
  type SalesReturnAccountingLineInput,
  type SalesReturnCreated,
  type SalesReturnInvoice,
  type SalesReturnInvoiceSummary,
  type SalesReturnSummary,
} from "@/modules/salesReturns/salesReturnApi";

const money = new Intl.NumberFormat("es-DO", { style: "currency", currency: "DOP" });
const quantity = new Intl.NumberFormat("es-DO", { maximumFractionDigits: 3 });
type Tab = "process" | "history";
type RefundMethod = "cash" | "voucher" | "credit";
interface AccountingRow extends SalesReturnAccountingLineInput { id: number }

export default function SalesReturnsView() {
  const navigate = useNavigate();
  const canProcess = useAccess(8);
  const canHistory = useAccess(115);
  const canAccounting = useAccess(600);
  const canCreate = useAccess(8, "create");
  const [tab, setTab] = useState<Tab>(canProcess ? "process" : "history");
  const [invoiceSearch, setInvoiceSearch] = useState("");
  const [activeInvoiceSearch, setActiveInvoiceSearch] = useState("");
  const [invoiceOptions, setInvoiceOptions] = useState<SalesReturnInvoiceSummary[]>([]);
  const [invoice, setInvoice] = useState<SalesReturnInvoice | null>(null);
  const [loadingInvoices, setLoadingInvoices] = useState(true);
  const [loadingInvoice, setLoadingInvoice] = useState(false);
  const [date, setDate] = useState(() => new Date().toLocaleDateString("en-CA"));
  const [comment, setComment] = useState("");
  const [returnTax, setReturnTax] = useState(true);
  const [refundMethod, setRefundMethod] = useState<RefundMethod>("cash");
  const [returnQuantities, setReturnQuantities] = useState<Record<number, string>>({});
  const [accounts, setAccounts] = useState<AccountingAccount[]>([]);
  const [accountingRows, setAccountingRows] = useState<AccountingRow[]>([]);
  const [nextAccountingId, setNextAccountingId] = useState(1);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [created, setCreated] = useState<SalesReturnCreated | null>(null);
  const [historySearch, setHistorySearch] = useState("");
  const [activeHistorySearch, setActiveHistorySearch] = useState("");
  const [historyPage, setHistoryPage] = useState(1);
  const [history, setHistory] = useState<SalesReturnSummary[]>([]);
  const [historyTotal, setHistoryTotal] = useState(0);
  const [historyPages, setHistoryPages] = useState(1);
  const [loadingHistory, setLoadingHistory] = useState(true);
  const [refresh, setRefresh] = useState(0);
  const [invoicePage, setInvoicePage] = useState(1);
  const [invoicePages, setInvoicePages] = useState(1);
  const [invoiceTotal, setInvoiceTotal] = useState(0);
  const [cancelTarget, setCancelTarget] = useState<SalesReturnSummary | null>(null);
  const [cancelDate, setCancelDate] = useState(() => new Date().toLocaleDateString("en-CA"));
  const [cancelReason, setCancelReason] = useState("");
  const [cancelError, setCancelError] = useState<string | null>(null);
  const [canceling, setCanceling] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    if (!canProcess) return;
    void getSalesReturnInvoices(activeInvoiceSearch, invoicePage, 12, controller.signal)
      .then((response) => {
        setInvoiceOptions(response.items);
        setInvoicePages(response.totalPages || 1);
        setInvoiceTotal(response.totalItems);
        if (response.totalPages > 0 && invoicePage > response.totalPages) setInvoicePage(response.totalPages);
      })
      .catch((reason: unknown) => { if (!isRequestCanceled(reason)) setError(message(reason, "No se pudieron cargar las facturas disponibles.")); })
      .finally(() => { if (!controller.signal.aborted) setLoadingInvoices(false); });
    return () => controller.abort();
  }, [activeInvoiceSearch, invoicePage, refresh, canProcess]);

  useEffect(() => {
    const controller = new AbortController();
    if (!canAccounting || !canProcess) return;
    void getAccountingAccounts(controller.signal).then(setAccounts).catch(() => setAccounts([]));
    return () => controller.abort();
  }, [canAccounting, canProcess]);

  useEffect(() => {
    if (tab !== "history" || !canHistory) return;
    const controller = new AbortController();
    void getSalesReturns(activeHistorySearch, historyPage, 20, controller.signal)
      .then((response) => {
        setHistory(response.items);
        setHistoryTotal(response.totalItems);
        setHistoryPages(response.totalPages || 1);
      })
      .catch((reason: unknown) => { if (!isRequestCanceled(reason)) setError(message(reason, "No se pudieron cargar las devoluciones.")); })
      .finally(() => { if (!controller.signal.aborted) setLoadingHistory(false); });
    return () => controller.abort();
  }, [activeHistorySearch, historyPage, tab, refresh, canHistory]);

  const totals = useMemo(() => calculateSalesReturn(invoice, returnQuantities, returnTax), [invoice, returnQuantities, returnTax]);

  const accountOptions = useMemo(() => accounts.map((account) => ({
    value: account.codigo,
    text: `${account.codigo.trim()} · ${account.descripcion.trim()}`,
  })), [accounts]);

  const selectInvoice = async (summary: SalesReturnInvoiceSummary) => {
    setLoadingInvoice(true);
    setError(null);
    setCreated(null);
    setInvoice(null);
    setReturnQuantities({});
    setAccountingRows([]);
    try {
      const result = await getSalesReturnInvoice(summary.number);
      setInvoice(result);
      setRefundMethod(result.invoiceKind === 1 ? "credit" : "cash");
    } catch (reason) {
      setError(message(reason, "No se pudo abrir la factura."));
    } finally {
      setLoadingInvoice(false);
    }
  };

  const submitReturn = async (event: FormEvent) => {
    event.preventDefault();
    if (saving || !canCreate) return;
    if (!invoice || totals.selected === 0) {
      setError("Indica la cantidad que vas a devolver en al menos un artículo.");
      return;
    }
    if (comment.trim().length > 100) {
      setError("La observación admite hasta 100 caracteres.");
      return;
    }
    const quantityError = validateReturnQuantities(invoice, returnQuantities);
    if (quantityError) { setError(quantityError); return; }
    const validAccounting = accountingRows.map(({ account, debit, credit, order }) => ({ account, debit: Number(debit), credit: Number(credit), order }));
    if (validAccounting.some((row) => !row.account || row.debit < 0 || row.credit < 0 ||
      !Number.isFinite(row.debit) || !Number.isFinite(row.credit) || (row.debit > 0 && row.credit > 0) || (row.debit === 0 && row.credit === 0))) {
      setError("Completa las cuentas y los importes del asiento o elimina los renglones vacíos.");
      return;
    }
    setSaving(true);
    setError(null);
    try {
      const result = await createSalesReturn({
        invoiceNumber: invoice.number,
        date,
        comment: comment.trim(),
        returnTax,
        refundMethod,
        lines: invoice.lines
          .map((line) => ({ order: line.order, quantity: Number(returnQuantities[line.order] ?? 0) }))
          .filter((line) => line.quantity > 0),
        accountingLines: validAccounting,
      });
      setCreated(result);
      setInvoice(null);
      setReturnQuantities({});
      setAccountingRows([]);
      setActiveInvoiceSearch(invoice.number);
      setInvoiceSearch(invoice.number);
      setInvoicePage(1);
      setLoadingInvoices(true);
      setRefresh((current) => current + 1);
    } catch (reason) {
      setError(message(reason, "No se pudo procesar la devolución."));
    } finally {
      setSaving(false);
    }
  };

  const submitCancellation = async (event: FormEvent) => {
    event.preventDefault();
    if (!cancelTarget || canceling) return;
    setCanceling(true);
    setCancelError(null);
    try {
      const result = await cancelSalesReturn(cancelTarget.number, { date: cancelDate, reason: cancelReason.trim() });
      setNotice(`Devolución ${result.number} anulada. El saldo disponible de la factura fue actualizado.`);
      setCancelTarget(null);
      setCreated(null);
      setInvoice(null);
      setError(null);
      setLoadingInvoices(true);
      setLoadingHistory(true);
      setRefresh((current) => current + 1);
    } catch (reason) {
      setCancelError(message(reason, "No se pudo anular la devolución."));
    } finally {
      setCanceling(false);
    }
  };

  return (
    <section className="flex min-h-0 flex-col gap-3 text-[13px] lg:h-full" aria-labelledby="sales-returns-title">
      <PageHeader
        id="sales-returns-title"
        context="Inventario · Ventas"
        title="Devoluciones de ventas"
        description="Registra artículos devueltos desde su factura y conserva el saldo disponible por línea."
        action={<span className="inline-flex items-center gap-2 self-start rounded-xl border border-primary/20 bg-primary/[.06] px-3 py-2 text-xs font-semibold text-primary"><FiRotateCcw /> Proceso de devolución</span>}
      />

      <div className="flex w-fit rounded-xl border border-border bg-card p-1 shadow-sm" role="tablist" aria-label="Sección de devoluciones">
        <Access code={8}><button type="button" role="tab" aria-selected={tab === "process"} onClick={() => setTab("process")} className={`rounded-lg px-3 py-2 text-xs font-semibold pointer-coarse:min-h-11 pointer-coarse:text-sm ${tab === "process" ? "bg-primary text-primary-foreground shadow-sm" : "text-muted-foreground hover:bg-muted"}`}>Procesar devolución</button></Access>
        <Access code={115}><button type="button" role="tab" aria-selected={tab === "history"} onClick={() => { setLoadingHistory(true); setTab("history"); }} className={`rounded-lg px-3 py-2 text-xs font-semibold pointer-coarse:min-h-11 pointer-coarse:text-sm ${tab === "history" ? "bg-primary text-primary-foreground shadow-sm" : "text-muted-foreground hover:bg-muted"}`}>Devoluciones registradas</button></Access>
      </div>

      {error ? <p className="rounded-xl border border-red-200 bg-red-50 px-4 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}
      {notice ? <p className="rounded-xl border border-emerald-200 bg-emerald-50 px-4 py-2.5 text-sm text-emerald-900" role="status">{notice}</p> : null}

      {created ? (
        <div className="flex flex-wrap items-center gap-3 rounded-2xl border border-emerald-200 bg-emerald-50 px-4 py-3 text-emerald-900" role="status">
          <span className="grid size-9 place-items-center rounded-full bg-emerald-600 text-white"><FiCheck /></span>
          <div className="min-w-0 flex-1"><strong className="block">Devolución {created.number} procesada</strong><span className="text-xs">NCF {created.ncf || "No generado"} · Total {money.format(created.total)}</span></div>
          <Access capability="print"><button type="button" onClick={() => navigate(`/inventario/devoluciones/${encodeURIComponent(created.number)}/imprimir`)} className="inline-flex items-center gap-2 rounded-lg border border-emerald-300 bg-white px-3 py-2 text-xs font-semibold hover:bg-emerald-100"><FiPrinter /> Imprimir</button></Access>
          <Access capability="create"><button type="button" onClick={() => { setCreated(null); setError(null); }} className="rounded-lg px-3 py-2 text-xs font-semibold hover:bg-emerald-100">Nueva devolución</button></Access>
        </div>
      ) : null}

      {tab === "process" ? (
        <div className="grid min-h-0 flex-1 gap-3 xl:grid-cols-[minmax(0,1fr)_320px]">
          <div className="flex min-h-0 flex-col gap-3 overflow-hidden rounded-2xl border border-border bg-card shadow-sm">
            <form onSubmit={(event) => { event.preventDefault(); setLoadingInvoices(true); setActiveInvoiceSearch(invoiceSearch.trim()); setInvoicePage(1); setRefresh((current) => current + 1); }} className="flex shrink-0 gap-2 border-b border-border p-3">
              <label className="sr-only" htmlFor="return-invoice-search">Buscar factura</label>
              <div className="relative min-w-0 flex-1"><FiSearch className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-muted-foreground" /><input id="return-invoice-search" value={invoiceSearch} onChange={(event) => setInvoiceSearch(event.target.value)} placeholder="Factura, NCF, cliente o RNC" className="min-h-10 w-full rounded-xl border border-border bg-background pl-9 pr-3 text-sm outline-none focus:border-primary focus:ring-2 focus:ring-primary/15" /></div>
              <button type="submit" className="inline-flex min-h-10 items-center gap-2 rounded-xl bg-primary px-4 text-sm font-semibold text-primary-foreground hover:opacity-90"><FiSearch />Buscar</button>
            </form>

            {!invoice ? (
              <div className="min-h-0 flex-1 overflow-y-auto p-3">
                {loadingInvoice ? <p className="p-6 text-center text-sm text-muted-foreground">Abriendo factura...</p> : null}
                {!loadingInvoices && invoiceOptions.length === 0 ? <div className="grid min-h-52 place-items-center text-center"><div><span className="mx-auto grid size-12 place-items-center rounded-2xl bg-primary/[.08] text-xl text-primary"><FiFileText /></span><p className="mt-3 font-semibold">No hay facturas pendientes de devolución</p><p className="mt-1 text-xs text-muted-foreground">Busca otra factura activa con saldo disponible para devolver.</p></div></div> : null}
                <div className="grid gap-2 md:grid-cols-2">
                  {invoiceOptions.map((item) => (
                    <button key={item.number} type="button" disabled={loadingInvoice} onClick={() => void selectInvoice(item)} className="group rounded-xl border border-border bg-background p-3 text-left transition hover:border-primary/40 hover:bg-primary/[.025] focus-visible:outline-2 focus-visible:outline-primary disabled:opacity-50">
                      <span className="flex items-center justify-between gap-3"><strong className="font-mono text-sm">{item.number}</strong><span className={`rounded-full px-2 py-0.5 text-[10px] font-semibold ${item.invoiceKind === 1 ? "bg-sky-100 text-sky-800" : "bg-emerald-100 text-emerald-800"}`}>{item.invoiceKind === 1 ? "Crédito" : "Contado"}</span></span>
                      <span className="mt-1 block truncate font-medium">{item.clientName}</span>
                      <span className="mt-1 flex items-center justify-between text-[11px] text-muted-foreground"><span>NCF {item.ncf || "—"}</span><span>Disponible {money.format(Math.max(0, item.total - item.returnedTotal))}</span></span>
                      <span className="mt-2 flex items-center gap-1 text-[11px] font-semibold text-primary">Abrir factura <FiArrowRight className="transition-transform group-hover:translate-x-0.5" /></span>
                    </button>
                  ))}
                </div>
                {loadingInvoices ? <p className="p-4 text-center text-xs text-muted-foreground">Cargando facturas...</p> : null}
                <Pagination page={invoicePage} totalPages={invoicePages} totalItems={invoiceTotal} currentItems={invoiceOptions.length} cargando={loadingInvoices} onPageChange={(page) => { setLoadingInvoices(true); setInvoicePage(page); }} countLabel="facturas" />
              </div>
            ) : (
              <form id="sales-return-form" onSubmit={submitReturn} className="flex min-h-0 flex-1 flex-col overflow-hidden">
                <div className="flex shrink-0 flex-wrap items-start justify-between gap-3 border-b border-border bg-muted/20 px-4 py-3">
                  <div className="min-w-0"><button type="button" onClick={() => setInvoice(null)} className="mb-1 text-xs font-semibold text-primary hover:underline">← Cambiar factura</button><h2 className="font-mono text-lg font-bold">{invoice.number}</h2><p className="truncate text-sm font-medium">{invoice.clientName}</p><p className="text-xs text-muted-foreground">NCF {invoice.ncf || "—"} · {invoice.invoiceKind === 1 ? "Factura a crédito" : "Factura de contado"}</p></div>
                  <div className="grid grid-cols-2 gap-x-5 gap-y-1 text-right text-xs"><span className="text-muted-foreground">Fecha</span><strong>{formatDate(invoice.date)}</strong><span className="text-muted-foreground">Días transcurridos</span><strong>{daysElapsed(invoice.date)}</strong><span className="text-muted-foreground">Total factura</span><strong>{money.format(invoice.total)}</strong><span className="text-muted-foreground">Devuelto</span><strong>{money.format(invoice.returnedTotal)}</strong></div>
                </div>

                <div className="min-h-0 flex-1 overflow-auto">
                  <table className="w-full min-w-[760px] text-left text-xs">
                    <thead className="sticky top-0 z-10 border-b border-border bg-muted/90 text-[10px] uppercase tracking-wide text-muted-foreground"><tr><th className="px-3 py-2.5">Artículo</th><th className="px-3 py-2.5 text-right">Vendida</th><th className="px-3 py-2.5 text-right">Devuelta</th><th className="px-3 py-2.5 text-right">Disponible</th><th className="px-3 py-2.5 text-right">Precio</th><th className="px-3 py-2.5 text-right">Devolver</th></tr></thead>
                    <tbody className="divide-y divide-border">
                      {invoice.lines.map((line) => <tr key={line.order} className="hover:bg-muted/20"><td className="max-w-[280px] px-3 py-2.5"><strong className="block truncate">{line.description}</strong><span className="text-[10px] text-muted-foreground">Código {line.productId} · ITBIS {quantity.format(line.taxRate)}%</span></td><td className="px-3 py-2.5 text-right tabular-nums">{quantity.format(line.soldQuantity)} {line.unit}</td><td className="px-3 py-2.5 text-right tabular-nums">{quantity.format(line.returnedQuantity)}</td><td className="px-3 py-2.5 text-right font-semibold tabular-nums">{quantity.format(line.availableQuantity)}</td><td className="px-3 py-2.5 text-right tabular-nums">{money.format(line.unitPrice)}</td><td className="px-3 py-2.5 text-right"><input aria-label={`Cantidad a devolver: ${line.description}`} type="number" min="0" max={line.availableQuantity} step="0.01" value={returnQuantities[line.order] ?? ""} onChange={(event) => setReturnQuantities((current) => ({ ...current, [line.order]: event.target.value }))} className="h-9 w-28 rounded-lg border border-border bg-background px-2 text-right tabular-nums outline-none focus:border-primary focus:ring-2 focus:ring-primary/15" /></td></tr>)}
                    </tbody>
                  </table>
                  {invoice.lines.length === 0 ? <p className="p-8 text-center text-sm text-muted-foreground">La factura no tiene líneas para devolver.</p> : null}
                </div>

                <div className="grid shrink-0 gap-3 border-t border-border bg-muted/15 p-3 sm:grid-cols-2">
                  <label className="flex items-center gap-2 rounded-xl border border-border bg-card px-3 py-2.5"><input type="checkbox" checked={returnTax} onChange={(event) => setReturnTax(event.target.checked)} className="size-4 accent-primary" /><span><strong className="block text-xs">Devolver ITBIS</strong><span className="text-[10px] text-muted-foreground">{returnTax ? "Incluye el impuesto original." : "Calcula el retorno sin impuesto."}</span></span></label>
                  <label className="rounded-xl border border-border bg-card px-3 py-2"><span className="mb-1 block text-[10px] font-semibold uppercase tracking-wide text-muted-foreground">Fecha de devolución</span><input type="date" required value={date} onChange={(event) => setDate(event.target.value)} className="w-full bg-transparent text-sm outline-none" /></label>
                  <label className="sm:col-span-2"><span className="mb-1 block text-[10px] font-semibold uppercase tracking-wide text-muted-foreground">Concepto</span><input maxLength={100} value={comment} onChange={(event) => setComment(event.target.value)} placeholder="Motivo o detalle de la devolución" className="min-h-10 w-full rounded-xl border border-border bg-card px-3 outline-none focus:border-primary focus:ring-2 focus:ring-primary/15" /></label>
                  <fieldset className="sm:col-span-2"><legend className="mb-1.5 text-[10px] font-semibold uppercase tracking-wide text-muted-foreground">Acreditar al cliente</legend>
                    {invoice.invoiceKind === 1 ? <div className="flex items-center gap-3 rounded-xl border border-sky-200 bg-sky-50 px-3 py-2 text-xs text-sky-900"><span className="grid size-7 place-items-center rounded-lg bg-sky-600 text-white"><FiRotateCcw /></span><span><strong>Aplicar a saldo de crédito</strong><span className="block text-[10px]">El sistema genera la nota de crédito contra esta factura.</span></span></div> : <div className="grid grid-cols-2 gap-2"><Choice selected={refundMethod === "cash"} onClick={() => setRefundMethod("cash")} title="Efectivo" subtitle="Reembolso en caja" /><Choice selected={refundMethod === "voucher"} onClick={() => setRefundMethod("voucher")} title="Voucher" subtitle="Crédito para otra compra" /></div>}
                  </fieldset>

                  <details className="sm:col-span-2 rounded-xl border border-border bg-card px-3 py-2.5">
                    <summary className="cursor-pointer text-xs font-semibold">Asiento contable <span className="font-normal text-muted-foreground">· opcional</span></summary>
                    <p className="mt-2 text-[11px] leading-5 text-muted-foreground">Añade las cuentas que correspondan. El asiento se guarda con tipo DV y debe quedar balanceado. Sin renglones, se registra la devolución operativa sin asiento.</p>
                    <div className="mt-2 space-y-2">
                      {accountingRows.map((row) => <div key={row.id} className="grid gap-2 rounded-lg border border-border p-2 md:grid-cols-[minmax(180px,1fr)_120px_120px_36px]">
                        <SearchableSelect label="Cuenta contable" value={row.account} options={accountOptions} placeholder="Seleccionar cuenta" onChange={(account) => updateAccountingRow(row.id, { account })} />
                        <label className="text-[10px] text-muted-foreground">Débito<input aria-label="Débito" type="number" min="0" step="0.01" value={row.debit || ""} onChange={(event) => updateAccountingRow(row.id, { debit: Number(event.target.value) })} className="mt-1 h-9 w-full rounded-lg border border-border bg-background px-2 text-right text-xs text-foreground" /></label>
                        <label className="text-[10px] text-muted-foreground">Crédito<input aria-label="Crédito" type="number" min="0" step="0.01" value={row.credit || ""} onChange={(event) => updateAccountingRow(row.id, { credit: Number(event.target.value) })} className="mt-1 h-9 w-full rounded-lg border border-border bg-background px-2 text-right text-xs text-foreground" /></label>
                        <button type="button" onClick={() => setAccountingRows((current) => current.filter((item) => item.id !== row.id))} className="self-end rounded-lg p-2 text-muted-foreground hover:bg-red-50 hover:text-red-600" aria-label="Quitar renglón"><FiTrash2 /></button>
                      </div>)}
                      <Access capability="create"><button type="button" onClick={() => { setAccountingRows((current) => [...current, { id: nextAccountingId, account: "", debit: 0, credit: 0, order: nextAccountingId }]); setNextAccountingId((current) => current + 1); }} className="inline-flex items-center gap-1 rounded-lg border border-dashed border-border px-3 py-2 text-xs font-semibold hover:border-primary/40 hover:text-primary"><FiPlus />Agregar renglón</button></Access>
                    </div>
                  </details>
                </div>
              </form>
            )}
          </div>

          <aside className="flex flex-col gap-3 rounded-2xl border border-border bg-card p-4 shadow-sm xl:overflow-y-auto">
            <div><p className="text-[10px] font-bold uppercase tracking-[.14em] text-primary">Resumen</p><h2 className="mt-1 text-base font-bold">Devolución</h2></div>
            <div className="rounded-xl border border-border bg-muted/20 p-3">
              <div className="flex justify-between py-1 text-xs text-muted-foreground"><span>Artículos</span><span>{totals.selected}</span></div>
              <div className="flex justify-between py-1 text-xs text-muted-foreground"><span>Subtotal</span><span className="tabular-nums text-foreground">{money.format(totals.subtotal)}</span></div>
              <div className="flex justify-between py-1 text-xs text-muted-foreground"><span>ITBIS</span><span className="tabular-nums text-foreground">{money.format(totals.tax)}</span></div>
              <div className="mt-2 flex items-end justify-between border-t border-border pt-3"><span className="text-xs font-semibold">Total a acreditar</span><strong className="text-xl tabular-nums text-primary">{money.format(totals.total)}</strong></div>
            </div>
            {invoice ? <div className="rounded-xl border border-border px-3 py-2.5 text-xs"><p className="text-muted-foreground">Acreditación</p><strong className="mt-0.5 block">{refundMethod === "cash" ? "Efectivo" : refundMethod === "voucher" ? "Voucher" : "Saldo de crédito"}</strong></div> : <p className="rounded-xl border border-dashed border-border px-3 py-4 text-center text-xs text-muted-foreground">Selecciona una factura para preparar una devolución.</p>}
            <div className="mt-auto grid gap-2 pt-2">
              <Access capability={["create", "modify"]}><button type="submit" form="sales-return-form" disabled={!invoice || saving || totals.total <= 0} className="inline-flex min-h-11 items-center justify-center gap-2 rounded-xl bg-primary px-4 text-sm font-bold text-primary-foreground shadow-sm shadow-primary/15 hover:opacity-90 disabled:cursor-not-allowed disabled:opacity-45">{saving ? "Procesando..." : <><FiCheck /> Procesar devolución</>}</button></Access>
              {invoice ? <button type="button" onClick={() => { setInvoice(null); setReturnQuantities({}); setError(null); }} className="min-h-10 rounded-xl border border-border px-4 text-sm font-semibold hover:bg-muted">Cancelar</button> : null}
            </div>
          </aside>
        </div>
      ) : (
        <HistoryTable
          search={historySearch}
          setSearch={setHistorySearch}
          submitSearch={(value) => { setLoadingHistory(true); setActiveHistorySearch(value.trim()); setHistoryPage(1); setRefresh((current) => current + 1); }}
          items={history}
          page={historyPage}
          totalPages={historyPages}
          totalItems={historyTotal}
          loading={loadingHistory}
          onPageChange={(page) => { setLoadingHistory(true); setHistoryPage(page); }}
          onPrint={(number) => navigate(`/inventario/devoluciones/${encodeURIComponent(number)}/imprimir`)}
          onCancel={(item) => { setCancelTarget(item); setCancelDate(new Date().toLocaleDateString("en-CA")); setCancelReason(""); setCancelError(null); setNotice(null); }}
        />
      )}
      <AppDialog open={cancelTarget !== null} title={`Anular devolución ${cancelTarget?.number ?? ""}`} description="Revisa el documento y confirma el motivo de anulación." tone="danger" size="sm" onClose={() => setCancelTarget(null)} closeDisabled={canceling}>
        <form onSubmit={submitCancellation} className="space-y-4">
          <p className="text-sm">Factura <strong>{cancelTarget?.invoiceNumber}</strong> · {cancelTarget?.clientName}<br />Total: <strong>{money.format(cancelTarget?.total ?? 0)}</strong></p>
          <p className="text-sm text-muted-foreground">La anulación revierte el inventario y la acreditación. Un voucher utilizado o un período cerrado impiden anular.</p>
          <label className="block text-sm font-medium">Fecha de anulación<input type="date" required value={cancelDate} onChange={(event) => setCancelDate(event.target.value)} disabled={canceling} className="mt-1 w-full rounded-lg border border-border bg-background px-3 py-2" /></label>
          <label className="block text-sm font-medium">Motivo<textarea required maxLength={70} value={cancelReason} onChange={(event) => setCancelReason(event.target.value)} disabled={canceling} rows={3} className="mt-1 w-full rounded-lg border border-border bg-background px-3 py-2" /></label>
          {cancelError ? <p role="alert" className="text-sm text-destructive">{cancelError}</p> : null}
          <div className="flex justify-end gap-2"><Access capability="cancel"><button type="button" disabled={canceling} onClick={() => setCancelTarget(null)} className="rounded-lg border border-border px-3 py-2">Volver</button></Access><button type="submit" disabled={canceling || !cancelReason.trim()} className="rounded-lg bg-destructive px-3 py-2 font-semibold text-white disabled:opacity-50">{canceling ? "Anulando..." : "Confirmar anulación"}</button></div>
        </form>
      </AppDialog>
    </section>
  );

  function updateAccountingRow(id: number, update: Partial<AccountingRow>) {
    setAccountingRows((current) => current.map((row) => row.id === id ? { ...row, ...update } : row));
  }
}

function Choice({ selected, onClick, title, subtitle }: { selected: boolean; onClick: () => void; title: string; subtitle: string }) {
  return <button type="button" aria-pressed={selected} onClick={onClick} className={`rounded-xl border px-3 py-2 text-left transition ${selected ? "border-primary bg-primary/[.06] ring-1 ring-primary/20" : "border-border hover:bg-muted/40"}`}><strong className="block text-xs">{title}</strong><span className="mt-0.5 block text-[10px] text-muted-foreground">{subtitle}</span></button>;
}

function HistoryTable({ search, setSearch, submitSearch, items, page, totalPages, totalItems, loading, onPageChange, onPrint, onCancel }: {
  search: string;
  setSearch: (value: string) => void;
  submitSearch: (value: string) => void;
  items: SalesReturnSummary[];
  page: number;
  totalPages: number;
  totalItems: number;
  loading: boolean;
  onPageChange: (page: number) => void;
  onPrint: (number: string) => void;
  onCancel: (item: SalesReturnSummary) => void;
}) {
  return <div className="flex min-h-0 flex-1 flex-col overflow-hidden rounded-2xl border border-border bg-card shadow-sm">
    <form onSubmit={(event) => { event.preventDefault(); submitSearch(search); }} className="flex shrink-0 gap-2 border-b border-border p-3">
      <label className="sr-only" htmlFor="returns-history-search">Buscar devolucion</label>
      <input id="returns-history-search" value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Devolucion, factura, NCF o cliente" className="min-h-10 flex-1 rounded-xl border border-border bg-background px-3 text-sm outline-none focus:border-primary" />
      <button className="inline-flex items-center gap-2 rounded-xl bg-primary px-4 text-sm font-semibold text-primary-foreground"><FiSearch />Buscar</button>
    </form>
    <div className="min-h-0 flex-1 overflow-auto">
      <table className="w-full min-w-[850px] text-left text-xs">
        <thead className="sticky top-0 bg-muted/70 text-[10px] uppercase tracking-wide text-muted-foreground">
          <tr><th className="px-4 py-3">Devolucion</th><th className="px-4 py-3">Factura</th><th className="px-4 py-3">NCF</th><th className="px-4 py-3">Cliente</th><th className="px-4 py-3 text-right">ITBIS</th><th className="px-4 py-3 text-right">Total</th><th className="px-4 py-3">Estado</th><th className="px-4 py-3">Acciones</th></tr>
        </thead>
        <tbody className="divide-y divide-border">{items.map((item) => <tr key={item.number} className="hover:bg-muted/20">
          <td className="px-4 py-3"><strong className="block font-mono">{item.number}</strong><span className="text-[10px] text-muted-foreground">{formatDate(item.date)}</span></td>
          <td className="px-4 py-3 font-mono">{item.invoiceNumber}</td><td className="px-4 py-3 font-mono">{item.ncf || "—"}</td><td className="max-w-56 truncate px-4 py-3">{item.clientName}</td>
          <td className="px-4 py-3 text-right tabular-nums">{money.format(item.tax)}</td><td className="px-4 py-3 text-right font-semibold tabular-nums">{money.format(item.total)}</td>
          <td className="px-4 py-3"><span className={`rounded-full px-2 py-1 font-semibold ${item.isCanceled ? "bg-red-100 text-red-800" : "bg-emerald-100 text-emerald-800"}`}>{item.isCanceled ? "Anulada" : "Activa"}</span>{item.isCanceled ? <p className="mt-2 max-w-48 text-[10px] text-muted-foreground">{item.cancellationDate ? formatDate(item.cancellationDate) : ""} · {item.cancellationReason}</p> : null}</td>
          <td className="px-4 py-3"><div className="flex items-center gap-2"><Access capability="print"><button type="button" onClick={() => onPrint(item.number)} className="grid size-8 place-items-center rounded-lg hover:bg-primary/10 hover:text-primary pointer-coarse:size-11" aria-label={`Imprimir devolucion ${item.number}`}><FiPrinter /></button></Access>{!item.isCanceled ? <button type="button" onClick={() => onCancel(item)} className="rounded-lg border border-red-200 px-2 py-1.5 font-semibold text-red-700 hover:bg-red-50 pointer-coarse:min-h-11">Anular</button> : null}</div></td>
        </tr>)}</tbody>
      </table>
      {!loading && items.length === 0 ? <p className="p-10 text-center text-sm text-muted-foreground">No hay devoluciones para mostrar.</p> : null}
      {loading ? <p className="p-6 text-center text-xs text-muted-foreground">Cargando devoluciones...</p> : null}
    </div>
    <Pagination page={page} totalPages={totalPages} totalItems={totalItems} currentItems={items.length} cargando={loading} onPageChange={onPageChange} countLabel="devoluciones" />
  </div>;
}

function formatDate(value: string): string {
  const [year, month, day] = value.slice(0, 10).split("-");
  return year && month && day ? `${day}/${month}/${year}` : value;
}
function daysElapsed(value: string): number {
  const [year, month, day] = value.slice(0, 10).split("-").map(Number);
  const start = Date.UTC(year, month - 1, day);
  const now = new Date();
  const today = Date.UTC(now.getFullYear(), now.getMonth(), now.getDate());
  return Math.max(0, Math.floor((today - start) / 86_400_000));
}
