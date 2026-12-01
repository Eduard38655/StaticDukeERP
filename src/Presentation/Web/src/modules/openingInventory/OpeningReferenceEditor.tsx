import { useEffect, useRef, useState, type FormEvent } from "react";
import { useAccess } from "@/modules/security/useAccess";
import { getOpeningReferenceReview, updateOpeningReference, type OpeningReferenceReview } from "./openingReferenceApi";

const buttonClass = "inline-flex min-h-11 items-center justify-center rounded-lg border border-border bg-card px-4 py-2 text-sm font-medium hover:bg-muted focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary disabled:cursor-not-allowed disabled:opacity-50";
const message = (error: unknown) => error instanceof Error ? error.message : "No se pudo completar la operación.";

export function OpeningReferenceEditor({ number, onSaved, onBusyChange }: {
  number: string; onSaved: () => void; onBusyChange: (busy: boolean) => void;
}) {
  const allowed = useAccess(15, "modify");
  const [review, setReview] = useState<OpeningReferenceReview | null>(null);
  const [reference, setReference] = useState("");
  const [revision, setRevision] = useState(0);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [needsReview, setNeedsReview] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const [saving, setSaving] = useState(false);
  const initialized = useRef(false);
  const busy = useRef(false);
  const mounted = useRef(true);
  const submission = useRef<AbortController | null>(null);

  useEffect(() => {
    mounted.current = true;
    return () => { mounted.current = false; submission.current?.abort(); onBusyChange(false); };
  }, [onBusyChange]);
  useEffect(() => {
    if (!allowed) return;
    const controller = new AbortController();
    getOpeningReferenceReview(number, controller.signal).then((value) => {
      if (controller.signal.aborted) return;
      if (value.number !== number) throw new Error("La revisión no corresponde al documento abierto.");
      setReview(value);
      if (!initialized.current) { setReference(value.reference ?? ""); initialized.current = true; }
      setNeedsReview(false);
    }).catch((failure: unknown) => { if (!controller.signal.aborted) setError(message(failure)); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [allowed, number, revision]);

  const refresh = () => {
    if (busy.current) return;
    setError(""); setReview(null); setLoading(true); setConfirming(false); setRevision((value) => value + 1);
  };
  const prepare = (event: FormEvent) => {
    event.preventDefault();
    if (!review?.canEdit || loading || saving || needsReview || reference.length > 50 || busy.current) return;
    setError(""); setConfirming(true);
  };
  const save = async () => {
    if (busy.current || !confirming || !review?.canEdit || loading || saving || needsReview) return;
    busy.current = true; setSaving(true); onBusyChange(true);
    const controller = new AbortController(); submission.current = controller;
    try {
      const saved = await updateOpeningReference(number, { reference, expectedFingerprint: review.fingerprint }, controller.signal);
      if (!mounted.current) return;
      if (saved.number !== number || saved.reference !== reference) throw new Error("El resultado del guardado no coincide. Revisa el estado actualizado.");
      setConfirming(false); setNeedsReview(true); onSaved();
    } catch (failure) {
      if (mounted.current) { setError(`${message(failure)} Revisa el estado actualizado antes de volver a confirmar.`); setNeedsReview(true); setConfirming(false); }
    } finally {
      busy.current = false; submission.current = null;
      if (mounted.current) { setSaving(false); onBusyChange(false); }
    }
  };

  if (!allowed) return null;
  return <section aria-label="Editar referencia del inventario" aria-busy={loading || saving} className="space-y-3 rounded-xl border border-border bg-muted/20 p-4">
    <h3 className="text-sm font-semibold">Referencia del inventario</h3>
    {loading ? <p role="status" className="text-sm text-muted-foreground">Revisando el documento…</p> : <>
      {error ? <p role="alert" className="text-sm text-red-600">{error}</p> : null}
      {needsReview || !review ? <button type="button" className={buttonClass} disabled={saving} onClick={refresh}>Revisar estado actualizado</button> : null}
      {review ? <p className="break-words text-xs text-muted-foreground">Referencia guardada: <span className="font-medium text-foreground">{review.reference || "(vacía)"}</span></p> : null}
      {review && !review.canEdit ? <p className="text-sm text-muted-foreground">{review.reason || "Este documento no permite editar su referencia."}</p> : null}
      {review?.canEdit || needsReview ? <form onSubmit={prepare} className="space-y-3">
        <p className="text-xs text-muted-foreground">Este cambio conserva la fecha, el almacén y todos los renglones guardados.</p>
        <label className="grid gap-1.5 text-xs font-medium">Nueva referencia<input value={reference} maxLength={50} disabled={saving || confirming} onChange={(event) => setReference(event.target.value)} className="min-h-11 w-full rounded-lg border border-border bg-background px-3 text-sm focus:outline-2 focus:outline-primary" /></label>
        {confirming ? <div className="space-y-3 rounded-lg border border-border bg-card p-3 text-sm"><p>Guardar la referencia <strong className="break-all">{reference || "(vacía)"}</strong> en el documento <strong>{number}</strong>.</p><div className="flex flex-wrap gap-2"><button type="button" className={buttonClass} disabled={saving || needsReview} onClick={() => void save()}>{saving ? "Guardando…" : "Confirmar referencia"}</button><button type="button" className={buttonClass} disabled={saving} onClick={() => setConfirming(false)}>Volver a editar</button></div></div>
          : <button type="submit" className={buttonClass} disabled={saving || needsReview || !review?.canEdit || reference === review.reference}>Revisar cambio de referencia</button>}
      </form> : null}
    </>}
  </section>;
}
