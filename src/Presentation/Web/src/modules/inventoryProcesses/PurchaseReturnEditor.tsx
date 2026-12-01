import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { FiArrowLeft, FiPrinter, FiSave, FiSearch } from "react-icons/fi";
import { PageHeader } from "@/components/ui/PageHeader";
import { ActionBar } from "@/components/ui/ActionBar";
import { useAccess } from "@/modules/security/useAccess";
import { createPurchaseReturn, getReturnable, type PurchaseSaved, type ReturnablePurchase } from "./processApi";
import { Field, Notice, TotalsPanel, buttonClass, inputClass, panelClass, primaryButtonClass } from "./ProcessUi";
import { errorMessage, formatDate, formatMoney, formatQuantity, parseDecimal, todayInSantoDomingo } from "./processDraft";

export default function PurchaseReturnEditor() {
  const [params] = useSearchParams();
  const canSave = useAccess(14, "create");
  const [purchaseNumber, setPurchaseNumber] = useState(params.get("compra")?.trim() ?? "");
  const [requested, setRequested] = useState(params.get("compra")?.trim() ?? "");
  const [purchase, setPurchase] = useState<ReturnablePurchase | null>(null);
  const [loading, setLoading] = useState(Boolean(requested));
  const [loadError, setLoadError] = useState("");
  const [quantities, setQuantities] = useState<Record<number, string>>({});
  const [date, setDate] = useState(todayInSantoDomingo);
  const [note, setNote] = useState("");
  const [ncf, setNcf] = useState("");
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState("");
  const [saved, setSaved] = useState<PurchaseSaved | null>(null);
  const busy = useRef(false);

  useEffect(() => {
    if (!requested) return;
    const controller = new AbortController();
    getReturnable(requested, controller.signal).then((result) => {
      if (controller.signal.aborted) return;
      setPurchase(result);
      setQuantities({});
    }).catch((failure: unknown) => { if (!controller.signal.aborted) { setPurchase(null); setLoadError(errorMessage(failure)); } })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [requested]);

  const load = (event: FormEvent) => {
    event.preventDefault();
    const value = purchaseNumber.trim();
    if (!value || value === requested) return;
    setLoadError(""); setLoading(true); setSaved(null); setRequested(value);
  };

  const parsed = Object.entries(quantities).filter(([, text]) => text.trim() !== "").map(([productId, text]) => ({ productId: Number(productId), quantity: parseDecimal(text, 2, { allowZero: false }) }));
  const invalid = parsed.some((line) => line.quantity === null || line.quantity > (purchase?.lines.find((item) => item.productId === line.productId)?.available ?? 0));
  const readOnly = saving || Boolean(saved) || !canSave || !purchase?.canReturn;

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (busy.current || readOnly || !purchase) return;
    if (!parsed.length || invalid) { setSaveError("Indica cantidades válidas (hasta 2 decimales) que no superen lo disponible."); return; }
    if (!note.trim()) { setSaveError("Escribe la nota de la devolución."); return; }
    busy.current = true; setSaving(true); setSaveError("");
    try {
      setSaved(await createPurchaseReturn({ date, purchaseNumber: purchase.number, creditNoteNcf: ncf.trim(), note: note.trim(), lines: parsed.map((line) => ({ productId: line.productId, quantity: line.quantity! })) }));
    } catch (failure) {
      setSaveError(errorMessage(failure));
    } finally {
      busy.current = false; setSaving(false);
    }
  };

  return <section className="space-y-4" aria-labelledby="return-editor-title">
    <PageHeader id="return-editor-title" context="Compras · Proceso" title="Nueva devolución de compra"
      description="Devuelve productos de una compra registrada; el sistema calcula importes con los valores guardados de la compra."
      action={<Link to="/inventario/devoluciones-compra" className={buttonClass} aria-label="Volver al historial"><FiArrowLeft aria-hidden="true" />Volver</Link>} />
    {!canSave ? <Notice tone="warning">No tienes permiso para registrar devoluciones de compras.</Notice> : null}
    <form onSubmit={load} className={`${panelClass} flex flex-col gap-3 sm:flex-row sm:items-end`}>
      <div className="flex-1"><Field label="Número de compra"><input className={inputClass} maxLength={10} value={purchaseNumber} onChange={(event) => setPurchaseNumber(event.target.value.toUpperCase())} placeholder="G000000000" /></Field></div>
      <button type="submit" className={buttonClass} disabled={loading}><FiSearch aria-hidden="true" />{loading ? "Buscando…" : "Cargar compra"}</button>
    </form>
    {loadError ? <Notice tone="error">{loadError}</Notice> : null}
    {saved ? <Notice tone="success"><p className="font-semibold">Devolución {saved.number} registrada. Total {formatMoney(saved.totals.total)}.</p>
      <Link className={`${buttonClass} mt-2`} to={`/inventario/documento-compra/imprimir?tipo=purchaseReturns&numero=${encodeURIComponent(saved.number)}`}><FiPrinter aria-hidden="true" />Imprimir</Link></Notice> : null}
    {purchase ? <form onSubmit={submit} className="grid gap-4 xl:grid-cols-[minmax(0,1fr)_20rem]">
      <div className="min-w-0 space-y-4">
        <div className={`${panelClass} grid gap-3 sm:grid-cols-3`}>
          <p className="text-sm sm:col-span-3"><strong>{purchase.number}</strong> · {formatDate(purchase.date)} · {purchase.supplierName} · NCF {purchase.ncf || "—"} · {purchase.credit ? "Crédito" : "Contado"} · Total {formatMoney(purchase.total)}</p>
          {!purchase.canReturn ? <div className="sm:col-span-3"><Notice tone="warning">{purchase.reason}</Notice></div> : null}
          <Field label="Fecha"><input type="date" className={inputClass} value={date} disabled={readOnly} onChange={(event) => setDate(event.target.value)} /></Field>
          <Field label="NCF nota de crédito del suplidor"><input className={inputClass} maxLength={19} value={ncf} disabled={readOnly} onChange={(event) => setNcf(event.target.value.toUpperCase())} /></Field>
          <div className="sm:col-span-3"><Field label="Nota" hint={`${note.length}/100`}><input className={inputClass} maxLength={100} value={note} disabled={readOnly} onChange={(event) => setNote(event.target.value)} /></Field></div>
        </div>
        <ul className={`${panelClass} divide-y divide-border p-0`} aria-label="Productos de la compra">
          {purchase.lines.map((line) => <li key={line.productId} className="grid gap-2 p-3 sm:grid-cols-[minmax(0,2fr)_minmax(8rem,1fr)] sm:items-end">
            <div className="min-w-0"><p className="break-words text-sm font-medium">{line.productId} · {line.description}</p>
              <p className="text-xs text-muted-foreground">Comprado {formatQuantity(line.purchased)} · Devuelto {formatQuantity(line.returned)} · Disponible <strong>{formatQuantity(line.available)}</strong> · Precio {formatMoney(line.unitPrice)}</p>
              {!line.unique ? <p className="text-xs text-amber-700">Producto repetido en la compra: no se puede devolver desde la web.</p> : null}</div>
            <Field label="Cantidad a devolver"><input inputMode="decimal" className={inputClass} disabled={readOnly || line.available <= 0} value={quantities[line.productId] ?? ""} onChange={(event) => setQuantities((current) => ({ ...current, [line.productId]: event.target.value }))} /></Field>
          </li>)}
        </ul>
      </div>
      <aside className="space-y-3 xl:sticky xl:top-4 xl:self-start">
        <TotalsPanel totals={saved?.totals ?? null} />
        {!saved ? <p className="text-xs text-muted-foreground">Los importes se calculan en el servidor al registrar, con el precio, ITBIS y costo guardados en la compra.</p> : null}
        {saveError ? <Notice tone="error">{saveError}</Notice> : null}
        <button type="submit" className={`${primaryButtonClass} w-full max-xl:hidden!`} disabled={readOnly || !parsed.length || invalid}><FiSave aria-hidden="true" />{saving ? "Registrando…" : "Registrar devolución"}</button>
      </aside>
      {/* Por debajo de xl, Registrar queda fijo al pie (QA-UI-010); en xl sigue en el lateral. */}
      <ActionBar className="xl:hidden!" label="Productos a devolver" value={`${parsed.length} ${parsed.length === 1 ? "renglón" : "renglones"}`} aria-label="Registrar devolución">
        <button type="submit" className={`${primaryButtonClass} action-bar-primary px-5 text-base`} disabled={readOnly || !parsed.length || invalid}><FiSave aria-hidden="true" />{saving ? "Registrando…" : "Registrar"}</button>
      </ActionBar>
    </form> : null}
  </section>;
}
