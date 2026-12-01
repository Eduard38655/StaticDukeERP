import type { ReactNode } from "react";

// =========================================================
// BARRA DE ACCIÓN INFERIOR FIJA (QA-UI-010)
// Mismo patrón que la barra de la pre-factura: total (o un resumen corto) a la izquierda y la acción
// primaria a la derecha, pegada al pie de <main> mientras se recorre el formulario. En escritorio
// alto con ratón vuelve a ser un pie normal (ver .action-bar en index.css).
//
// Para que se quede pegada debe ser hija directa del contenedor alto de la página (el <form> o la
// <section> principal), no de una tarjeta pequeña: `position: sticky` solo pega dentro de su padre.
// =========================================================

interface ActionBarProps {
  /** Rótulo pequeño sobre el valor (p. ej. «Total · 3 productos»). */
  label?: ReactNode;
  /** Valor destacado (p. ej. el total formateado). */
  value?: ReactNode;
  /** Botones; el primario debería llevar la clase `action-bar-primary`. */
  children: ReactNode;
  /** En escritorio, ocultar el resumen y dejar solo los botones alineados a la derecha. */
  desktop?: "full" | "actions-only";
  className?: string;
  "aria-label"?: string;
}

export function ActionBar({ label, value, children, desktop = "full", className, ...rest }: ActionBarProps) {
  const hasSummary = label !== undefined || value !== undefined;
  return (
    <div
      className={`action-bar ${hasSummary ? "" : "justify-end"} ${className ?? ""}`}
      data-desktop={desktop}
      role="region"
      aria-label={rest["aria-label"] ?? "Acciones"}
    >
      {hasSummary ? (
        <div className="action-bar-summary min-w-0">
          {label !== undefined ? (
            <p className="text-[10px] font-bold uppercase tracking-[.14em] text-muted-foreground">{label}</p>
          ) : null}
          {value !== undefined ? (
            <strong className="block truncate text-xl font-bold tabular-nums tracking-tight">{value}</strong>
          ) : null}
        </div>
      ) : null}
      <div className="action-bar-actions">{children}</div>
    </div>
  );
}

/** Prefijo de atajo de teclado («F10 · ») que se oculta en pantallas táctiles sin teclado (QA-UI-019). */
export function KbdHint({ children }: { children: ReactNode }) {
  return <span className="kbd-hint">{children}</span>;
}
