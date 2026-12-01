import type { ReactNode } from "react";

export function DocumentField({ label, children }: { label: string; children: ReactNode }) {
  return <div className="min-w-0"><dt className="text-xs text-muted-foreground">{label}</dt><dd className="mt-1 break-words text-sm font-medium text-foreground">{children ?? "—"}</dd></div>;
}
