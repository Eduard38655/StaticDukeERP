import type { ReactNode } from "react";
import type { IconType } from "react-icons";

interface NcfPanelProps {
  id: string;
  title: string;
  description?: string;
  icon?: IconType;
  toolbar?: ReactNode;
  busy?: boolean;
  children: ReactNode;
  footer?: ReactNode;
}

// Tarjeta estándar de las secciones NCF: cabecera con título y filtros, contenido y pie opcional.
export function NcfPanel({
  id,
  title,
  description,
  icon: Icon,
  toolbar,
  busy,
  children,
  footer,
}: NcfPanelProps) {
  return (
    <section
      aria-labelledby={id}
      aria-busy={busy}
      className="overflow-hidden rounded-2xl border border-border bg-card shadow-sm [&_button:not(:disabled)]:cursor-pointer"
    >
      <header className="flex flex-col gap-3 border-b border-border p-4 lg:flex-row lg:items-end lg:justify-between">
        <div className="flex min-w-0 items-center gap-3">
          {Icon ? (
            <span className="grid size-9 shrink-0 place-items-center rounded-xl bg-primary/10 text-primary">
              <Icon aria-hidden="true" />
            </span>
          ) : null}
          <div className="min-w-0">
            <h2 id={id} className="text-sm font-semibold text-foreground">
              {title}
            </h2>
            {description ? (
              <p className="mt-0.5 text-xs text-muted-foreground">{description}</p>
            ) : null}
          </div>
        </div>
        {toolbar}
      </header>
      {children}
      {footer}
    </section>
  );
}

export function NcfError({ message }: { message: string | null | undefined }) {
  return message ? (
    <p className="empleados-error m-4" role="alert">
      {message}
    </p>
  ) : null;
}

export function NcfNote({ children }: { children: ReactNode }) {
  return (
    <p
      className="m-4 rounded-xl border border-amber-300/60 bg-amber-50 px-4 py-3 text-[13px] leading-5 text-amber-800"
      role="note"
    >
      {children}
    </p>
  );
}

export function NcfEmptyRow({
  colSpan,
  loading,
  message,
}: {
  colSpan: number;
  loading: boolean;
  message: string;
}) {
  return (
    <tr>
      <td colSpan={colSpan} className="py-10 text-center text-sm text-muted-foreground">
        {loading ? "Cargando…" : message}
      </td>
    </tr>
  );
}
