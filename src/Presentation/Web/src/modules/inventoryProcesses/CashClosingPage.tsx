import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import { FiArrowLeft, FiSave } from "react-icons/fi";
import { PageHeader } from "@/components/ui/PageHeader";
import { ActionBar } from "@/components/ui/ActionBar";
import { useAccess } from "@/modules/security/useAccess";
import { createCashClosing, getBillingPending, getCashPreview, type BillingPending, type CashClosed, type CashSystemTotals } from "./processApi";
import { Field, Notice, buttonClass, inputClass, panelClass, primaryButtonClass } from "./ProcessUi";
import { cashDeclared, denominations, errorMessage, formatMoney, parseDecimal, todayInSantoDomingo } from "./processDraft";

const amountFields = [
  ["openingCash", "Fondo inicial de caja"], ["checks", "Cheques"], ["cards", "Tarjetas"], ["deposits", "Depósitos"],
  ["other", "Otros"], ["dollars", "Dólares (cantidad)"], ["dollarRate", "Tasa del dólar"],
] as const;
type AmountKey = typeof amountFields[number][0];

function SystemTotals({ totals }: { totals: CashSystemTotals }) {
  const rows: [string, number][] = [["Efectivo", totals.cash], ["Cheques", totals.checks], ["Tarjetas", totals.cards], ["Transferencias", totals.transfers], ["Créditos/vales", totals.credits], ["Ventas e ingresos", totals.sales]];
  return <dl className="grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
    {rows.map(([label, value]) => <div key={label} className="contents"><dt className="text-muted-foreground">{label}</dt><dd className="text-right tabular-nums">{formatMoney(value)}</dd></div>)}
    <dt className="text-muted-foreground">Documentos pendientes</dt><dd className="text-right tabular-nums">{totals.pendingDocuments}</dd>
  </dl>;
}

/** 101 Cuadre de caja: nuevo cuadre con dbo.pa_inv_cuadre_caja tal cual. */
export default function CashClosingPage() {
  const canCreate = useAccess(101, "create");
  const [date, setDate] = useState(todayInSantoDomingo);
  const [shift, setShift] = useState("1");
  const [counts, setCounts] = useState<Record<number, string>>({});
  const [amounts, setAmounts] = useState<Record<AmountKey, string>>({ openingCash: "0", checks: "0", cards: "0", deposits: "0", other: "0", dollars: "0", dollarRate: "0" });
  const [system, setSystem] = useState<CashSystemTotals | null>(null);
  const [previewError, setPreviewError] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [saved, setSaved] = useState<CashClosed | null>(null);
  const busy = useRef(false);

  useEffect(() => {
    if (!date) return;
    const controller = new AbortController();
    getCashPreview(date, controller.signal).then((result) => { if (!controller.signal.aborted) { setSystem(result.system); setPreviewError(""); } })
      .catch((failure: unknown) => { if (!controller.signal.aborted) setPreviewError(errorMessage(failure)); });
    return () => controller.abort();
  }, [date, saved]);

  const numericCounts = useMemo(() => Object.fromEntries(denominations.map((value) => [value, Number.parseInt(counts[value] || "0", 10)])), [counts]);
  const numericAmounts = useMemo(() => Object.fromEntries(amountFields.map(([key]) => [key, parseDecimal(amounts[key] || "0", 2)])) as Record<AmountKey, number | null>, [amounts]);
  const invalid = Object.values(numericCounts).some((value) => !Number.isInteger(value) || value < 0) || Object.values(numericAmounts).some((value) => value === null);
  const preview = invalid ? null : cashDeclared(numericCounts, numericAmounts as Record<AmountKey, number>);
  const readOnly = saving || Boolean(saved) || !canCreate;

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (busy.current || readOnly) return;
    if (invalid || !preview) { setError("Revisa cantidades (enteros) e importes (hasta 2 decimales)."); return; }
    if (preview.declared === 0) { setError("El total declarado no puede ser cero."); return; }
    busy.current = true; setSaving(true); setError("");
    try {
      const a = numericAmounts as Record<AmountKey, number>;
      setSaved(await createCashClosing({
        date, shift: Number(shift) || 1, count2000: numericCounts[2000], count1000: numericCounts[1000], count500: numericCounts[500], count200: numericCounts[200],
        count100: numericCounts[100], count50: numericCounts[50], count25: numericCounts[25], count20: numericCounts[20], count10: numericCounts[10], count5: numericCounts[5],
        count1: numericCounts[1], openingCash: a.openingCash, checks: a.checks, cards: a.cards, dollars: a.dollars, dollarRate: a.dollarRate, deposits: a.deposits, other: a.other,
      }));
    } catch (failure) {
      setError(errorMessage(failure));
    } finally {
      busy.current = false; setSaving(false);
    }
  };

  return <section className="space-y-4" aria-labelledby="cash-closing-title">
    <PageHeader id="cash-closing-title" context="Caja · Proceso" title="Nuevo cuadre de caja"
      description="Declara el efectivo y otros valores; el sistema compara contra ventas e ingresos pendientes de cuadre y los marca como cuadrados."
      action={<Link to="/inventario/cuadre-caja" className={buttonClass} aria-label="Volver al historial"><FiArrowLeft aria-hidden="true" />Volver</Link>} />
    {!canCreate ? <Notice tone="warning">No tienes permiso para registrar cuadres de caja.</Notice> : null}
    <Notice>El cuadre incluye todas las ventas de contado y otros ingresos de la sucursal con fecha hasta la indicada que aún no estén cuadrados (empresas duke y duke2).</Notice>
    {saved ? <Notice tone="success">Cuadre {saved.number} registrado. Declarado {formatMoney(saved.declared.declared)} · Sistema {formatMoney(saved.system.sales)} · Diferencia <strong>{formatMoney(saved.difference)}</strong>.</Notice> : null}
    <form onSubmit={submit} className="grid gap-4 xl:grid-cols-[minmax(0,1fr)_20rem]">
      <fieldset className="min-w-0 space-y-4" disabled={readOnly}>
        <div className={`${panelClass} grid gap-3 sm:grid-cols-2`}>
          <Field label="Fecha de cuadre"><input type="date" className={inputClass} value={date} onChange={(event) => setDate(event.target.value)} required /></Field>
          <Field label="Turno"><input inputMode="numeric" className={inputClass} value={shift} onChange={(event) => setShift(event.target.value.replace(/\D/g, "").slice(0, 3))} /></Field>
        </div>
        <div className={panelClass}>
          <h2 className="mb-3 text-sm font-semibold">Billetes y monedas (RD$)</h2>
          <div className="grid grid-cols-2 gap-3 sm:grid-cols-4 lg:grid-cols-6">
            {denominations.map((value) => <Field key={value} label={`RD$ ${value}`}><input inputMode="numeric" className={inputClass} value={counts[value] ?? ""} placeholder="0"
              onChange={(event) => setCounts((current) => ({ ...current, [value]: event.target.value.replace(/\D/g, "").slice(0, 7) }))} /></Field>)}
          </div>
        </div>
        <div className={`${panelClass} grid grid-cols-2 gap-3 sm:grid-cols-3`}>
          {amountFields.map(([key, label]) => <Field key={key} label={label}><input inputMode="decimal" className={inputClass} value={amounts[key]}
            onChange={(event) => setAmounts((current) => ({ ...current, [key]: event.target.value }))} /></Field>)}
        </div>
      </fieldset>
      <aside className="space-y-3 xl:sticky xl:top-4 xl:self-start">
        <section className={`${panelClass} space-y-2`} aria-label="Declarado">
          <h2 className="text-sm font-semibold">Declarado</h2>
          <dl className="grid grid-cols-2 gap-1 text-sm">
            <dt className="text-muted-foreground">Efectivo contado</dt><dd className="text-right tabular-nums">{preview ? formatMoney(preview.cash) : "—"}</dd>
            <dt className="text-muted-foreground">Dólares en RD$</dt><dd className="text-right tabular-nums">{preview ? formatMoney(preview.dollarTotal) : "—"}</dd>
            <dt className="font-semibold">Total declarado</dt><dd className="text-right font-semibold tabular-nums">{preview ? formatMoney(preview.declared) : "—"}</dd>
            {preview && system ? <><dt className="text-muted-foreground">Diferencia estimada</dt><dd className="text-right tabular-nums">{formatMoney(preview.declared - system.sales)}</dd></> : null}
          </dl>
        </section>
        <section className={`${panelClass} space-y-2`} aria-label="Sistema">
          <h2 className="text-sm font-semibold">Sistema (pendiente de cuadre)</h2>
          {previewError ? <p className="text-sm text-red-600" role="alert">{previewError}</p> : system ? <SystemTotals totals={system} /> : <p className="text-sm text-muted-foreground" role="status">Consultando…</p>}
        </section>
        {error ? <Notice tone="error">{error}</Notice> : null}
        <button type="submit" className={`${primaryButtonClass} w-full max-xl:hidden!`} disabled={readOnly || invalid}><FiSave aria-hidden="true" />{saving ? "Registrando…" : "Registrar cuadre"}</button>
      </aside>
      {/* Por debajo de xl, total declarado y Registrar fijos al pie (QA-UI-010); en xl siguen en el lateral. */}
      <ActionBar className="xl:hidden!" label="Total declarado" value={preview ? formatMoney(preview.declared) : "—"} aria-label="Registrar cuadre">
        <button type="submit" className={`${primaryButtonClass} action-bar-primary px-5 text-base`} disabled={readOnly || invalid}><FiSave aria-hidden="true" />{saving ? "Registrando…" : "Registrar cuadre"}</button>
      </ActionBar>
    </form>
  </section>;
}

/** 105 Cierre de facturación: documentos con faccer = 0 que el próximo cuadre marcará. */
export function BillingClosePage() {
  const canClose = useAccess(101, "create");
  const [date, setDate] = useState(todayInSantoDomingo);
  const [data, setData] = useState<BillingPending | null>(null);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(true);
  const [revision, setRevision] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    getBillingPending(date, controller.signal).then((result) => { if (!controller.signal.aborted) { setData(result); setError(""); } })
      .catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [date, revision]);

  return <section className="space-y-4" aria-labelledby="billing-close-title">
    <PageHeader id="billing-close-title" context="Ventas · Cierre" title="Cierre de facturación"
      description="Revisa las ventas y otros ingresos que todavía no tienen cierre (cuadre) en la sucursal."
      action={<button type="button" className={buttonClass} onClick={() => { setLoading(true); setRevision((value) => value + 1); }}>Actualizar</button>} />
    <Notice>En el sistema anterior el cierre marca cada documento con el número del cuadre (<code>faccer</code>). El único procedimiento que realiza ese cierre es el cuadre de caja; esta pantalla muestra lo pendiente y enlaza al cuadre.</Notice>
    <div className={`${panelClass} flex flex-col gap-3 sm:flex-row sm:items-end`}>
      <div className="sm:w-60"><Field label="Hasta la fecha"><input type="date" className={inputClass} value={date} onChange={(event) => { setLoading(true); setDate(event.target.value); }} /></Field></div>
      {canClose ? <Link to="/inventario/cuadre-caja/nuevo" className={primaryButtonClass}>Cerrar con cuadre de caja</Link> : null}
    </div>
    {error ? <Notice tone="error">{error}</Notice> : null}
    {loading ? <Notice>Consultando…</Notice> : data ? <div className="grid gap-4 lg:grid-cols-[minmax(0,1fr)_20rem]">
      <div className={`${panelClass} overflow-x-auto`}>
        <table className="w-full text-left text-sm"><thead className="text-xs text-muted-foreground"><tr><th className="py-2">Origen</th><th className="py-2 text-right">Documentos</th><th className="py-2 text-right">Anulados</th><th className="py-2 text-right">Total activo</th></tr></thead>
          <tbody className="divide-y divide-border">{data.sources.map((source) => <tr key={source.source}><td className="py-2">{source.source}</td><td className="py-2 text-right tabular-nums">{source.documents}</td><td className="py-2 text-right tabular-nums">{source.canceled}</td><td className="py-2 text-right tabular-nums">{formatMoney(source.total)}</td></tr>)}</tbody></table>
      </div>
      <section className={`${panelClass} space-y-2`}><h2 className="text-sm font-semibold">Contado pendiente · sucursal {data.branchId}</h2><SystemTotals totals={data.system} /></section>
    </div> : null}
  </section>;
}
