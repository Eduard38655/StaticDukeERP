import type { ReactNode } from "react";
import { FiAlertCircle, FiInbox, FiLoader } from "react-icons/fi";

export const inputClass =
  "h-11 w-full rounded-xl border border-border bg-background px-3 text-sm text-foreground outline-none transition focus:border-primary focus:ring-2 focus:ring-primary/20 disabled:opacity-60";

export const primaryButton =
  "inline-flex h-11 items-center justify-center gap-2 rounded-xl bg-primary px-4 text-sm font-semibold text-primary-foreground shadow-sm transition hover:opacity-90 disabled:cursor-not-allowed disabled:opacity-60";

export const secondaryButton =
  "inline-flex h-11 items-center justify-center gap-2 rounded-xl border border-border bg-card px-4 text-sm font-medium text-foreground transition hover:bg-muted disabled:cursor-not-allowed disabled:opacity-60";

export const iconButton =
  "grid size-10 shrink-0 place-items-center rounded-lg border border-border text-muted-foreground transition hover:border-primary/30 hover:bg-primary/5 hover:text-primary active:bg-primary/10 disabled:opacity-50 pointer-coarse:size-11";

export function Card({ children, className = "" }: { children: ReactNode; className?: string }) {
  return <div className={`overflow-hidden rounded-2xl border border-border bg-card shadow-sm ${className}`}>{children}</div>;
}

export function Field({ label, children, hint }: { label: string; children: ReactNode; hint?: string }) {
  return (
    <label className="grid gap-1.5 text-sm">
      <span className="font-medium text-foreground">{label}</span>
      {children}
      {hint ? <span className="text-xs text-muted-foreground">{hint}</span> : null}
    </label>
  );
}

export function Loading({ text = "Cargando…" }: { text?: string }) {
  return (
    <p className="flex items-center justify-center gap-2 px-4 py-10 text-sm text-muted-foreground" role="status">
      <FiLoader className="size-4 animate-spin" aria-hidden="true" /> {text}
    </p>
  );
}

export function Empty({ text }: { text: string }) {
  return (
    <p className="flex flex-col items-center gap-2 px-4 py-10 text-center text-sm text-muted-foreground">
      <FiInbox className="size-6" aria-hidden="true" /> {text}
    </p>
  );
}

export function ErrorBox({ message, onRetry }: { message: string | null; onRetry?: () => void }) {
  if (!message) return null;
  return (
    <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl bg-red-50 px-4 py-3 text-sm text-destructive" role="alert">
      <span className="flex items-center gap-2">
        <FiAlertCircle aria-hidden="true" /> {message}
      </span>
      {onRetry ? (
        <button type="button" className="font-semibold underline" onClick={onRetry}>
          Reintentar
        </button>
      ) : null}
    </div>
  );
}

export function SuccessBox({ message }: { message: string | null }) {
  if (!message) return null;
  return (
    <p className="rounded-xl bg-emerald-50 px-4 py-3 text-sm text-emerald-800" role="status">
      {message}
    </p>
  );
}

export function EstadoBadge({ nulo }: { nulo: number }) {
  return nulo === 0 ? (
    <span className="rounded-full bg-emerald-50 px-2.5 py-1 text-xs font-medium text-emerald-700">Activo</span>
  ) : (
    <span className="rounded-full bg-slate-100 px-2.5 py-1 text-xs font-medium text-slate-600">Anulado</span>
  );
}
