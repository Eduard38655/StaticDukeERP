import { useEffect, useRef, useState, type FormEvent } from "react";
import { FiAlertTriangle, FiRefreshCw } from "react-icons/fi";
import { useAccess } from "@/modules/security/useAccess";
import { ErrorApi } from "@/lib/http";
import { formatDocumentDate } from "@/modules/documentHistory/documentHistoryFormatting";
import { cancelOperationalDocument, getCancellationReview, type CancellationKind, type CancellationReview } from "./cancellationApi";

const buttonClass = "inline-flex min-h-11 items-center justify-center gap-2 rounded-lg border border-border bg-card px-4 py-2 text-sm font-medium hover:bg-muted focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary disabled:cursor-not-allowed disabled:opacity-50";
const inputClass = "min-h-11 w-full rounded-lg border border-border bg-background px-3 py-2 text-sm outline-none focus:border-primary focus:ring-2 focus:ring-primary/15 disabled:opacity-60";
const failureMessage = (error: unknown) => error instanceof Error ? error.message : "No se pudo completar la operación.";

function today() {
  const parts = new Intl.DateTimeFormat("en", { timeZone: "America/Santo_Domingo", year: "numeric", month: "2-digit", day: "2-digit" }).formatToParts(new Date());
  return ["year", "month", "day"].map((type) => parts.find((part) => part.type === type)?.value).join("-");
}

interface DocumentCancellationProps {
  kind: CancellationKind;
  number: string;
  onCanceled: () => void;
  onBusyChange: (busy: boolean) => void;
}

export function DocumentCancellation({ kind, number, onCanceled, onBusyChange }: DocumentCancellationProps) {
  const allowed = useAccess(kind === "purchaseOrders" ? 12 : 101, "cancel");
  const [review, setReview] = useState<CancellationReview | null>(null);
  const [reviewing, setReviewing] = useState(true);
  const [reviewError, setReviewError] = useState("");
  const [reviewVersion, setReviewVersion] = useState(0);
  const [date, setDate] = useState(today);
  const [reason, setReason] = useState("");
  const [confirming, setConfirming] = useState(false);
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState("");
  const [needsReview, setNeedsReview] = useState(false);
  const busyRef = useRef(false);
  const mountedRef = useRef(true);
  const submissionRef = useRef<AbortController | null>(null);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      submissionRef.current?.abort();
      onBusyChange(false);
    };
  }, [onBusyChange]);

  useEffect(() => {
    if (!allowed) return;
    const controller = new AbortController();
    getCancellationReview(kind, number, controller.signal).then((result) => {
      if (controller.signal.aborted) return;
      if (result.number !== number) throw new Error("La revisión no corresponde al documento abierto. Vuelve a consultar el documento.");
      setReview(result);
      setNeedsReview(false);
    }).catch((failure: unknown) => { if (!controller.signal.aborted) setReviewError(failureMessage(failure)); })
      .finally(() => { if (!controller.signal.aborted) setReviewing(false); });
    return () => controller.abort();
  }, [allowed, kind, number, reviewVersion]);

  const refreshReview = () => {
    if (busyRef.current) return;
    setReview(null);
    setReviewError("");
    setSaveError("");
    setReviewing(true);
    setConfirming(false);
    setReviewVersion((value) => value + 1);
  };

  const branchId = review?.branchId;
  const eligible = Boolean(review?.canCancel && branchId !== null && branchId !== undefined && branchId >= 1 && branchId <= (kind === "purchaseOrders" ? 255 : 32767));
  const blocked = saving || reviewing || needsReview || !eligible;

  const prepareConfirmation = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (blocked || busyRef.current) return;
    if (!reason.trim()) { setSaveError("Escribe el motivo de la anulación."); return; }
    setSaveError("");
    setConfirming(true);
  };

  const confirmCancellation = async () => {
    if (busyRef.current || blocked || !confirming || !review || branchId == null || !reason.trim()) return;
    busyRef.current = true;
    setSaving(true);
    setSaveError("");
    onBusyChange(true);
    const controller = new AbortController();
    submissionRef.current = controller;
    try {
      await cancelOperationalDocument(kind, number, {
        date, reason: reason.trim(), expectedFingerprint: review.fingerprint, expectedBranchId: branchId,
      }, controller.signal);
      if (!mountedRef.current) return;
      setConfirming(false);
      setNeedsReview(true);
      onCanceled();
    } catch (failure) {
      if (!mountedRef.current) return;
      const conflict = failure instanceof ErrorApi && failure.status === 409;
      setSaveError(`${failureMessage(failure)} ${conflict ? "Revisa el estado actualizado y vuelve a confirmar si aún corresponde anular." : "Revisa el estado actualizado antes de intentarlo de nuevo."}`);
      setNeedsReview(true);
      setConfirming(false);
    } finally {
      busyRef.current = false;
      submissionRef.current = null;
      if (mountedRef.current) {
        setSaving(false);
        onBusyChange(false);
      }
    }
  };

  if (!allowed) return null;
  return <section className="space-y-3 rounded-xl border border-border bg-muted/20 p-4" aria-labelledby={`${kind}-cancellation-title`} aria-busy={saving || reviewing}>
    <h3 id={`${kind}-cancellation-title`} className="text-sm font-semibold">Anulación del documento</h3>
    {reviewing ? <p role="status" className="text-sm text-muted-foreground">Revisando si este documento se puede anular…</p> : reviewError ? <div className="space-y-3"><p role="alert" className="text-sm text-red-600">{reviewError}</p><button type="button" className={buttonClass} onClick={refreshReview}><FiRefreshCw aria-hidden="true" />Reintentar revisión</button></div> : <>
      {!eligible && !needsReview ? <p className="text-sm text-muted-foreground">{review?.reason || "Este documento no se puede anular. Vuelve a consultar su estado."}</p> : null}
      {saveError ? <p role="alert" className="text-sm text-red-600">{saveError}</p> : null}
      {needsReview ? <button type="button" className={buttonClass} disabled={saving} onClick={refreshReview}><FiRefreshCw aria-hidden="true" />Revisar estado actualizado</button> : null}
      {eligible || needsReview ? <form onSubmit={prepareConfirmation} className="space-y-4" aria-label="Anular documento">
        {kind === "cashReconciliation" ? <div className="space-y-2 rounded-lg border border-amber-300 bg-amber-50 p-3 text-sm text-amber-950"><p className="flex items-start gap-2"><FiAlertTriangle className="mt-0.5 shrink-0" aria-hidden="true" />Anular reabre los documentos asociados en ambas empresas.</p>{review && "affectedDocuments" in review ? <ul className="ml-6 list-disc space-y-1">{review.affectedDocuments.map((source) => <li key={source.source}>{source.source}: {source.count} {source.count === 1 ? "documento" : "documentos"}</li>)}</ul> : null}</div> : null}
        <div className="grid gap-3 sm:grid-cols-[minmax(9rem,1fr)_minmax(0,2fr)]">
          <label className="grid gap-1.5 text-xs font-medium">Fecha de anulación<input type="date" required min="1753-01-01" max="9999-12-31" value={date} disabled={saving || confirming} onChange={(event) => setDate(event.target.value)} className={inputClass} /></label>
          <label className="grid gap-1.5 text-xs font-medium">Motivo<textarea required maxLength={100} rows={2} value={reason} disabled={saving || confirming} onChange={(event) => setReason(event.target.value)} className={inputClass} placeholder="Describe por qué se anula" /></label>
        </div>
        {confirming ? <div className="space-y-3 rounded-lg border border-red-200 bg-red-50 p-3 text-sm text-red-950">
          <p>Vas a anular el documento <strong className="break-all">{number}</strong> con fecha {formatDocumentDate(date)}.</p>
          <p className="break-words"><strong>Motivo:</strong> {reason.trim()}</p>
          <div className="flex flex-wrap gap-2"><button type="button" className={`${buttonClass} border-transparent bg-red-700 text-white hover:bg-red-800`} disabled={blocked} onClick={() => void confirmCancellation()}>{saving ? "Anulando…" : "Confirmar anulación"}</button><button type="button" className={buttonClass} disabled={saving} onClick={() => setConfirming(false)}>Volver a editar</button></div>
        </div> : <button type="submit" className={buttonClass} disabled={blocked}>Revisar anulación</button>}
      </form> : null}
    </>}
  </section>;
}
