import { InvoiceCancelAction } from "@/modules/inventoryProcesses/InvoiceCancelAction";
import { InvoiceModifyAction } from "@/modules/facturacion/InvoiceModifyAction";
import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useRef, useState } from "react";
import { FiAlertTriangle, FiArrowLeft, FiPrinter } from "react-icons/fi";
import { useLocation, useNavigate, useParams } from "react-router-dom";
import { getInvoice, getInvoiceForPrint, type InvoicePrint } from "@/modules/invoices/invoiceApi";
import { useAccess } from "@/modules/security/useAccess";
import { formatInvoiceDate as formatDate } from "@/modules/invoices/invoiceFormatting";
import { isElectronicNcf, legacyHeaderVisibility, ncfTypeDescription } from "@/modules/invoices/invoiceLegacyPrint";

const money = new Intl.NumberFormat("es-DO", { style: "currency", currency: "DOP" });
const quantity = new Intl.NumberFormat("es-DO", { maximumFractionDigits: 2 });

export default function InvoicePrintView() {
  const { numfac } = useParams<{ numfac: string }>();
  const location = useLocation();
  const navigate = useNavigate();
  const autoPrintStarted = useRef<string | null>(null);
  const [invoice, setInvoice] = useState<InvoicePrint | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [loadedKey, setLoadedKey] = useState<string | null>(null);
  const canPrint = useAccess(100, "print");
  const printable = Boolean(invoice?.company?.name.trim() && invoice.company.taxId.trim());
  const printMode = location.pathname.endsWith("/imprimir");
  const requestKey = `${printMode ? "print" : "consult"}:${numfac}`;
  const isCurrent = loadedKey === requestKey && invoice?.number.trim() === numfac?.trim();

  useEffect(() => {
    if (!numfac) {
      setError("Falta el número de factura.");
      setLoading(false);
      return;
    }
    const controller = new AbortController();
    setLoading(true);
    setError(null);
    const load = printMode ? getInvoiceForPrint : getInvoice;
    load(numfac, controller.signal)
      .then((response) => { if (!controller.signal.aborted) { setInvoice(response); setLoadedKey(requestKey); } })
      .catch((reason: unknown) => { if (!controller.signal.aborted) setError(message(reason, "No se pudo recuperar la factura.")); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [numfac, printMode, requestKey]);

  useEffect(() => {
    const shouldAutoPrint = (location.state as { autoPrint?: boolean } | null)?.autoPrint === true;
    if (!invoice || !isCurrent || !printMode || !printable || !canPrint || !shouldAutoPrint || autoPrintStarted.current === invoice.number) return;

    autoPrintStarted.current = invoice.number;
    const printTimer = window.setTimeout(() => {
      window.print();
      navigate(location.pathname, { replace: true, state: null });
    }, 0);
    return () => window.clearTimeout(printTimer);
  }, [invoice, isCurrent, printMode, printable, canPrint, location.pathname, location.state, navigate]);

  return (
    <section className="mx-auto flex max-w-3xl flex-col gap-4 print:max-w-none print:gap-0">
      <div className="flex items-center justify-between gap-3 print:hidden">
        <button
          type="button"
          onClick={() => navigate(-1)}
          className="inline-flex items-center gap-2 rounded-xl border border-border bg-card px-3 py-2 text-sm font-medium text-foreground hover:bg-muted"
        >
          <FiArrowLeft /> Volver
        </button>
        {invoice && isCurrent ? (
          <Access capability="print"><button
            type="button"
            disabled={!printable}
            onClick={() => {
              if (printMode) window.print();
              else navigate(`/inventario/factura/${encodeURIComponent(invoice.number)}/imprimir`, { state: { autoPrint: true } });
            }}
            className="inline-flex items-center gap-2 rounded-xl bg-primary px-4 py-2 text-sm font-semibold text-primary-foreground shadow-sm hover:opacity-90 disabled:opacity-50"
          >
            <FiPrinter /> Imprimir
          </button></Access>
        ) : null}
        {invoice && isCurrent && !printMode ? <InvoiceModifyAction number={invoice.number} isWorkshop={invoice.isWorkshop} /> : null}
        {invoice && isCurrent ? <InvoiceCancelAction number={invoice.number} /> : null}
      </div>

      {loading ? <p className="rounded-2xl border border-border bg-card p-6 text-center text-sm text-muted-foreground print:hidden">Cargando factura...</p> : null}
      {error ? (
        <p className="flex items-center gap-2 rounded-xl border border-red-100 bg-red-50 px-4 py-3 text-sm text-destructive print:hidden" role="alert">
          <FiAlertTriangle className="shrink-0" /> {error}
        </p>
      ) : null}

      {invoice && isCurrent && !printable ? <p role="alert" className="rounded-xl border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900 print:hidden">No se pudo determinar un único emisor con nombre y RNC. Revisa los datos de empresa antes de imprimir.</p> : null}
      {invoice && isCurrent ? (
        <article className="rounded-2xl border border-border bg-card p-6 shadow-sm print:rounded-none print:border-0 print:p-0 print:shadow-none">
          <header className="flex flex-col gap-4 border-b border-border pb-4 sm:flex-row sm:items-start sm:justify-between">
            <div>
              <p className="text-base font-bold">{invoice.company?.name}</p>
              <p className="text-xs text-muted-foreground">{invoice.company?.taxId ? `RNC ${invoice.company.taxId}` : ""}</p>
              <p className="text-xs text-muted-foreground">{invoice.company?.address}</p>
              <p className="text-xs text-muted-foreground">{invoice.company?.phone}</p>
            </div>
            <div className="rounded-xl border border-border px-4 py-2.5 text-right">
              <p className="text-sm font-semibold uppercase tracking-wide">
                Factura {invoice.invoiceKind === 1 ? "a crédito" : "de contado"}
              </p>
              <p className="font-mono text-lg font-bold">{invoice.number.trim()}</p>
              <p className="mt-1 text-xs text-muted-foreground">{invoice.ncf ? ncfTypeDescription(invoice.ncf) || "NCF" : "Sin comprobante fiscal"}</p>
              {invoice.ncf ? <p className="font-mono text-sm font-semibold">{isElectronicNcf(invoice.ncf) ? "e-NCF: " : ""}{invoice.ncf}</p> : null}
              {invoice.ncfDueDate && legacyHeaderVisibility(invoice.ncf, invoice.legacy?.exchangeRate ?? 1).ncfDueDate ? (
                <p className="text-[11px] text-muted-foreground">Válido hasta {formatDate(invoice.ncfDueDate)}</p>
              ) : null}
              <p className="mt-1 text-xs text-muted-foreground">Fecha emisión: {formatDate(invoice.date)}{invoice.legacy?.time ? ` ${invoice.legacy.time}` : ""}</p>
              {invoice.legacy?.dueDate && invoice.invoiceKind === 1 ? <p className="text-xs text-muted-foreground">Vence: {formatDate(invoice.legacy.dueDate)}</p> : null}
              {invoice.legacy?.orderReference ? <p className="text-xs text-muted-foreground">Orden No.: {invoice.legacy.orderReference}</p> : null}
              {invoice.legacy && legacyHeaderVisibility(invoice.ncf, invoice.legacy.exchangeRate).currency ? <p className="text-xs text-muted-foreground">Moneda: {invoice.legacy.currencyName || invoice.legacy.currencyAbbreviation}{legacyHeaderVisibility(invoice.ncf, invoice.legacy.exchangeRate).exchangeRate ? ` · Tasa ${invoice.legacy.exchangeRate}` : ""}</p> : null}
              {invoice.legacy?.cancelled ? <p className="mt-1 text-sm font-bold text-destructive">CANCELADO</p> : null}
            </div>
          </header>

          <section className="grid gap-4 border-b border-border py-4 sm:grid-cols-2">
            <div>
              <p className="text-[10px] font-bold uppercase tracking-wide text-muted-foreground">Cliente</p>
              <p className="font-medium">{invoice.clientName}</p>
              <p className="text-sm text-muted-foreground">{invoice.clientTaxId || "Sin RNC/Cédula"}</p>
              {invoice.clientAddress ? <p className="text-sm text-muted-foreground">{invoice.clientAddress}</p> : null}
              {invoice.legacy?.clientPhone ? <p className="text-sm text-muted-foreground">Tel.: {invoice.legacy.clientPhone}</p> : null}
              <p className="mt-2 text-sm text-muted-foreground">Vendedor: {invoice.salespersonName}</p>
            </div>
            {invoice.isWorkshop ? <div>
              <p className="text-[10px] font-bold uppercase tracking-wide text-muted-foreground">Vehículo</p>
              <p className="font-mono font-medium">{invoice.plate}</p>
              <p className="text-sm text-muted-foreground">{invoice.vehicleDescription}</p>
              <p className="text-sm text-muted-foreground">Km próximo cambio: {quantity.format(invoice.mileage)}</p>
              {invoice.nextChangeDate ? (
                <p className="text-sm text-muted-foreground">Próximo cambio: {formatDate(invoice.nextChangeDate)}</p>
              ) : null}
            </div> : null}
          </section>

          <table className="w-full text-left text-sm">
            <thead className="border-b border-border text-xs uppercase text-muted-foreground">
              <tr>
                <th className="py-2 text-right">Cantidad</th>
                <th className="py-2">Descripción</th>
                <th className="py-2">Código</th>
                <th className="py-2">Unidad</th>
                <th className="py-2 text-right">Precio</th>
                <th className="py-2 text-right">Desc. %</th>
                <th className="py-2 text-right">ITBIS</th>
                <th className="py-2 text-right">Importe</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {invoice.lines.map((line, index) => (
                <tr key={`${line.description}-${index}`}>
                  <td className="py-2 text-right tabular-nums">{quantity.format(line.quantity)}</td>
                  <td className="py-2">{line.description}</td>
                  <td className="py-2 tabular-nums">{line.productCode ?? ""}</td>
                  <td className="py-2">{line.unit}</td>
                  <td className="py-2 text-right tabular-nums">{money.format(line.unitPrice)}</td>
                  <td className="py-2 text-right tabular-nums">{line.discountPercent > 0 ? `${quantity.format(line.discountPercent)}%` : "—"}</td>
                  <td className="py-2 text-right tabular-nums">{money.format(line.tax)}</td>
                  <td className="py-2 text-right font-medium tabular-nums">{money.format(line.amount)}</td>
                </tr>
              ))}
            </tbody>
          </table>

          <section className="mt-4 grid gap-4 sm:grid-cols-2">
            <div className="text-sm text-muted-foreground">
              {invoice.comment ? (
                <>
                  <p className="text-[10px] font-bold uppercase tracking-wide">Observaciones</p>
                  <p>{invoice.comment}</p>
                </>
              ) : null}
              <p className="mt-3 text-[10px] font-bold uppercase tracking-wide">Forma de pago</p>
              <ul className="mt-1 space-y-0.5">
                {invoice.cashAmount > 0 ? <li>Efectivo: {money.format(invoice.cashAmount)}</li> : null}
                {invoice.cardAmount > 0 ? <li>Tarjeta: {money.format(invoice.cardAmount)}</li> : null}
                {invoice.checkAmount > 0 ? <li>Cheque: {money.format(invoice.checkAmount)}</li> : null}
                {invoice.invoiceKind === 1 ? <li>Crédito</li> : null}
              </ul>
            </div>
            <div className="rounded-xl border border-border p-3 text-sm">
              <TotalRow label="Subtotal" value={invoice.subtotal} />
              {invoice.legacy ? <TotalRow label="Subtotal gravado" value={invoice.legacy.taxed} /> : null}
              {invoice.legacy ? <TotalRow label="Exento" value={invoice.legacy.exempt} /> : null}
              <TotalRow label="Descuento" value={-invoice.discount} />
              <TotalRow label="ITBIS" value={invoice.tax} />
              <div className="mt-2 flex items-center justify-between border-t border-border pt-2">
                <span className="font-semibold">Total</span>
                <strong className="text-lg">{money.format(invoice.total)}</strong>
              </div>
            </div>
          </section>
          {invoice.legacy?.securityCode ? (
            <p className="mt-4 text-xs text-muted-foreground">Código de seguridad: <span className="font-mono">{invoice.legacy.securityCode}</span>{invoice.legacy.signedAt ? ` · Fecha de firma: ${formatDate(invoice.legacy.signedAt)} ${new Date(invoice.legacy.signedAt).toLocaleTimeString("es-DO")}` : ""}</p>
          ) : null}
          {invoice.legacy ? (
            <div className="mt-10 grid grid-cols-2 gap-8 text-center text-xs">
              <p className="border-t border-border pt-1">Facturado por{invoice.legacy.userName ? `: ${invoice.legacy.userName}` : ""}</p>
              <p className="border-t border-border pt-1">Cliente</p>
            </div>
          ) : null}
        </article>
      ) : null}
    </section>
  );
}

function TotalRow({ label, value }: { label: string; value: number }) {
  return (
    <div className="flex justify-between text-muted-foreground">
      <span>{label}</span>
      <span className="tabular-nums text-foreground">{money.format(value)}</span>
    </div>
  );
}

function message(error: unknown, fallback: string): string {
  return error instanceof Error ? error.message : fallback;
}
