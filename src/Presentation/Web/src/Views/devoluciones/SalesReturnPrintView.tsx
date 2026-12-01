import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useRef, useState } from "react";
import { FiArrowLeft, FiPrinter } from "react-icons/fi";
import { useNavigate, useParams } from "react-router-dom";
import { getSalesReturnForPrint, type SalesReturnPrint } from "@/modules/salesReturns/salesReturnApi";
import { message } from "@/Views/facturas/components/facturacionShared";

const money = new Intl.NumberFormat("es-DO", { style: "currency", currency: "DOP" });
const quantity = new Intl.NumberFormat("es-DO", { maximumFractionDigits: 3 });

export default function SalesReturnPrintView() {
  const { number = "" } = useParams<{ number: string }>();
  const navigate = useNavigate();
  const didAutoPrint = useRef(false);
  const [salesReturn, setSalesReturn] = useState<SalesReturnPrint | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    const controller = new AbortController();
    getSalesReturnForPrint(number, controller.signal)
      .then(setSalesReturn)
      .catch((reason: unknown) => setError(message(reason, "No se pudo recuperar la devolución.")))
      .finally(() => setLoading(false));
    return () => controller.abort();
  }, [number]);

  useEffect(() => {
    if (!salesReturn || didAutoPrint.current) return;
    didAutoPrint.current = true;
    const timer = window.setTimeout(() => window.print(), 150);
    return () => window.clearTimeout(timer);
  }, [salesReturn]);

  return <section className="mx-auto flex max-w-3xl flex-col gap-4 print:max-w-none print:gap-0">
    <div className="flex items-center justify-between gap-3 print:hidden"><button type="button" onClick={() => navigate(-1)} className="inline-flex items-center gap-2 rounded-xl border border-border bg-card px-3 py-2 text-sm font-medium hover:bg-muted"><FiArrowLeft />Volver</button>{salesReturn ? <Access capability="print"><button type="button" onClick={() => window.print()} className="inline-flex items-center gap-2 rounded-xl bg-primary px-4 py-2 text-sm font-semibold text-primary-foreground"><FiPrinter />Imprimir</button></Access> : null}</div>
    {loading ? <p className="rounded-2xl border border-border bg-card p-6 text-center text-sm text-muted-foreground print:hidden">Cargando devolución...</p> : null}
    {error ? <p role="alert" className="rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-destructive print:hidden">{error}</p> : null}
    {salesReturn ? <article className="rounded-2xl border border-border bg-card p-7 shadow-sm print:rounded-none print:border-0 print:p-0 print:shadow-none">
      {salesReturn.isCanceled ? <div className="mb-5 rounded-xl border-2 border-red-400 p-3 text-red-800"><strong className="block text-lg">DEVOLUCIÓN ANULADA</strong><p className="text-sm">{salesReturn.cancellationDate ? formatDate(salesReturn.cancellationDate) : ""} · {salesReturn.cancellationReason}</p></div> : null}
      <header className="flex flex-col gap-4 border-b border-border pb-5 sm:flex-row sm:items-start sm:justify-between">
        <div><p className="text-[10px] font-bold uppercase tracking-[.16em] text-primary">Inventario · Ventas</p><h1 className="mt-1 text-2xl font-bold">Devolución de ventas</h1><p className="mt-1 text-sm text-muted-foreground">Comprobante de artículos recibidos y acreditación al cliente.</p></div>
        <div className="rounded-xl border border-border bg-muted/20 px-4 py-3 text-right"><p className="text-[10px] font-bold uppercase tracking-wide text-muted-foreground">Devolución</p><p className="font-mono text-lg font-bold">{salesReturn.number}</p><p className="mt-2 text-[10px] font-bold uppercase tracking-wide text-muted-foreground">NCF</p><p className="font-mono text-sm font-semibold">{salesReturn.ncf || "No generado"}</p><p className="mt-2 text-xs text-muted-foreground">Fecha {formatDate(salesReturn.date)}</p></div>
      </header>
      <section className="grid gap-4 border-b border-border py-4 sm:grid-cols-2"><div><p className="text-[10px] font-bold uppercase tracking-wide text-muted-foreground">Cliente</p><p className="mt-1 font-semibold">{salesReturn.clientName}</p><p className="text-sm text-muted-foreground">RNC / Cédula: {salesReturn.clientTaxId || "—"}</p><p className="text-sm text-muted-foreground">{salesReturn.clientAddress || "—"}</p></div><div><p className="text-[10px] font-bold uppercase tracking-wide text-muted-foreground">Factura de origen</p><p className="mt-1 font-mono font-semibold">{salesReturn.invoiceNumber}</p><p className="text-sm text-muted-foreground">NCF {salesReturn.invoiceNcf || "—"}</p><p className="text-sm text-muted-foreground">{salesReturn.invoiceKind === 1 ? "Factura a crédito" : "Factura de contado"}</p></div></section>
      <table className="mt-4 w-full text-left text-sm"><thead className="border-b border-border text-[10px] uppercase tracking-wide text-muted-foreground"><tr><th className="py-2">Artículo</th><th className="py-2 text-right">Cantidad</th><th className="py-2">Unidad</th><th className="py-2 text-right">Precio</th><th className="py-2 text-right">ITBIS</th><th className="py-2 text-right">Importe</th></tr></thead><tbody className="divide-y divide-border">{salesReturn.lines.map((line, index) => <tr key={`${line.description}-${index}`}><td className="py-2.5">{line.description}</td><td className="py-2.5 text-right tabular-nums">{quantity.format(line.quantity)}</td><td className="py-2.5">{line.unit || "—"}</td><td className="py-2.5 text-right tabular-nums">{money.format(line.unitPrice)}</td><td className="py-2.5 text-right tabular-nums">{money.format(line.tax)}</td><td className="py-2.5 text-right font-medium tabular-nums">{money.format(line.amount)}</td></tr>)}</tbody></table>
      <section className="mt-5 grid gap-4 sm:grid-cols-2"><div className="text-sm text-muted-foreground">{salesReturn.comment ? <><p className="text-[10px] font-bold uppercase tracking-wide">Concepto</p><p className="mt-1">{salesReturn.comment}</p></> : null}<p className="mt-4 text-[10px] font-bold uppercase tracking-wide">Acreditación</p><ul className="mt-1 space-y-1">{salesReturn.cashAmount > 0 ? <li>Efectivo: {money.format(salesReturn.cashAmount)}</li> : null}{salesReturn.voucherAmount > 0 ? <li>Voucher: {money.format(salesReturn.voucherAmount)}</li> : null}{salesReturn.creditAmount > 0 ? <li>Saldo de crédito: {money.format(salesReturn.creditAmount)}</li> : null}</ul></div><div className="rounded-xl border border-border p-4 text-sm"><Total label="Subtotal" value={salesReturn.subtotal} /><Total label="ITBIS devuelto" value={salesReturn.tax} /><div className="mt-3 flex justify-between border-t border-border pt-3"><strong>Total acreditado</strong><strong className="text-lg">{money.format(salesReturn.total)}</strong></div></div></section>
      <footer className="mt-12 grid grid-cols-2 gap-12 text-center text-xs text-muted-foreground"><div className="border-t border-slate-400 pt-2">Firma del cliente</div><div className="border-t border-slate-400 pt-2">Recibido por</div></footer>
    </article> : null}
  </section>;
}

function Total({ label, value }: { label: string; value: number }) { return <div className="flex justify-between py-1 text-muted-foreground"><span>{label}</span><span className="tabular-nums text-foreground">{money.format(value)}</span></div>; }
function formatDate(value: string): string {
  const [year, month, day] = value.slice(0, 10).split("-");
  return year && month && day ? `${day}/${month}/${year}` : value;
}
