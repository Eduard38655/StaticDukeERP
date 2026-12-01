import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useRef, useState } from "react";
import { FiAlertTriangle, FiArrowLeft, FiPrinter } from "react-icons/fi";
import { useLocation, useNavigate, useParams } from "react-router-dom";
import { getQuoteForPrint, type Quote } from "@/modules/quotes/quoteApi";

// TODO: reemplazar por los datos fiscales reales de la empresa (idealmente leídos de
// invdbfconfiguracion), igual que en InvoicePrintView.
const COMPANY = {
  name: "Nombre de la empresa (configurar)",
  taxId: "RNC 000-00000-0",
  address: "Dirección de la empresa",
  phone: "Teléfono de la empresa",
};

const money = new Intl.NumberFormat("es-DO", { style: "currency", currency: "DOP" });
const quantity = new Intl.NumberFormat("es-DO", { maximumFractionDigits: 2 });

interface PrintState {
  autoPrint?: boolean;
  formatName?: string;
}

/**
 * Impresión de cotización. Los formatos legacy (dbo.invdbfreportes, NomPro INVPROCOTIZACIONES) se
 * representan así: "Cotizaciones" y "Página completa" usan la hoja completa; "Pequeño" usa un
 * formato compacto de ancho reducido.
 */
export default function CotizacionPrintView() {
  const { numcot } = useParams<{ numcot: string }>();
  const location = useLocation();
  const navigate = useNavigate();
  const autoPrintStarted = useRef(false);
  const [state] = useState(() => (location.state as PrintState | null) ?? {});
  const [quote, setQuote] = useState<Quote | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const compact = (state.formatName ?? "").toLowerCase().includes("peque");

  useEffect(() => {
    if (!numcot) {
      setError("Falta el número de cotización.");
      setLoading(false);
      return;
    }
    const controller = new AbortController();
    setLoading(true);
    setError(null);
    getQuoteForPrint(numcot, controller.signal)
      .then((response) => setQuote(response))
      .catch((reason: unknown) => {
        if (!controller.signal.aborted) setError(reason instanceof Error ? reason.message : "No se pudo recuperar la cotización.");
      })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [numcot]);

  useEffect(() => {
    if (!quote || state.autoPrint !== true || autoPrintStarted.current) return;
    autoPrintStarted.current = true;
    const printTimer = window.setTimeout(() => {
      window.print();
      navigate(location.pathname, { replace: true, state: { formatName: state.formatName } });
    }, 0);
    return () => window.clearTimeout(printTimer);
  }, [quote, state, location.pathname, navigate]);

  return (
    <section className={`mx-auto flex flex-col gap-4 print:max-w-none print:gap-0 ${compact ? "max-w-md" : "max-w-3xl"}`}>
      <div className="flex items-center justify-between gap-3 print:hidden">
        <button type="button" onClick={() => navigate(-1)} className="inline-flex items-center gap-2 rounded-xl border border-border bg-card px-3 py-2 text-sm font-medium text-foreground hover:bg-muted">
          <FiArrowLeft /> Volver
        </button>
        {quote ? (
          <Access capability="print"><button type="button" onClick={() => window.print()} className="inline-flex items-center gap-2 rounded-xl bg-primary px-4 py-2 text-sm font-semibold text-primary-foreground shadow-sm hover:opacity-90">
            <FiPrinter /> Imprimir
          </button></Access>
        ) : null}
      </div>

      {loading ? <p className="rounded-2xl border border-border bg-card p-6 text-center text-sm text-muted-foreground print:hidden">Cargando cotización...</p> : null}
      {error ? (
        <p className="flex items-center gap-2 rounded-xl border border-red-100 bg-red-50 px-4 py-3 text-sm text-destructive print:hidden" role="alert">
          <FiAlertTriangle className="shrink-0" /> {error}
        </p>
      ) : null}

      {quote ? (
        <article className={`rounded-2xl border border-border bg-card shadow-sm print:rounded-none print:border-0 print:p-0 print:shadow-none ${compact ? "p-4 text-xs print:w-[80mm]" : "p-6"}`}>
          <header className={`flex gap-4 border-b border-border pb-4 ${compact ? "flex-col" : "flex-col sm:flex-row sm:items-start sm:justify-between"}`}>
            <div>
              <p className="text-base font-bold">{COMPANY.name}</p>
              <p className="text-xs text-muted-foreground">{COMPANY.taxId}</p>
              <p className="text-xs text-muted-foreground">{COMPANY.address}</p>
              <p className="text-xs text-muted-foreground">{COMPANY.phone}</p>
            </div>
            <div className={`rounded-xl border border-border px-4 py-2.5 ${compact ? "" : "text-right"}`}>
              <p className="text-sm font-semibold uppercase tracking-wide">Cotización</p>
              <p className="font-mono text-lg font-bold">{quote.number}</p>
              <p className="mt-1 text-xs text-muted-foreground">Fecha: {formatDate(quote.date)}</p>
              <p className="text-xs text-muted-foreground">Vencimiento: {formatDate(quote.dueDate)}</p>
              {quote.reference ? <p className="text-xs text-muted-foreground">Ref.: {quote.reference}</p> : null}
              {quote.status !== "Activa" ? <p className="mt-1 text-xs font-bold uppercase text-destructive">{quote.status}</p> : null}
            </div>
          </header>

          <section className="grid gap-2 border-b border-border py-4 sm:grid-cols-2">
            <div>
              <p className="text-[10px] font-bold uppercase tracking-wide text-muted-foreground">Cliente</p>
              <p className="font-medium">{quote.customerName} <span className="font-mono text-xs text-muted-foreground">#{quote.customerId}</span></p>
              {quote.customerTaxId ? <p className="text-sm text-muted-foreground">RNC/Cédula: {quote.customerTaxId}</p> : null}
              {quote.customerAddress ? <p className="text-sm text-muted-foreground">{quote.customerAddress}</p> : null}
              {quote.customerPhone ? <p className="text-sm text-muted-foreground">Tel.: {quote.customerPhone}</p> : null}
            </div>
            <div className={compact ? "" : "sm:text-right"}>
              <p className="text-[10px] font-bold uppercase tracking-wide text-muted-foreground">Condición</p>
              <p className="font-medium">{quote.conditionName || "—"}</p>
              <p className="mt-1 text-sm text-muted-foreground">Vendedor: {quote.salespersonName || "—"}</p>
            </div>
          </section>

          {compact ? (
            <ul className="divide-y divide-border">
              {quote.lines.map((line) => (
                <li key={line.order} className="py-1.5">
                  <p className="font-medium">{line.description}</p>
                  <p className="flex justify-between text-muted-foreground">
                    <span>{quantity.format(line.quantity)} {line.unit} × {money.format(line.unitPrice)}{line.discountPercent > 0 ? ` (-${quantity.format(line.discountPercent)}%)` : ""}</span>
                    <span className="tabular-nums text-foreground">{money.format(line.amount)}</span>
                  </p>
                </li>
              ))}
            </ul>
          ) : (
            <table className="w-full text-left text-sm">
              <thead className="border-b border-border text-xs uppercase text-muted-foreground">
                <tr>
                  <th className="py-2">No.</th>
                  <th className="py-2">Código</th>
                  <th className="py-2">Descripción</th>
                  <th className="py-2">Unidad</th>
                  <th className="py-2 text-right">Cantidad</th>
                  <th className="py-2 text-right">Precio</th>
                  <th className="py-2 text-right">Desc. %</th>
                  <th className="py-2 text-right">Importe</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {quote.lines.map((line) => (
                  <tr key={line.order}>
                    <td className="py-2 font-mono text-xs">{line.order}</td>
                    <td className="py-2 font-mono text-xs">{line.productId}</td>
                    <td className="py-2">{line.description}</td>
                    <td className="py-2">{line.unit}</td>
                    <td className="py-2 text-right tabular-nums">{quantity.format(line.quantity)}</td>
                    <td className="py-2 text-right tabular-nums">{money.format(line.unitPrice)}</td>
                    <td className="py-2 text-right tabular-nums">{line.discountPercent > 0 ? `${quantity.format(line.discountPercent)}%` : "—"}</td>
                    <td className="py-2 text-right font-medium tabular-nums">{money.format(line.amount)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}

          <section className={`mt-4 grid gap-4 ${compact ? "" : "sm:grid-cols-2"}`}>
            <div className="text-sm text-muted-foreground">
              {quote.comment ? (
                <>
                  <p className="text-[10px] font-bold uppercase tracking-wide">Comentario</p>
                  <p>{quote.comment}</p>
                </>
              ) : null}
              <p className="mt-3 text-xs">Precios sujetos a cambio sin previo aviso. Esta cotización no es un comprobante fiscal.</p>
            </div>
            <div className="rounded-xl border border-border p-3 text-sm">
              <TotalRow label="Sub total" value={quote.subtotal} />
              <TotalRow label="Descuento" value={-quote.discount} />
              <TotalRow label="ITBIS" value={quote.tax} />
              <div className="mt-2 flex items-center justify-between border-t border-border pt-2">
                <span className="font-semibold">Total</span>
                <strong className="text-lg">{money.format(quote.total)}</strong>
              </div>
            </div>
          </section>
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

function formatDate(value: string): string {
  const parsed = new Date(value);
  return Number.isNaN(parsed.getTime()) ? value : parsed.toLocaleDateString("es-DO");
}
