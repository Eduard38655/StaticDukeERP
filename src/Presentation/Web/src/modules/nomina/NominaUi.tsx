import type { ReactNode } from "react";
import { FiAlertTriangle, FiRefreshCw } from "react-icons/fi";

export const inputClass =
  "h-11 w-full rounded-xl border border-border bg-background px-3 text-sm outline-none transition focus:border-primary focus:ring-2 focus:ring-primary/15 disabled:opacity-60";
export const tableClass =
  "w-full text-sm [&_td]:border-b [&_td]:border-border [&_td]:px-3 [&_td]:py-2 [&_th]:bg-muted/60 [&_th]:px-3 [&_th]:py-2 [&_th]:text-left [&_th]:text-xs [&_th]:font-semibold [&_th]:uppercase [&_th]:tracking-wide [&_th]:text-muted-foreground";
export const botonPrimario =
  "inline-flex min-h-11 items-center justify-center gap-2 rounded-xl bg-primary px-4 text-sm font-semibold text-primary-foreground shadow-sm transition hover:opacity-90 disabled:cursor-not-allowed disabled:opacity-50";
export const botonSecundario =
  "inline-flex min-h-11 items-center justify-center gap-2 rounded-xl border border-border bg-card px-4 text-sm font-semibold text-foreground transition hover:bg-muted disabled:cursor-not-allowed disabled:opacity-50";

export function Seccion({ titulo, descripcion, accion, children }: { titulo: string; descripcion?: string; accion?: ReactNode; children: ReactNode }) {
  return (
    <section className="min-w-0 space-y-4 rounded-2xl border border-border bg-card p-4 shadow-sm sm:p-5">
      <header className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
        <div className="min-w-0">
          <h2 className="text-lg font-semibold tracking-tight">{titulo}</h2>
          {descripcion ? <p className="mt-0.5 text-sm text-muted-foreground">{descripcion}</p> : null}
        </div>
        {accion}
      </header>
      {children}
    </section>
  );
}

export function Campo({ etiqueta, children, ayuda }: { etiqueta: string; children: ReactNode; ayuda?: string }) {
  return (
    <label className="flex min-w-0 flex-col gap-1.5 text-sm">
      <span className="font-medium text-foreground">{etiqueta}</span>
      {children}
      {ayuda ? <span className="text-xs text-muted-foreground">{ayuda}</span> : null}
    </label>
  );
}

export function Interruptor({ etiqueta, valor, onChange, disabled }: { etiqueta: string; valor: boolean; onChange: (valor: boolean) => void; disabled?: boolean }) {
  return (
    <label className="flex min-h-11 items-center gap-3 rounded-xl border border-border px-3 text-sm">
      <input type="checkbox" className="size-5 accent-[var(--color-primary)]" checked={valor} disabled={disabled} onChange={(event) => onChange(event.target.checked)} />
      {etiqueta}
    </label>
  );
}

export function EstadoCarga({ cargando, error, vacio, onReintentar, mensajeVacio = "No hay registros." }: {
  cargando: boolean;
  error: string | null;
  vacio?: boolean;
  onReintentar?: () => void;
  mensajeVacio?: string;
}) {
  if (cargando) return <p className="py-6 text-center text-sm text-muted-foreground" role="status">Cargando…</p>;
  if (error) {
    return (
      <div role="alert" className="flex flex-col items-start gap-3 rounded-xl border border-destructive/30 bg-destructive/5 p-4 text-sm text-destructive sm:flex-row sm:items-center sm:justify-between">
        <span className="flex items-center gap-2"><FiAlertTriangle aria-hidden="true" /> {error}</span>
        {onReintentar ? <button type="button" className={botonSecundario} onClick={onReintentar}><FiRefreshCw aria-hidden="true" /> Reintentar</button> : null}
      </div>
    );
  }
  if (vacio) return <p className="py-6 text-center text-sm text-muted-foreground">{mensajeVacio}</p>;
  return null;
}

export function Aviso({ tono = "info", children }: { tono?: "info" | "warning" | "danger" | "success"; children: ReactNode }) {
  const estilos = {
    info: "border-sky-300 bg-sky-50 text-sky-950",
    warning: "border-amber-300 bg-amber-50 text-amber-950",
    danger: "border-red-300 bg-red-50 text-red-950",
    success: "border-emerald-300 bg-emerald-50 text-emerald-950",
  }[tono];
  return <div role={tono === "danger" ? "alert" : "status"} className={`rounded-xl border p-3 text-sm ${estilos}`}>{children}</div>;
}
