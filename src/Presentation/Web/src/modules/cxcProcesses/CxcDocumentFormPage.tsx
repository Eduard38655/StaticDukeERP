import { useEffect, useMemo, useRef, useState } from "react";
import { Link, Navigate, useNavigate, useParams } from "react-router-dom";
import { FiArrowLeft, FiCheck, FiPlus, FiTrash2 } from "react-icons/fi";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { isCxcSlug } from "@/modules/security/routes/cxc";
import { isRequestCanceled, message } from "@/Views/facturas/components/facturacionShared";
import {
  createCxcDocument, getCxcPendingInvoices, getCxcProcessCatalogs, previewCxcDocument,
  type CxcPendingInvoice, type CxcPreview, type CxcProcessCatalogs,
} from "./cxcProcessesApi";
import {
  applicationError, cxcKinds, distribute, formatDate, money, paymentTotal, round2, type CollectionLineDraft,
} from "./cxcProcessLogic";
import { AccountingEditor, Alert, CustomerPicker, Field, MoneyInput, Panel, TotalRow, buttonClass, inputClass, primaryClass } from "./CxcShared";
import {
  buildCommand, emptyApplication, initialState, n, toDraft, usesInvoices, usesPayment,
  type AccountingDraft, type ApplicationDraft, type FormState, type LineDraft,
} from "./cxcForm";

export default function CxcDocumentFormPage() {
  const { slug = "" } = useParams<{ slug: string }>();
  const navigate = useNavigate();
  const [state, setState] = useState<FormState>(initialState);
  const [catalogs, setCatalogs] = useState<CxcProcessCatalogs | null>(null);
  const [invoices, setInvoices] = useState<CxcPendingInvoice[]>([]);
  const [loadingInvoices, setLoadingInvoices] = useState(false);
  const [preview, setPreview] = useState<CxcPreview | null>(null);
  const [accounting, setAccounting] = useState<AccountingDraft[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const submitting = useRef(false);

  useEffect(() => {
    const controller = new AbortController();
    getCxcProcessCatalogs(controller.signal).then(setCatalogs)
      .catch((reason: unknown) => { if (!isRequestCanceled(reason)) setError(message(reason, "No se pudieron cargar los catálogos.")); });
    return () => controller.abort();
  }, []);

  const valid = isCxcSlug(slug);
  useEffect(() => {
    if (!valid || !usesInvoices(slug) || !state.customerId) { setInvoices([]); return; }
    const controller = new AbortController();
    setLoadingInvoices(true);
    getCxcPendingInvoices(Number(state.customerId), slug === "notas-debito-credito" ? null : Number(state.currency), controller.signal)
      .then((result) => { setInvoices(result); setState((current) => ({ ...current, applications: {} })); })
      .catch((reason: unknown) => { if (!isRequestCanceled(reason)) setError(message(reason, "No se pudieron cargar las facturas pendientes.")); })
      .finally(() => { if (!controller.signal.aborted) setLoadingInvoices(false); });
    return () => controller.abort();
  }, [slug, valid, state.customerId, state.currency]);

  const update = (patch: Partial<FormState>) => { setState((current) => ({ ...current, ...patch })); setPreview(null); };
  const updateApplication = (number: string, patch: Partial<ApplicationDraft>) => update({
    applications: { ...state.applications, [number]: { ...(state.applications[number] ?? emptyApplication), ...patch } },
  });

  const lineErrors = useMemo(() => {
    const errors: Record<string, string | undefined> = {};
    if (!valid) return errors;
    for (const invoice of invoices) {
      const draft = state.applications[invoice.number];
      if (!draft || !draft.amount) continue;
      const line: CollectionLineDraft = { invoiceNumber: invoice.number, amount: n(draft.amount), discount: n(draft.discount),
        charge: n(draft.charge), isrRetention: n(draft.isr), itbisRetention: n(draft.itbis) };
      const limit = slug === "cheques-futuros" ? round2(invoice.balance - invoice.futureCheck)
        : slug === "notas-debito-credito" && state.noteType === "1" ? Number.MAX_SAFE_INTEGER : invoice.balance;
      errors[invoice.number] = applicationError(line, limit);
    }
    return errors;
  }, [invoices, state.applications, slug, valid, state.noteType]);

  if (!valid) return <Navigate to="/cuentas-x-cobrar" replace />;
  const info = cxcKinds[slug];
  const hasLineErrors = Object.values(lineErrors).some(Boolean);

  const review = async () => {
    setError(null);
    if (hasLineErrors) { setError("Corrija los montos aplicados antes de continuar."); return; }
    setBusy(true);
    try {
      const result = await previewCxcDocument(slug, buildCommand(slug, state, null));
      setPreview(result);
      setAccounting(toDraft(result.accounting));
    } catch (reason) {
      setError(message(reason, "No se pudo calcular el documento."));
    } finally { setBusy(false); }
  };

  const save = async () => {
    if (submitting.current || !preview) return;
    submitting.current = true; setBusy(true); setError(null);
    try {
      const result = await createCxcDocument(slug, buildCommand(slug, state, info.accounting ? accounting ?? [] : null));
      navigate(`/cuentas-x-cobrar/${slug}/${encodeURIComponent(result.number)}`, { state: { created: true, ncf: result.ncf } });
    } catch (reason) {
      setError(message(reason, "No se pudo grabar el documento. Sus datos se conservaron."));
    } finally { submitting.current = false; setBusy(false); }
  };

  const bankOptions = (catalogs?.banks ?? []).map((bank) => ({ value: bank.code, text: bank.description }));
  const sellerOptions = [{ value: "", text: "Vendedor del cliente" }, ...(catalogs?.sellers ?? []).map((seller) => ({ value: seller.code, text: seller.description }))];
  const currencyOptions = (catalogs?.currencies ?? [{ code: "1", description: "RD$" }]).map((currency) => ({ value: currency.code, text: currency.description }));
  const appliedSum = round2(Object.values(state.applications).reduce((sum, draft) => sum + n(draft.amount), 0));

  return <section className="mx-auto flex max-w-6xl flex-col gap-4 p-3 pb-28 sm:p-5">
    <PageHeader id="cxc-nuevo" context="Cuentas por cobrar" title={`Nuevo: ${info.singular}`} description={info.description}
      action={<Link className={buttonClass} to={`/cuentas-x-cobrar/${slug}`}><FiArrowLeft />Volver</Link>} />
    {error ? <Alert>{error}</Alert> : null}

    <Panel title="Datos generales">
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <Field label="Fecha"><input type="date" className={inputClass} value={state.date} onChange={(event) => update({ date: event.target.value })} /></Field>
        {slug !== "otros-ingresos" ? <div className="sm:col-span-2"><CustomerPicker value={state.customerId}
          onChange={(customerId, customerName) => update({ customerId, customerName })} /></div>
          : <Field label="Recibido de" wide><input className={inputClass} maxLength={100} value={state.receivedFrom} onChange={(event) => update({ receivedFrom: event.target.value })} /></Field>}
        {slug !== "otros-ingresos" && slug !== "cobros-adelantado"
          ? <SearchableSelect label="Vendedor" placeholder="Vendedor" value={state.sellerId} options={sellerOptions} onChange={(sellerId) => update({ sellerId })} /> : null}
        <Field label="Referencia"><input className={inputClass} maxLength={slug === "notas-debito-credito" ? 20 : slug === "registros-facturas" || slug === "cheques-futuros" ? 15 : 10}
          value={state.reference} onChange={(event) => update({ reference: event.target.value })} /></Field>
        {slug !== "notas-debito-credito" ? <SearchableSelect label="Moneda" placeholder="Moneda" value={state.currency} options={currencyOptions}
          onChange={(currency) => update({ currency, rate: currency === "1" ? "1" : state.rate })} /> : null}
        {state.currency !== "1" && slug !== "notas-debito-credito" ? <Field label="Tasa"><MoneyInput label="Tasa" value={state.rate} onChange={(rate) => update({ rate })} /></Field> : null}
        {slug === "registros-facturas" ? <>
          <Field label="Vence" hint="Vacío: fecha + días de la condición del cliente"><input type="date" className={inputClass} value={state.dueDate} onChange={(event) => update({ dueDate: event.target.value })} /></Field>
          <SearchableSelect label="Tipo de NCF" placeholder="Sin NCF" value={state.ncfType}
            options={[{ value: "", text: "Sin NCF" }, ...(catalogs?.invoiceNcfTypes ?? []).map((type) => ({ value: type.code, text: `${type.code} · ${type.description}` }))]}
            onChange={(ncfType) => update({ ncfType })} />
        </> : null}
        {slug === "notas-debito-credito" ? <>
          <SearchableSelect label="Tipo de nota" placeholder="Tipo" value={state.noteType}
            options={[{ value: "2", text: "Nota de crédito (rebaja)" }, { value: "1", text: "Nota de débito (aumenta)" }]} onChange={(noteType) => update({ noteType })} />
          <label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" className="size-5" checked={state.affectsItbis} onChange={(event) => update({ affectsItbis: event.target.checked })} />Afecta ITBIS (proporcional a la factura)</label>
          <label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" className="size-5" checked={state.generateNcf} onChange={(event) => update({ generateNcf: event.target.checked })} />Generar NCF (33/34 o 03/04 según la factura)</label>
        </> : null}
        {slug === "otros-ingresos" ? <SearchableSelect label="Tipo de ingreso" placeholder="Tipo" value={state.typeId}
          options={(catalogs?.incomeTypes ?? []).map((type) => ({ value: type.code, text: type.description }))} onChange={(typeId) => update({ typeId })} /> : null}
        {slug === "cheques-futuros" ? <>
          <Field label="Depositar el"><input type="date" className={inputClass} value={state.depositDate} onChange={(event) => update({ depositDate: event.target.value })} /></Field>
          <SearchableSelect label="Banco del cheque" placeholder="Banco" value={state.bankId} options={bankOptions} onChange={(bankId) => update({ bankId })} />
          <Field label="Número de cheque"><input inputMode="numeric" className={inputClass} value={state.checkNumber} onChange={(event) => update({ checkNumber: event.target.value.replace(/\D/g, "") })} /></Field>
        </> : null}
        {slug === "cheques-devueltos" ? <>
          <SearchableSelect label="Cuenta donde se depositó" placeholder="Cuenta bancaria" value={state.accountId}
            options={(catalogs?.bankAccounts ?? []).map((account) => ({ value: String(account.code), text: `${account.number} · ${account.bankName}` }))}
            onChange={(accountId) => update({ accountId })} />
          <SearchableSelect label="Banco emisor" placeholder="Banco" value={state.bankId} options={bankOptions} onChange={(bankId) => update({ bankId })} />
          <Field label="Número de cheque"><input inputMode="numeric" className={inputClass} maxLength={15} value={state.checkNumber} onChange={(event) => update({ checkNumber: event.target.value.replace(/D/g, "") })} /></Field>
          <Field label="Monto del cheque"><MoneyInput label="Monto del cheque" value={state.checkAmount} onChange={(checkAmount) => update({ checkAmount })} /></Field>
          <Field label="Cargo"><MoneyInput label="Cargo" value={state.charge} onChange={(charge) => update({ charge })} /></Field>
        </> : null}
        {slug !== "recibos-ingresos" && slug !== "cheques-futuros"
          ? <Field label="Concepto" wide><input className={inputClass} maxLength={slug === "otros-ingresos" || slug === "cobros-adelantado" ? 200 : 100}
            value={state.concept} onChange={(event) => update({ concept: event.target.value })} /></Field> : null}
        {slug === "recibos-ingresos" ? <>
          <Field label="Nota del pago" hint="Vacío: se describen las formas de pago" wide><input className={inputClass} maxLength={100} value={state.note} onChange={(event) => update({ note: event.target.value })} /></Field>
          <Field label="Comentario" wide><input className={inputClass} maxLength={150} value={state.comment} onChange={(event) => update({ comment: event.target.value })} /></Field>
        </> : null}
      </div>
    </Panel>

    {usesInvoices(slug) ? <Panel title="Facturas pendientes del cliente" action={invoices.length > 0 && slug !== "notas-debito-credito"
      ? <span className="text-sm tabular-nums">Aplicado {money.format(appliedSum)}</span> : null}>
      {!state.customerId ? <p className="text-sm text-muted-foreground">Seleccione un cliente para ver sus facturas con balance.</p> : null}
      {loadingInvoices ? <p className="text-sm text-muted-foreground">Cargando facturas…</p> : null}
      {state.customerId && !loadingInvoices && invoices.length === 0 ? <p className="text-sm text-muted-foreground">El cliente no tiene facturas pendientes en esta moneda.</p> : null}
      <ul className="flex flex-col gap-2">{invoices.map((invoice) => {
        const draft = state.applications[invoice.number] ?? emptyApplication;
        const limit = slug === "cheques-futuros" ? round2(invoice.balance - invoice.futureCheck) : invoice.balance;
        const selectedOther = slug === "notas-debito-credito" && Object.entries(state.applications).some(([number, value]) => number !== invoice.number && n(value.amount) > 0);
        return <li key={invoice.number} className="rounded-xl border border-border p-3">
          <div className="flex flex-wrap items-center justify-between gap-2 text-sm">
            <span><strong className="font-mono">{invoice.number}</strong> · {formatDate(invoice.date)}{invoice.ncf ? ` · ${invoice.ncf}` : ""}</span>
            <span className="tabular-nums">Total {money.format(invoice.total)} · <strong>Balance {money.format(invoice.balance)}</strong>{invoice.futureCheck ? ` · CK futuro ${money.format(invoice.futureCheck)}` : ""}</span>
          </div>
          <div className="mt-2 grid grid-cols-2 gap-2 sm:grid-cols-6">
            <Field label={slug === "notas-debito-credito" ? "Monto de la nota" : "Monto aplicado"}><MoneyInput label={`Monto ${invoice.number}`} value={draft.amount}
              disabled={selectedOther} onChange={(amount) => updateApplication(invoice.number, { amount })} /></Field>
            {slug === "recibos-ingresos" ? <>
              <Field label="Descuento"><MoneyInput label={`Descuento ${invoice.number}`} value={draft.discount} onChange={(discount) => updateApplication(invoice.number, { discount })} /></Field>
              <Field label="Cargo"><MoneyInput label={`Cargo ${invoice.number}`} value={draft.charge} onChange={(charge) => updateApplication(invoice.number, { charge })} /></Field>
              <Field label="Ret. ISR"><MoneyInput label={`Retención ISR ${invoice.number}`} value={draft.isr} onChange={(isr) => updateApplication(invoice.number, { isr })} /></Field>
              <Field label="Ret. ITBIS"><MoneyInput label={`Retención ITBIS ${invoice.number}`} value={draft.itbis} onChange={(itbis) => updateApplication(invoice.number, { itbis })} /></Field>
            </> : null}
            <div className="flex items-end"><button type="button" className={buttonClass} disabled={selectedOther || limit <= 0}
              onClick={() => updateApplication(invoice.number, { amount: limit.toFixed(2) })}>Saldar</button></div>
          </div>
          {lineErrors[invoice.number] ? <p className="mt-1 text-xs text-red-700">{lineErrors[invoice.number]}</p> : null}
        </li>;
      })}</ul>
    </Panel> : null}

    {slug === "registros-facturas" ? <Panel title="Conceptos" action={<button type="button" className={buttonClass}
      onClick={() => update({ lines: [...state.lines, { description: "", quantity: "1", price: "", discount: "", taxable: true }] })}><FiPlus />Agregar</button>}>
      <ul className="flex flex-col gap-2">{state.lines.map((line, index) => {
        const set = (patch: Partial<LineDraft>) => update({ lines: state.lines.map((item, position) => (position === index ? { ...item, ...patch } : item)) });
        return <li key={index} className="grid grid-cols-2 gap-2 rounded-xl border border-border p-3 sm:grid-cols-[3fr_1fr_1fr_1fr_auto_auto]">
          <input aria-label={`Descripción ${index + 1}`} className={`${inputClass} col-span-2 sm:col-span-1`} placeholder="Descripción del servicio" value={line.description} onChange={(event) => set({ description: event.target.value })} />
          <MoneyInput label={`Cantidad ${index + 1}`} value={line.quantity} onChange={(quantity) => set({ quantity })} />
          <MoneyInput label={`Precio ${index + 1}`} value={line.price} onChange={(price) => set({ price })} />
          <MoneyInput label={`Descuento ${index + 1}`} value={line.discount} onChange={(discount) => set({ discount })} />
          <label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" className="size-5" checked={line.taxable} onChange={(event) => set({ taxable: event.target.checked })} />ITBIS</label>
          <button type="button" className={buttonClass} aria-label={`Quitar concepto ${index + 1}`} disabled={state.lines.length === 1}
            onClick={() => update({ lines: state.lines.filter((_, position) => position !== index) })}><FiTrash2 /></button>
        </li>;
      })}</ul>
    </Panel> : null}

    {usesPayment(slug) ? <Panel title="Formas de pago" action={<span className="text-sm tabular-nums">Total {money.format(paymentTotal({ cash: n(state.cash), check: n(state.check), card: n(state.card), transfer: n(state.transfer) }))}</span>}>
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <Field label="Efectivo"><MoneyInput label="Efectivo" value={state.cash} onChange={(cash) => update({ cash })} /></Field>
        <Field label="Cheque"><MoneyInput label="Cheque" value={state.check} onChange={(check) => update({ check })} /></Field>
        <Field label="Tarjeta"><MoneyInput label="Tarjeta" value={state.card} onChange={(card) => update({ card })} /></Field>
        <Field label="Transferencia"><MoneyInput label="Transferencia" value={state.transfer} onChange={(transfer) => update({ transfer })} /></Field>
        {slug === "recibos-ingresos" && n(state.check) > 0 ? <>
          <Field label="Número de cheque"><input inputMode="numeric" className={inputClass} value={state.checkNumber} onChange={(event) => update({ checkNumber: event.target.value.replace(/\D/g, "") })} /></Field>
          <Field label="Banco"><input className={inputClass} maxLength={50} value={state.bankName} onChange={(event) => update({ bankName: event.target.value })} /></Field>
        </> : null}
      </div>
      {slug === "recibos-ingresos" && invoices.length > 0 ? <button type="button" className={`${buttonClass} mt-3`}
        onClick={() => update({ applications: Object.fromEntries(Object.entries(distribute(paymentTotal({ cash: n(state.cash), check: n(state.check), card: n(state.card), transfer: n(state.transfer) }), invoices))
          .map(([number, amount]) => [number, { ...emptyApplication, amount: amount.toFixed(2) }])) })}>Distribuir el pago a las facturas más antiguas</button> : null}
    </Panel> : null}

    {preview ? <Panel title="Revisión (calculada por el servidor)">
      <div className="grid gap-4 lg:grid-cols-2">
        <div>
          {preview.subtotal !== preview.total ? <TotalRow label={slug === "recibos-ingresos" ? "Aplicado a facturas" : "Subtotal"} value={preview.subtotal} /> : null}
          {preview.discount ? <TotalRow label="Descuento" value={preview.discount} /> : null}
          {preview.charge ? <TotalRow label="Cargo" value={preview.charge} /> : null}
          {preview.taxed ? <TotalRow label="Gravado" value={preview.taxed} /> : null}
          {preview.exempt ? <TotalRow label="Exento" value={preview.exempt} /> : null}
          {preview.itbis ? <TotalRow label="ITBIS" value={preview.itbis} /> : null}
          {preview.isrRetention ? <TotalRow label="Retención ISR" value={preview.isrRetention} /> : null}
          {preview.itbisRetention ? <TotalRow label="Retención ITBIS" value={preview.itbisRetention} /> : null}
          <TotalRow label={slug === "recibos-ingresos" ? "Total cobrado" : "Total"} value={preview.total} strong />
          {preview.warnings.map((warning) => <p key={warning} className="mt-2 text-xs text-amber-800">{warning}</p>)}
        </div>
        {info.accounting && accounting ? <div><h3 className="mb-2 text-sm font-semibold">Codificación contable</h3>
          <AccountingEditor lines={accounting} onChange={setAccounting} total={preview.total} type={preview.accountingType} disabled={busy} /></div> : null}
      </div>
    </Panel> : null}

    <div className="sticky bottom-0 z-10 flex flex-wrap justify-end gap-2 rounded-2xl border border-border bg-card/95 p-3 shadow-lg backdrop-blur">
      {!preview ? <button type="button" className={primaryClass} disabled={busy} onClick={() => void review()}>{busy ? "Calculando…" : "Revisar"}</button>
        : <>
          <button type="button" className={buttonClass} disabled={busy} onClick={() => setPreview(null)}>Editar</button>
          <button type="button" className={primaryClass} disabled={busy} onClick={() => void save()}><FiCheck />{busy ? "Grabando…" : `Grabar ${money.format(preview.total)}`}</button>
        </>}
    </div>
  </section>;
}
