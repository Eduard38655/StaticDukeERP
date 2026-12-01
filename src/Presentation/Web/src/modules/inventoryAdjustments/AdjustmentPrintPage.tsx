import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useState } from "react";
import { Link, useSearchParams, useParams } from "react-router-dom";
import { FiArrowLeft, FiPrinter } from "react-icons/fi";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { getAdjustmentForPrint, type AdjustmentDocument } from "./adjustmentApi";
import { AdjustmentDocumentContent } from "./AdjustmentDocumentContent";
import "./adjustmentPrint.css";

export default function AdjustmentPrintPage() {
  const { number = "" } = useParams<{ number: string }>();
  const [params, setParams] = useSearchParams();
  const requested = params.get("format");
  const format = requested === "ticket" || requested === "full" ? requested : "half";
  const [result, setResult] = useState<{ number: string; document: AdjustmentDocument | null; error: string } | null>(null);
  const document = result?.number === number ? result.document : null;
  const error = result?.number === number ? result.error : "";
  const loading = result?.number !== number;
  useEffect(() => {
    const controller = new AbortController();
    getAdjustmentForPrint(number, controller.signal).then((document) => setResult({ number, document, error: "" }))
      .catch((failure: unknown) => { if (!controller.signal.aborted) setResult({ number, document: null, error: failure instanceof Error ? failure.message : "No se pudo cargar el ajuste." }); });
    return () => controller.abort();
  }, [number]);
  useEffect(() => {
    window.document.body.classList.add("printing-adjustment");
    return () => window.document.body.classList.remove("printing-adjustment");
  }, []);
  return <section className="mx-auto flex max-w-4xl flex-col gap-5 p-4">
    <div className="flex flex-wrap items-center justify-between gap-3 print:hidden"><Link to="/inventario/ajustes" className="inline-flex items-center gap-2 rounded-lg border border-border bg-card px-3 py-2 text-sm"><FiArrowLeft />Volver a ajustes</Link><div className="min-w-52"><SearchableSelect label="Formato de impresión" value={format} onChange={(value) => setParams({ format: value })} placeholder="Formato" options={[{ value: "half", text: "Media página" }, { value: "ticket", text: "Punto de ventas · 80 mm" }, { value: "full", text: "Página completa" }]} /></div><Access capability="print"><button type="button" disabled={!document} onClick={() => window.print()} className="inline-flex items-center gap-2 rounded-lg bg-primary px-4 py-2 text-sm font-semibold text-primary-foreground disabled:opacity-50"><FiPrinter />Imprimir / Guardar PDF</button></Access></div>
    {loading ? <p role="status">Cargando ajuste…</p> : null}
    {error ? <p role="alert" className="rounded-lg border border-red-200 bg-red-50 p-4 text-red-800">{error}</p> : null}
    {document ? <article className={`adjustment-print adjustment-print-${format} mx-auto w-full rounded-xl border border-border bg-card p-6 shadow-sm`}><AdjustmentDocumentContent document={document} compact={format === "ticket"} /></article> : null}
    <style>{`@media print { @page { size: ${format === "ticket" ? "80mm 297mm" : format === "half" ? "216mm 140mm" : "letter portrait"}; margin: ${format === "ticket" ? "3mm" : format === "half" ? "7mm" : "10mm"}; } }`}</style>
  </section>;
}
