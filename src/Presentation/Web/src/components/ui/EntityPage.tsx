import type { FormEvent, ReactNode } from "react";
import { FiSearch } from "react-icons/fi";
import { PageHeader } from "@/components/ui/PageHeader";

interface EntityPageProps {
  context: string;
  title: string;
  description: string;
  /** null mientras carga la primera página: muestra «Cargando…» en vez de un «0» falso (QA-UI-018). */
  count: number | null;
  countLabel: string;
  search: string;
  searchPlaceholder: string;
  onSearch: (value: string) => void;
  action?: ReactNode;
  children: ReactNode;
  footer?: ReactNode;
  compactTitle?: boolean;
}

export function EntityPage({
  context,
  title,
  description,
  count,
  countLabel,
  search,
  searchPlaceholder,
  onSearch,
  action,
  children,
  footer,
}: EntityPageProps) {
  const submitSearch = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
  };

  return (
    <section
      className="space-y-4 [&_button:not(:disabled)]:cursor-pointer"
      aria-labelledby={`${title.toLowerCase().replaceAll(" ", "-")}-title`}
    >
      <PageHeader
        id={`${title.toLowerCase().replaceAll(" ", "-")}-title`}
        context={context}
        title={title}
        description={description}
        action={
          action ? (
            // «Nuevo …» y demás acciones de cabecera: 44 px en táctil sin tocar cada pantalla (QA-UI-011).
            <div className="flex shrink-0 flex-wrap items-center gap-2 pointer-coarse:[&_a]:min-h-11 pointer-coarse:[&_button]:min-h-11">
              {action}
            </div>
          ) : undefined
        }
      />

      <div className="overflow-hidden rounded-2xl border border-border bg-card shadow-sm">
        <div className="flex flex-col gap-3 border-b border-border p-4 sm:flex-row sm:items-center sm:justify-between">
          <form className="w-full max-w-md" onSubmit={submitSearch} role="search">
            <label className="relative block">
              <span className="sr-only">{searchPlaceholder}</span>
              <FiSearch
                className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
                aria-hidden="true"
              />
              <input
                type="text"
                value={search}
                onChange={(event) => onSearch(event.target.value)}
                placeholder={searchPlaceholder}
                className="h-10 w-full rounded-xl border border-border bg-background pl-10 text-sm outline-none transition placeholder:text-muted-foreground focus:border-primary focus:ring-2 focus:ring-primary/15"
              />
            </label>
          </form>
          <p className="shrink-0 text-sm text-muted-foreground">
            {count === null ? (
              <span role="status">Cargando…</span>
            ) : (
              <>
                <span className="font-semibold text-foreground">{count}</span>{" "}
                {countLabel}
              </>
            )}
          </p>
        </div>

        <div className="overflow-x-auto">{children}</div>
        {footer}
      </div>
    </section>
  );
}
