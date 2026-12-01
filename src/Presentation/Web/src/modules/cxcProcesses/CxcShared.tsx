import { useState, type ReactNode } from "react";
import { FiPlus, FiTrash2 } from "react-icons/fi";
import { SearchableSelect, type SearchableSelectOption } from "@/components/ui/SearchableSelect";
import { searchCxcCustomers } from "@/modules/cxcReports/cxcReportsApi";
import { accountingError, accountingTotals, money, parseAmount } from "./cxcProcessLogic";
import { fromDraft, type AccountingDraft } from "./cxcForm";

export const inputClass =
  "min-h-11 w-full rounded-xl border border-border bg-background px-3 text-sm outline-none transition focus:border-primary focus:ring-2 focus:ring-primary/20 disabled:opacity-60";
export const buttonClass =
  "inline-flex min-h-11 items-center justify-center gap-2 rounded-xl border border-border bg-card px-4 text-sm font-medium hover:bg-muted disabled:opacity-50";
export const primaryClass =
  "inline-flex min-h-11 items-center justify-center gap-2 rounded-xl bg-primary px-4 text-sm font-semibold text-primary-foreground hover:opacity-90 disabled:opacity-50";

export function Field({ label, children, hint, wide }: { label: string; children: ReactNode; hint?: string; wide?: boolean }) {
  return <label className={`flex flex-col gap-1 text-sm ${wide ? "sm:col-span-2" : ""}`}>
    <span className="text-xs font-semibold uppercase tracking-wide text-muted-foreground">{label}</span>
    {children}
    {hint ? <span className="text-xs text-muted-foreground">{hint}</span> : null}
  </label>;
}

export function MoneyInput({ value, onChange, label, disabled }: { value: string; onChange: (value: string) => void; label: string; disabled?: boolean }) {
  const invalid = Number.isNaN(parseAmount(value)) || parseAmount(value) < 0;
  return <input aria-label={label} inputMode="decimal" className={`${inputClass} text-right tabular-nums ${invalid ? "border-red-400" : ""}`}
    value={value} disabled={disabled} onChange={(event) => onChange(event.target.value)} placeholder="0.00" />;
}

export function Panel({ title, children, action }: { title: string; children: ReactNode; action?: ReactNode }) {
  return <section className="rounded-2xl border border-border bg-card p-4 shadow-sm sm:p-5">
    <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
      <h2 className="text-sm font-semibold uppercase tracking-wide text-muted-foreground">{title}</h2>
      {action}
    </div>
    {children}
  </section>;
}

export function Alert({ children, tone = "error" }: { children: ReactNode; tone?: "error" | "info" | "success" }) {
  const styles = { error: "border-red-200 bg-red-50 text-red-800", info: "border-amber-200 bg-amber-50 text-amber-900",
    success: "border-emerald-200 bg-emerald-50 text-emerald-800" }[tone];
  return <p role={tone === "error" ? "alert" : "status"} className={`rounded-xl border px-4 py-3 text-sm ${styles}`}>{children}</p>;
}

/** Selección remota de cliente (maestro Duke_Comun) con SlimSelect y hoja móvil. */
export function CustomerPicker({ value, label = "Cliente", onChange, disabled }: {
  value: string; label?: string; onChange: (value: string, name: string) => void; disabled?: boolean;
}) {
  const [options, setOptions] = useState<SearchableSelectOption[]>([]);
  const search = async (text: string, signal?: AbortSignal) => {
    const customers = await searchCxcCustomers(text, signal);
    const next = customers.map((customer) => ({ value: String(customer.code), text: `${customer.code} · ${customer.name}`,
      sheetTitle: customer.name, sheetLines: [customer.rnc ? `RNC ${customer.rnc}` : `Código ${customer.code}`],
      disabled: customer.rawStatus !== 0 }));
    setOptions((current) => [...current.filter((option) => option.value === value), ...next.filter((option) => option.value !== value)]);
    return next;
  };
  return <SearchableSelect label={label} placeholder="Buscar cliente por nombre, código o RNC" value={value} options={options}
    disabled={disabled} searchOptions={search} sheet={{ title: "Seleccionar cliente" }}
    onChange={(next) => onChange(next, options.find((option) => option.value === next)?.sheetTitle ?? "")} />;
}

/** Codificación contable editable (pa_con_registros). Vacía = documento sin asiento. */
export function AccountingEditor({ lines, onChange, total, type, disabled }: {
  lines: AccountingDraft[]; onChange: (lines: AccountingDraft[]) => void; total: number; type: string; disabled?: boolean;
}) {
  const parsed = fromDraft(lines);
  const totals = accountingTotals(parsed);
  const error = accountingError(parsed, total);
  const update = (index: number, patch: Partial<AccountingDraft>) =>
    onChange(lines.map((line, position) => (position === index ? { ...line, ...patch } : line)));
  return <div className="flex flex-col gap-2">
    <p className="text-xs text-muted-foreground">Tipo de entrada <strong>{type || "—"}</strong>. Deje la tabla vacía para grabar sin asiento contable.</p>
    {lines.map((line, index) => <div key={index} className="grid grid-cols-[1fr_auto] gap-2 rounded-xl border border-border p-2 sm:grid-cols-[2fr_1fr_1fr_auto]">
      <input aria-label={`Cuenta ${index + 1}`} className={`${inputClass} col-span-2 sm:col-span-1`} value={line.account} disabled={disabled}
        placeholder="Cuenta (p. ej. 111.03.01)" onChange={(event) => update(index, { account: event.target.value })} />
      <MoneyInput label={`Débito ${index + 1}`} value={line.debit} disabled={disabled} onChange={(debit) => update(index, { debit })} />
      <MoneyInput label={`Crédito ${index + 1}`} value={line.credit} disabled={disabled} onChange={(credit) => update(index, { credit })} />
      <button type="button" className={buttonClass} aria-label={`Quitar línea ${index + 1}`} disabled={disabled}
        onClick={() => onChange(lines.filter((_, position) => position !== index))}><FiTrash2 /></button>
    </div>)}
    <div className="flex flex-wrap items-center justify-between gap-2">
      <button type="button" className={buttonClass} disabled={disabled}
        onClick={() => onChange([...lines, { account: "", debit: "", credit: "" }])}><FiPlus />Agregar cuenta</button>
      <span className="text-sm tabular-nums">Débitos {money.format(totals.debit)} · Créditos {money.format(totals.credit)}</span>
    </div>
    {error ? <Alert tone="info">{error}</Alert> : null}
  </div>;
}

export function TotalRow({ label, value, strong }: { label: string; value: number; strong?: boolean }) {
  return <div className={`flex justify-between gap-4 py-1 ${strong ? "border-t border-border pt-2 text-base font-semibold" : "text-sm text-muted-foreground"}`}>
    <span>{label}</span><span className="tabular-nums text-foreground">{money.format(value)}</span>
  </div>;
}
