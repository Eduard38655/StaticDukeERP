import { useCallback, useEffect, useRef, useState } from "react";
import { Link, Navigate, useLocation, useNavigate, useParams } from "react-router-dom";
import { FiArrowLeft, FiPrinter, FiXCircle } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { Access } from "@/modules/security/PermissionAccess";
import { cxcProcessCodes, isCxcSlug, type CxcSlug } from "@/modules/security/routes/cxc";
import { isRequestCanceled, message } from "@/Views/facturas/components/facturacionShared";
import { cancelCxcDocument, getCxcDocument, type CxcDocumentDetail } from "./cxcProcessesApi";
import { amountInWords, cxcKinds, formatDate, money, today } from "./cxcProcessLogic";
import { Alert, Field, buttonClass, inputClass, primaryClass } from "./CxcShared";

/** Detalle, impresión y anulación de un documento CxC (formatos CXCREP* del legacy). */
export default function CxcDocumentPage({ print = false }: { print?: boolean }) {
  const { slug = "", number = "" } = useParams<{ slug: string; number: string }>();
  const location = useLocation();
  const navigate = useNavigate();
  const created = (location.state as { created?: boolean; ncf?: string } | null)?.created ?? false;
  const [document, setDocument] = useState<CxcDocumentDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [cancelOpen, setCancelOpen] = useState(false);
  const [cancelDate, setCancelDate] = useState(today());
  const [reason, setReason] = useState("");
  const [cancelError, setCancelError] = useState<string | null>(null);
  const [cancelling, setCancelling] = useState(false);
  const [notice, setNotice] = useState<string | null>(created ? "Documento grabado correctamente." : null);
  const printed = useRef(false);
  const valid = isCxcSlug(slug);

  const load = useCallback((signal?: AbortSignal) => {
    if (!valid) return;
    setLoading(true); setError(null);
    getCxcDocument(slug, number, signal).then(setDocument)
      .catch((reason: unknown) => { if (!isRequestCanceled(reason)) setError(message(reason, "No se pudo recuperar el documento.")); })
      .finally(() => { if (!signal?.aborted) setLoading(false); });
  }, [slug, number, valid]);

  useEffect(() => {
    const controller = new AbortController();
    load(controller.signal);
    return () => controller.abort();
  }, [load]);

  useEffect(() => {
    if (!print || !document || printed.current) return;
    printed.current = true;
    const timer = window.setTimeout(() => window.print(), 150);
    return () => window.clearTimeout(timer);
  }, [print, document]);

  if (!valid) return <Navigate to="/cuentas-x-cobrar" replace />;
  const info = cxcKinds[slug];

  const confirmCancel = async () => {
    if (cancelling) return;
    if (!reason.trim()) { setCancelError("Indique el motivo de la anulación."); return; }
    setCancelling(true); setCancelError(null);
    try {
      await cancelCxcDocument(slug, number, { date: cancelDate, reason: reason.trim() });
      setCancelOpen(false); setNotice("Documento anulado."); load();
    } catch (reason) {
      setCancelError(message(reason, "No se pudo anular el documento."));
    } finally { setCancelling(false); }
  };

  return <section className="mx-auto flex max-w-4xl flex-col gap-4 p-3 sm:p-5 print:max-w-none print:gap-0 print:p-0">
    <div className="flex flex-wrap items-center justify-between gap-2 print:hidden">
      <button type="button" className={buttonClass} onClick={() => navigate(`/cuentas-x-cobrar/${slug}`)}><FiArrowLeft />{info.title}</button>
      {document ? <div className="flex flex-wrap gap-2">
        {!document.cancelled ? <Access code={cxcProcessCodes[slug].process} capability="cancel">
          <button type="button" className={buttonClass} onClick={() => { setCancelOpen(true); setCancelError(null); }}><FiXCircle />Anular</button>
        </Access> : null}
        <Access capability="print"><button type="button" className={primaryClass} onClick={() => window.print()}><FiPrinter />Imprimir</button></Access>
      </div> : null}
    </div>
    {notice ? <div className="print:hidden"><Alert tone="success">{notice}</Alert></div> : null}
    {loading && !document ? <p className="rounded-2xl border border-border bg-card p-6 text-center text-sm text-muted-foreground print:hidden">Cargando documento…</p> : null}
    {error ? <div className="print:hidden"><Alert>{error} <Link className="underline" to={`/cuentas-x-cobrar/${slug}`}>Volver a la consulta</Link></Alert></div> : null}
    {document ? <PrintedDocument slug={slug} document={document} /> : null}

    <AppDialog title="Anular documento" description={`Se anulará ${number} con el procedimiento legacy; la operación no se puede deshacer.`}
      tone="danger" open={cancelOpen} onClose={() => !cancelling && setCancelOpen(false)} closeDisabled={cancelling}
      footer={<div className="flex justify-end gap-2">
        <button type="button" className={buttonClass} disabled={cancelling} onClick={() => setCancelOpen(false)}>Volver</button>
        <button type="button" className={primaryClass} disabled={cancelling} onClick={() => void confirmCancel()}>{cancelling ? "Anulando…" : "Confirmar anulación"}</button>
      </div>}>
      <div className="grid gap-3">
        <Field label="Fecha de anulación"><input type="date" className={inputClass} value={cancelDate} onChange={(event) => setCancelDate(event.target.value)} /></Field>
        <Field label="Motivo"><input className={inputClass} maxLength={100} value={reason} onChange={(event) => setReason(event.target.value)} /></Field>
        {slug === "cheques-futuros" ? <Alert tone="info">Defecto heredado: el procedimiento de anulación de cheques futuros del legacy falla al registrar la auditoría; si ocurre, verá su mensaje.</Alert> : null}
        {cancelError ? <Alert>{cancelError}</Alert> : null}
      </div>
    </AppDialog>
  </section>;
}

function PrintedDocument({ slug, document: doc }: { slug: CxcSlug; document: CxcDocumentDetail }) {
  const info = cxcKinds[slug];
  const currency = doc.currencyAbbreviation || "RD$";
  const title = slug === "recibos-ingresos" ? "RECIBO DE INGRESO" : slug === "cobros-adelantado" ? "COBRO POR ADELANTADO"
    : slug === "notas-debito-credito" ? doc.typeDescription.toUpperCase() : info.singular.toUpperCase();
  const forms = [["Efectivo", doc.cash], ["Cheque", doc.check], ["Tarjeta", doc.card], ["Transferencia", doc.transfer]] as const;
  return <article className="rounded-2xl border border-border bg-card p-5 shadow-sm sm:p-7 print:rounded-none print:border-0 print:p-0 print:shadow-none">
    {doc.cancelled ? <div className="mb-4 rounded-xl border-2 border-red-400 p-3 text-red-800"><strong className="block text-lg">&lt;&lt; NULO &gt;&gt;</strong>
      <p className="text-sm">{formatDate(doc.cancelDate)} · {doc.cancelReason}</p></div> : null}
    <header className="flex flex-col gap-4 border-b border-border pb-4 sm:flex-row sm:justify-between">
      <div>
        <p className="text-[10px] font-bold uppercase tracking-[.16em] text-primary">Cuentas por cobrar</p>
        <h1 className="mt-1 text-2xl font-bold">{title}</h1>
        <p className="mt-1 text-sm text-muted-foreground">{doc.customerName}{doc.customerId ? ` [${doc.customerId}]` : ""}</p>
        {doc.customerAddress || doc.customerPhone ? <p className="text-sm text-muted-foreground">{doc.customerAddress}{doc.customerPhone ? ` · Tel.: ${doc.customerPhone}` : ""}</p> : null}
        {doc.customerRnc ? <p className="text-sm text-muted-foreground">RNC / Cédula: {doc.customerRnc}</p> : null}
      </div>
      <dl className="grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 rounded-xl border border-border bg-muted/20 px-4 py-3 text-sm">
        <dt className="text-muted-foreground">Número</dt><dd className="font-mono font-bold">{doc.number}</dd>
        <dt className="text-muted-foreground">Fecha</dt><dd>{formatDate(doc.date)}{doc.time ? ` ${doc.time}` : ""}</dd>
        {doc.dueDate ? <><dt className="text-muted-foreground">Vence</dt><dd>{formatDate(doc.dueDate)}</dd></> : null}
        {doc.depositDate ? <><dt className="text-muted-foreground">Depositar</dt><dd>{formatDate(doc.depositDate)}</dd></> : null}
        {doc.reference ? <><dt className="text-muted-foreground">Referencia</dt><dd>{doc.reference}</dd></> : null}
        {doc.ncf ? <><dt className="text-muted-foreground">NCF</dt><dd className="font-mono">{doc.ncf}</dd></> : null}
        {doc.modifiedNcf ? <><dt className="text-muted-foreground">NCF modificado</dt><dd className="font-mono">{doc.modifiedNcf}</dd></> : null}
        <dt className="text-muted-foreground">Estatus</dt><dd>{doc.status}</dd>
      </dl>
    </header>

    {doc.concept || doc.note ? <section className="border-b border-border py-3 text-sm">
      {doc.concept ? <p><span className="text-muted-foreground">{slug === "recibos-ingresos" ? "Forma / nota: " : "Por concepto de: "}</span>{doc.concept}</p> : null}
      {doc.note && slug === "notas-debito-credito" ? <p><span className="text-muted-foreground">Factura afectada: </span>{doc.note}</p> : null}
      {doc.note && slug === "recibos-ingresos" ? <p><span className="text-muted-foreground">Comentario: </span>{doc.note}</p> : null}
      {doc.bankName && slug === "otros-ingresos" ? <p><span className="text-muted-foreground">Tipo: </span>{doc.bankName}</p> : null}
    </section> : null}

    {slug === "cheques-devueltos" || slug === "cheques-futuros" ? <section className="grid gap-1 border-b border-border py-3 text-sm sm:grid-cols-2">
      <p><span className="text-muted-foreground">Cheque: </span>{doc.checkNumber || "—"}</p>
      <p><span className="text-muted-foreground">Banco: </span>{doc.bankName || "—"}</p>
      {doc.accountName ? <p><span className="text-muted-foreground">Cuenta de depósito: </span>{doc.accountName}</p> : null}
      {slug === "cheques-devueltos" ? <p><span className="text-muted-foreground">Cheque {money.format(doc.check)} + cargo {money.format(doc.charge)}</span></p> : null}
    </section> : null}

    {doc.lines.length > 0 ? <div className="overflow-x-auto"><table className="mt-3 w-full min-w-[34rem] text-left text-sm">
      <thead className="border-b border-border text-[10px] uppercase tracking-wide text-muted-foreground">{slug === "registros-facturas"
        ? <tr><th className="py-2">Descripción</th><th className="py-2 text-right">Cant.</th><th className="py-2 text-right">Precio</th><th className="py-2 text-right">Desc.</th><th className="py-2 text-right">ITBIS</th><th className="py-2 text-right">Importe</th></tr>
        : slug === "recibos-ingresos"
          ? <tr><th className="py-2">Factura</th><th className="py-2">Fecha</th><th className="py-2 text-right">Monto</th><th className="py-2 text-right">Desc.</th><th className="py-2 text-right">Cargo</th><th className="py-2 text-right">ISR</th><th className="py-2 text-right">Itbis</th><th className="py-2 text-right">Pago</th><th className="py-2 text-right">Bal. actual</th></tr>
          : <tr><th className="py-2">{slug === "cobros-adelantado" ? "Factura" : "Documento"}</th><th className="py-2">Fecha</th><th className="py-2">{slug === "cobros-adelantado" ? "Aplicación" : slug === "notas-debito-credito" ? "NCF factura" : ""}</th>
            {slug === "notas-debito-credito" ? <th className="py-2 text-right">ITBIS</th> : null}<th className="py-2 text-right">Monto</th></tr>}</thead>
      <tbody className="divide-y divide-border">{doc.lines.map((line, index) => slug === "registros-facturas"
        ? <tr key={index}><td className="py-2">{line.description}</td><td className="py-2 text-right tabular-nums">{line.quantity}</td><td className="py-2 text-right tabular-nums">{money.format(line.price)}</td><td className="py-2 text-right tabular-nums">{money.format(line.discount)}</td><td className="py-2 text-right tabular-nums">{money.format(line.itbis)}</td><td className="py-2 text-right tabular-nums">{money.format(line.amount)}</td></tr>
        : slug === "recibos-ingresos"
          ? <tr key={index}><td className="py-2 font-mono">{line.document}</td><td className="py-2">{formatDate(line.date)}</td><td className="py-2 text-right tabular-nums">{money.format(line.amount)}</td><td className="py-2 text-right tabular-nums">{money.format(line.discount)}</td><td className="py-2 text-right tabular-nums">{money.format(line.charge)}</td><td className="py-2 text-right tabular-nums">{money.format(line.isrRetention)}</td><td className="py-2 text-right tabular-nums">{money.format(line.itbisRetention)}</td><td className="py-2 text-right tabular-nums">{money.format(line.net)}</td><td className="py-2 text-right tabular-nums">{money.format(line.balance)}</td></tr>
          : <tr key={index}><td className="py-2 font-mono">{line.document}</td><td className="py-2">{formatDate(line.date)}</td><td className="py-2">{line.description}</td>
            {slug === "notas-debito-credito" ? <td className="py-2 text-right tabular-nums">{money.format(line.itbis)}</td> : null}<td className="py-2 text-right tabular-nums">{money.format(line.amount)}</td></tr>)}</tbody>
    </table></div> : null}

    <section className="mt-4 grid gap-4 sm:grid-cols-2">
      <div className="text-sm">
        {forms.some(([, value]) => value > 0) && slug !== "cheques-devueltos" && slug !== "cheques-futuros" ? <><p className="text-[10px] font-bold uppercase tracking-wide text-muted-foreground">Forma de cobro</p>
          <ul className="mt-1 space-y-0.5">{forms.filter(([, value]) => value > 0).map(([label, value]) => <li key={label} className="flex justify-between gap-4"><span>{label}</span><span className="tabular-nums">{money.format(value)}</span></li>)}</ul>
          {doc.checkNumber && slug === "recibos-ingresos" ? <p className="mt-1 text-muted-foreground">Cheque {doc.checkNumber} {doc.bankName}</p> : null}</> : null}
        <p className="mt-3 text-xs text-muted-foreground">La suma de: {amountInWords(doc.total)} {currency}</p>
        {doc.rate !== 1 ? <p className="text-xs text-muted-foreground">Tasa: {doc.rate} · {doc.currencyName}</p> : null}
      </div>
      <div className="rounded-xl border border-border p-4 text-sm">
        {doc.taxed || doc.exempt ? <><Row label="Gravado" value={doc.taxed} /><Row label="Exento" value={doc.exempt} /></> : null}
        {doc.itbis ? <Row label="ITBIS" value={doc.itbis} /> : null}
        {doc.discount ? <Row label="Descuento" value={doc.discount} /> : null}
        {doc.isrRetention ? <Row label="Retención ISR" value={doc.isrRetention} /> : null}
        {doc.itbisRetention ? <Row label="Retención ITBIS" value={doc.itbisRetention} /> : null}
        <div className="mt-2 flex justify-between border-t border-border pt-2 text-base font-bold"><span>Total {currency}</span><span className="tabular-nums">{money.format(doc.total)}</span></div>
        {slug === "registros-facturas" || slug === "cheques-devueltos" || slug === "cobros-adelantado" ? <Row label="Balance" value={doc.balance} /> : null}
        {doc.customerBalanceBefore !== null ? <Row label="Balance anterior" value={doc.customerBalanceBefore} /> : null}
        {doc.customerBalanceAfter !== null && slug === "recibos-ingresos" ? <Row label="Balance actual" value={doc.customerBalanceAfter} /> : null}
      </div>
    </section>

    {doc.accountingLines.length > 0 ? <section className="mt-4 text-sm print:break-inside-avoid">
      <p className="text-[10px] font-bold uppercase tracking-wide text-muted-foreground">Asiento {doc.accountingEntry}</p>
      <table className="mt-1 w-full text-left"><tbody className="divide-y divide-border">{doc.accountingLines.map((line) => <tr key={line.order}>
        <td className="py-1 font-mono">{line.account}</td><td className="py-1">{line.description}</td>
        <td className="py-1 text-right tabular-nums">{line.debit ? money.format(line.debit) : ""}</td><td className="py-1 text-right tabular-nums">{line.credit ? money.format(line.credit) : ""}</td>
      </tr>)}</tbody></table>
    </section> : null}

    <footer className="mt-10 grid grid-cols-2 gap-10 text-center text-xs text-muted-foreground">
      <div className="border-t border-slate-400 pt-2">Recibido por{doc.userName ? `: ${doc.userName}` : ""}</div>
      <div className="border-t border-slate-400 pt-2">Firma del cliente</div>
    </footer>
    {slug === "recibos-ingresos" ? <p className="mt-4 text-center text-[11px] text-muted-foreground">Nota: Este recibo no es válido sin la firma y sello del cajero.</p> : null}
  </article>;
}

function Row({ label, value }: { label: string; value: number }) {
  return <div className="flex justify-between py-0.5 text-muted-foreground"><span>{label}</span><span className="tabular-nums text-foreground">{money.format(value)}</span></div>;
}
