import { useRef, useState, type FormEvent, type ReactNode } from "react";
import { FiAlertTriangle, FiXCircle } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { cancelDocument, type CancellableKind, type PurchaseTotals } from "./processApi";
import { errorMessage, formatMoney, todayInSantoDomingo } from "./processDraft";

export const inputClass = "min-h-11 w-full min-w-0 rounded-lg border border-border bg-background px-3 py-2 text-sm outline-none focus:border-primary focus:ring-2 focus:ring-primary/15 disabled:opacity-60";
export const buttonClass = "inline-flex min-h-11 items-center justify-center gap-2 rounded-lg border border-border bg-card px-4 py-2 text-sm font-medium hover:bg-muted focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary disabled:cursor-not-allowed disabled:opacity-50";
export const primaryButtonClass = `${buttonClass} border-transparent bg-primary text-primary-foreground hover:bg-primary/90`;
export const dangerButtonClass = `${buttonClass} border-transparent bg-red-600 text-white hover:bg-red-700`;
export const panelClass = "rounded-2xl border border-border bg-card p-4 sm:p-5";

export function Field({ label, children, hint }: { label: string; children: ReactNode; hint?: string }) {
  return <label className="grid min-w-0 gap-1.5 text-xs font-medium">{label}{children}{hint ? <span className="text-[11px] font-normal text-muted-foreground">{hint}</span> : null}</label>;
}

export function Notice({ tone = "info", children }: { tone?: "info" | "error" | "success" | "warning"; children: ReactNode }) {
  const styles = {
    info: "border-sky-200 bg-sky-50 text-sky-950 dark:border-sky-900 dark:bg-sky-950/30 dark:text-sky-100",
    error: "border-red-200 bg-red-50 text-red-900 dark:border-red-900 dark:bg-red-950/30 dark:text-red-100",
    success: "border-emerald-200 bg-emerald-50 text-emerald-950 dark:border-emerald-900 dark:bg-emerald-950/30 dark:text-emerald-100",
    warning: "border-amber-200 bg-amber-50 text-amber-950 dark:border-amber-900 dark:bg-amber-950/30 dark:text-amber-100",
  }[tone];
  return <div role={tone === "error" ? "alert" : "status"} className={`rounded-xl border px-4 py-3 text-sm ${styles}`}>{children}</div>;
}

export function TotalsPanel({ totals, pending, error }: { totals: PurchaseTotals | null; pending?: boolean; error?: string }) {
  const rows: [string, number | undefined][] = [
    ["Subtotal", totals?.subtotal], ["Descuento", totals?.discount], ["ITBIS", totals?.tax], ["Flete", totals?.freight],
  ];
  return <section aria-label="Totales calculados por el servidor" className={`${panelClass} space-y-2`} aria-busy={pending}>
    <h2 className="text-sm font-semibold">Totales <span className="font-normal text-muted-foreground">(calculados por el servidor)</span></h2>
    {error ? <p className="text-sm text-red-600" role="alert">{error}</p> : null}
    <dl className="grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
      {rows.map(([label, value]) => <div key={label} className="contents"><dt className="text-muted-foreground">{label}</dt><dd className="text-right tabular-nums">{value === undefined ? "—" : formatMoney(value)}</dd></div>)}
      <dt className="border-t border-border pt-2 font-semibold">Total</dt>
      <dd className="border-t border-border pt-2 text-right text-base font-semibold tabular-nums">{totals ? formatMoney(totals.total) : "—"}</dd>
    </dl>
    {pending ? <p className="text-xs text-muted-foreground" role="status">Recalculando…</p> : null}
  </section>;
}

/** Diálogo de anulación (fecha + motivo) para documentos cuyo procedimiento legacy *_cancelacion se llama tal cual. */
export function CancelDocumentDialog({ kind, number, title, onClose, onCanceled }: {
  kind: CancellableKind; number: string; title: string; onClose: () => void; onCanceled: () => void;
}) {
  const [date, setDate] = useState(todayInSantoDomingo);
  const [reason, setReason] = useState("");
  const [confirming, setConfirming] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const busy = useRef(false);

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (busy.current) return;
    if (!reason.trim()) { setError("Escribe el motivo de la anulación."); return; }
    if (!confirming) { setConfirming(true); setError(""); return; }
    busy.current = true;
    setSaving(true);
    setError("");
    try {
      await cancelDocument(kind, number, { date, reason: reason.trim() });
      onCanceled();
    } catch (failure) {
      setError(errorMessage(failure));
      setConfirming(false);
    } finally {
      busy.current = false;
      setSaving(false);
    }
  };

  return <AppDialog open title={`Anular ${title}`} description={`Documento ${number}`} icon={<FiXCircle />} tone="danger" size="sm" closeDisabled={saving} onClose={onClose}
    footer={<div className="flex flex-wrap justify-end gap-2"><button type="button" className={buttonClass} disabled={saving} onClick={onClose}>Volver</button><button type="submit" form="cancel-document-form" className={dangerButtonClass} disabled={saving}>{saving ? "Anulando…" : confirming ? "Confirmar anulación" : "Anular"}</button></div>}>
    <form id="cancel-document-form" onSubmit={submit} className="space-y-3">
      <Field label="Fecha de anulación"><input type="date" className={inputClass} value={date} onChange={(event) => { setDate(event.target.value); setConfirming(false); }} required disabled={saving} /></Field>
      <Field label="Motivo" hint={`${reason.length}/100`}><textarea className={`${inputClass} min-h-20`} maxLength={100} value={reason} onChange={(event) => { setReason(event.target.value); setConfirming(false); }} disabled={saving} /></Field>
      {confirming ? <Notice tone="warning"><span className="inline-flex items-start gap-2"><FiAlertTriangle className="mt-0.5 shrink-0" aria-hidden="true" />La anulación revierte inventario y cuentas según el procedimiento del sistema anterior y no se puede deshacer.</span></Notice> : null}
      {error ? <Notice tone="error">{error}</Notice> : null}
    </form>
  </AppDialog>;
}
