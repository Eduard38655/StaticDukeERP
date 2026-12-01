import { useEffect, useRef, useState, type FormEvent } from "react";
import { FiPrinter, FiSearch } from "react-icons/fi";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect, type SearchableSelectOption } from "@/components/ui/SearchableSelect";
import { getPreInvoiceEmployees } from "@/modules/preInvoices/preInvoiceApi";
import { Field, Notice, buttonClass, inputClass, panelClass, primaryButtonClass } from "@/modules/inventoryProcesses/ProcessUi";
import { errorMessage, formatDate, formatMoney, todayInSantoDomingo } from "@/modules/inventoryProcesses/processDraft";
import { loadAllPages } from "@/Views/facturas/components/facturacionShared";
import { getCommissions, type CommissionReport } from "./facturacionApi";
import { COMMISSION_BUCKETS, commissionRates, validRange } from "./facturacionLogic";

const firstOfMonth = () => `${todayInSantoDomingo().slice(0, 8)}01`;

export default function CommissionsPage() {
  const [sellers, setSellers] = useState<SearchableSelectOption[]>([]);
  const [from, setFrom] = useState(firstOfMonth);
  const [to, setTo] = useState(todayInSantoDomingo);
  const [sellerId, setSellerId] = useState("");
  const [basis, setBasis] = useState<"gross" | "net">("gross");
  const [uniform, setUniform] = useState(true);
  const [rate, setRate] = useState("0");
  const [bucketRates, setBucketRates] = useState(["0", "0", "0", "0", "0"]);
  const [detail, setDetail] = useState(true);
  const [report, setReport] = useState<CommissionReport | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const request = useRef<AbortController | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    void loadAllPages((page) => getPreInvoiceEmployees(page, controller.signal))
      .then((employees) => setSellers([{ value: "", text: "Todos los vendedores" }, ...employees.map((employee) => ({ value: String(employee.code), text: `${employee.code} · ${employee.name}` }))]))
      .catch(() => setSellers([{ value: "", text: "Todos los vendedores" }]));
    return () => { controller.abort(); request.current?.abort(); };
  }, []);

  const run = async (event: FormEvent) => {
    event.preventDefault();
    if (!validRange(from, to)) { setError("Indica un rango de fechas válido de hasta un año."); return; }
    const rates = commissionRates(uniform, rate, bucketRates);
    if (!rates) { setError("Los porcentajes deben estar entre 0 y 100, con dos decimales."); return; }
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    setLoading(true);
    setError(null);
    try {
      setReport(await getCommissions({ from, to, sellerId: sellerId ? Number(sellerId) : null, basis, rates }, controller.signal));
    } catch (cause) {
      if (!controller.signal.aborted) { setReport(null); setError(errorMessage(cause)); }
    } finally {
      if (request.current === controller) setLoading(false);
    }
  };

  return <section className="space-y-4 pb-4" aria-labelledby="commissions-title">
    <div className="print:hidden"><PageHeader id="commissions-title" context="Cuentas por cobrar · Reportes" title="Comisiones por cobros"
      description="Listado y cálculo de comisiones sobre los cobros aplicados a facturas, por vendedor y antigüedad (CXCREPCOMISIONES)." /></div>
    <form className={`${panelClass} grid gap-3 md:grid-cols-2 xl:grid-cols-4 print:hidden`} onSubmit={run}>
      <Field label="Desde"><input type="date" className={inputClass} value={from} onChange={(event) => setFrom(event.target.value)} required /></Field>
      <Field label="Hasta"><input type="date" className={inputClass} value={to} onChange={(event) => setTo(event.target.value)} required /></Field>
      <Field label="Vendedor"><SearchableSelect label="Vendedor" value={sellerId} options={sellers} placeholder="Todos los vendedores" onChange={setSellerId} /></Field>
      <Field label="Base de cálculo"><SearchableSelect label="Base de cálculo" value={basis} options={[{ value: "gross", text: "Cobros con ITBIS" }, { value: "net", text: "Cobros sin ITBIS" }]}
        placeholder="Base" onChange={(value) => setBasis(value === "net" ? "net" : "gross")} /></Field>
      <fieldset className="min-w-0 space-y-2 md:col-span-2 xl:col-span-4">
        <legend className="text-xs font-medium">Porcentaje de comisión</legend>
        <label className="mr-4 inline-flex min-h-11 items-center gap-2 text-sm"><input type="radio" checked={uniform} onChange={() => setUniform(true)} />Único</label>
        <label className="inline-flex min-h-11 items-center gap-2 text-sm"><input type="radio" checked={!uniform} onChange={() => setUniform(false)} />Por días de antigüedad</label>
        {uniform ? <input aria-label="Porcentaje único" type="number" inputMode="decimal" step="0.01" min="0" max="100" className={`${inputClass} max-w-40`} value={rate} onChange={(event) => setRate(event.target.value)} />
          : <div className="grid grid-cols-2 gap-2 sm:grid-cols-5">{COMMISSION_BUCKETS.map((label, index) => <Field key={label} label={`${label} días`}>
            <input type="number" inputMode="decimal" step="0.01" min="0" max="100" className={inputClass} value={bucketRates[index]}
              onChange={(event) => setBucketRates((current) => current.map((value, position) => position === index ? event.target.value : value))} /></Field>)}</div>}
      </fieldset>
      <div className="flex flex-wrap items-center justify-between gap-2 md:col-span-2 xl:col-span-4">
        <label className="inline-flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" className="size-4" checked={detail} onChange={(event) => setDetail(event.target.checked)} />Mostrar detalle de cobros</label>
        <div className="flex gap-2">
          {report ? <button type="button" className={buttonClass} onClick={() => window.print()}><FiPrinter aria-hidden="true" />Imprimir</button> : null}
          <button type="submit" className={primaryButtonClass} disabled={loading}><FiSearch aria-hidden="true" />{loading ? "Calculando…" : "Generar"}</button>
        </div>
      </div>
    </form>
    <Notice tone="info">El sistema anterior no guarda el porcentaje de comisión ni las metas: el porcentaje se indica aquí. Cumplimiento de ventas/cobros por meta no está disponible.</Notice>
    {error ? <Notice tone="error">{error}</Notice> : null}
    {report?.truncated ? <Notice tone="warning">El resultado se limitó a 20,000 cobros; reduce el rango o filtra por vendedor.</Notice> : null}
    {report && report.sellers.length === 0 ? <p className={`${panelClass} text-center text-sm text-muted-foreground`}>No hay cobros en el período.</p> : null}
    {report && report.sellers.length > 0 ? <article className="space-y-3">
      <header className="hidden print:block"><h1 className="text-lg font-semibold">Cálculo de comisiones</h1><p className="text-sm">Desde {formatDate(report.from)} hasta {formatDate(report.to)} · {report.basis === "net" ? "Cobros sin ITBIS" : "Cobros con ITBIS"}</p></header>
      <div className="overflow-x-auto rounded-2xl border border-border bg-card">
        <table className="w-full min-w-[900px] text-sm">
          <thead className="bg-muted text-left text-xs"><tr><th className="p-2">Vendedor</th>{COMMISSION_BUCKETS.map((label) => <th key={label} className="p-2 text-right">{label}</th>)}
            <th className="p-2 text-right">Total cobrado</th><th className="p-2 text-right">Comisión</th><th className="p-2 text-right">Che. dev.</th></tr></thead>
          <tbody>{report.sellers.map((seller) => <tr key={seller.sellerId} className="border-t border-border">
            <td className="p-2">{seller.sellerName || "—"} [{seller.sellerId}]</td>
            {[seller.days0To30, seller.days31To45, seller.days46To60, seller.days61To90, seller.over90].map((value, index) => <td key={index} className="p-2 text-right tabular-nums">{formatMoney(value)}</td>)}
            <td className="p-2 text-right tabular-nums">{formatMoney(seller.total)}</td><td className="p-2 text-right font-semibold tabular-nums">{formatMoney(seller.commission)}</td>
            <td className="p-2 text-right tabular-nums">{formatMoney(-seller.returnedChecks)}</td></tr>)}</tbody>
          <tfoot className="border-t-2 border-border font-semibold"><tr><td className="p-2">Total general · {report.sellers.length} vendedor(es)</td><td colSpan={5} />
            <td className="p-2 text-right tabular-nums">{formatMoney(report.basis === "net" ? report.totalWithoutItbis : report.total)}</td>
            <td className="p-2 text-right tabular-nums">{formatMoney(report.commission)}</td><td /></tr></tfoot>
        </table>
      </div>
      {detail ? report.sellers.map((seller) => <section key={seller.sellerId} className="overflow-x-auto rounded-2xl border border-border bg-card break-inside-avoid">
        <h2 className="border-b border-border px-3 py-2 text-sm font-semibold">{seller.sellerName || "—"} [{seller.sellerId}] · {seller.collections} cobro(s)</h2>
        <table className="w-full min-w-[860px] text-sm">
          <thead className="text-left text-xs text-muted-foreground"><tr><th className="p-2">Cobro</th><th className="p-2">Fecha</th><th className="p-2">Cliente</th><th className="p-2">Factura</th>
            <th className="p-2">Fecha fact.</th><th className="p-2 text-right">Días</th><th className="p-2 text-right">Cobrado</th><th className="p-2 text-right">Sin ITBIS</th><th className="p-2 text-right">%</th><th className="p-2 text-right">Comisión</th></tr></thead>
          <tbody>{seller.lines.map((line, index) => <tr key={`${line.collectionNumber}-${line.invoiceNumber}-${index}`} className="border-t border-border/60">
            <td className="p-2">{line.collectionNumber}</td><td className="p-2">{formatDate(line.collectionDate)}</td><td className="p-2">{line.customerName}</td>
            <td className="p-2">{line.invoiceNumber}</td><td className="p-2">{formatDate(line.invoiceDate)}</td><td className="p-2 text-right">{line.days}</td>
            <td className="p-2 text-right tabular-nums">{formatMoney(line.amount)}</td><td className="p-2 text-right tabular-nums">{formatMoney(line.amountWithoutItbis)}</td>
            <td className="p-2 text-right tabular-nums">{line.rate.toFixed(2)} %</td><td className="p-2 text-right tabular-nums">{formatMoney(line.commission)}</td></tr>)}</tbody>
        </table>
      </section>) : null}
    </article> : null}
  </section>;
}
