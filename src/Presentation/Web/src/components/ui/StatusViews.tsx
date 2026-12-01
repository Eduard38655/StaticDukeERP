import { ErrorApi } from "@/lib/http";
import { useState, type ReactNode } from "react";
import { FiAlertTriangle, FiCopy, FiRefreshCw } from "react-icons/fi";

// =========================================================
// ESTADOS COMUNES DE PANTALLA: error con Reintentar y código de seguimiento (QA-UI-003),
// carga con esqueleto en vez de un «no hay datos» falso (QA-UI-018) y carga de ruta (QA-UI-006).
// =========================================================

function errorText(error: unknown, fallback: string): string {
  if (typeof error === "string") return error;
  return error instanceof Error && error.message ? error.message : fallback;
}

interface ErrorNoticeProps {
  error: unknown;
  /** Texto si el error no trae mensaje. */
  fallback?: string;
  /** Frase previa en negrita (p. ej. «No se pudo actualizar; se muestran los últimos datos»). */
  title?: string;
  onRetry?: () => void;
  retrying?: boolean;
  className?: string;
}

export function ErrorNotice({ error, fallback = "No se pudo completar la operación.", title, onRetry, retrying = false, className }: ErrorNoticeProps) {
  const [copied, setCopied] = useState(false);
  const traceId = error instanceof ErrorApi ? error.traceId : undefined;
  const canRetry = onRetry && (!(error instanceof ErrorApi) || error.reintentable || error.status === 0);

  const copy = () => {
    if (!traceId) return;
    void navigator.clipboard?.writeText(traceId).then(() => {
      setCopied(true);
      window.setTimeout(() => setCopied(false), 2000);
    }).catch(() => undefined);
  };

  return (
    <div role="alert" className={`flex flex-col gap-3 rounded-xl border border-red-100 bg-red-50 px-4 py-3 text-sm text-destructive sm:flex-row sm:items-center sm:justify-between ${className ?? ""}`}>
      <div className="flex min-w-0 items-start gap-2.5">
        <FiAlertTriangle className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
        <div className="min-w-0">
          {title ? <p className="font-semibold">{title}</p> : null}
          <p className={title ? "" : "font-medium"}>{errorText(error, fallback)}</p>
          {traceId ? (
            <p className="mt-1 flex flex-wrap items-center gap-1.5 text-xs text-red-700/80">
              Código de seguimiento: <code className="select-all break-all rounded bg-white/70 px-1.5 py-0.5 font-mono">{traceId}</code>
              <button type="button" onClick={copy} className="tap-target inline-flex items-center gap-1 rounded-md px-1.5 py-0.5 font-semibold hover:bg-white/60" aria-label="Copiar código de seguimiento">
                <FiCopy className="size-3.5" aria-hidden="true" />{copied ? "Copiado" : "Copiar"}
              </button>
            </p>
          ) : null}
        </div>
      </div>
      {canRetry ? (
        <button type="button" onClick={onRetry} disabled={retrying} className="btn btn-secondary btn-sm shrink-0 self-start text-foreground sm:self-auto">
          <FiRefreshCw className={`size-4 ${retrying ? "icon-spin" : ""}`} aria-hidden="true" />
          {retrying ? "Reintentando..." : "Reintentar"}
        </button>
      ) : null}
    </div>
  );
}

/** Filas de esqueleto mientras carga un listado. `label` se anuncia a lectores de pantalla. */
export function ListSkeleton({ rows = 5, label = "Cargando..." }: { rows?: number; label?: string }) {
  return (
    <div role="status" aria-live="polite" className="grid gap-2.5 p-4">
      <span className="sr-only">{label}</span>
      {Array.from({ length: rows }, (_, index) => (
        <div key={index} className="flex items-center gap-3" aria-hidden="true">
          <div className="skeleton size-9 shrink-0 rounded-full" />
          <div className="grid flex-1 gap-1.5">
            <div className="skeleton h-3.5" style={{ width: `${70 - (index % 3) * 12}%` }} />
            <div className="skeleton h-3 w-1/3" />
          </div>
        </div>
      ))}
    </div>
  );
}

/** Contenido de <main> mientras llega el chunk de una ruta: barra de progreso y esqueleto de página. */
export function RouteFallback() {
  return (
    <div role="status" aria-live="polite" className="grid gap-4">
      <span className="sr-only">Cargando pantalla...</span>
      <div className="route-progress rounded-full" aria-hidden="true" />
      <div className="rounded-2xl border border-border bg-card p-4 sm:p-5" aria-hidden="true">
        <div className="skeleton h-2.5 w-28" />
        <div className="skeleton mt-3 h-6 w-2/3 max-w-sm" />
        <div className="skeleton mt-2 h-3.5 w-5/6 max-w-lg" />
      </div>
      <div className="rounded-2xl border border-border bg-card" aria-hidden="true">
        <ListSkeleton rows={6} label="" />
      </div>
    </div>
  );
}

/** Pantalla completa (sin shell) mientras se verifica la sesión al arrancar. */
export function FullScreenStatus({ children }: { children: ReactNode }) {
  return (
    <div className="grid min-h-dvh place-items-center bg-background px-6 text-center">
      <div className="grid justify-items-center gap-4">
        <span aria-hidden="true" className="grid size-12 place-items-center rounded-2xl bg-[#6567ed] text-xl font-bold text-white shadow-lg shadow-[#6567ed]/25">D</span>
        {children}
      </div>
    </div>
  );
}
