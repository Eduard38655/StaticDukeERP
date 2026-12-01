import type { ReactNode } from "react";

interface PageHeaderProps {
  id: string;
  context: string;
  title: string;
  description: string;
  action?: ReactNode;
}

export function PageHeader({
  id,
  context,
  title,
  description,
  action,
}: PageHeaderProps) {
  return (
    <header className="flex flex-col gap-2 rounded-2xl border border-border bg-card px-4 py-3 shadow-[0_8px_24px_rgba(23,32,51,0.05)] sm:flex-row sm:items-center sm:justify-between sm:px-5">
      <div className="min-w-0">
        <p className="flex items-center gap-2 text-[10px] font-semibold uppercase tracking-[0.16em] text-primary">
          <span className="size-1.5 shrink-0 rounded-full bg-primary" aria-hidden="true" />
          {context}
        </p>
        <h1
          id={id}
          className="mt-1 text-xl font-semibold tracking-[-0.03em] text-foreground sm:text-[1.4rem]"
        >
          {title}
        </h1>
        <p className="mt-0.5 max-w-2xl text-[13px] leading-5 text-muted-foreground">
          {description}
        </p>
      </div>
      {action}
    </header>
  );
}
