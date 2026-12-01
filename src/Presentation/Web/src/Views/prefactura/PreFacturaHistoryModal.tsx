import { useEffect, useState, type FormEvent, type ReactNode } from "react";
import { FiArrowLeft, FiCalendar, FiClock, FiDownload, FiHash, FiSearch, FiTool, FiTruck, FiUser, FiX } from "react-icons/fi";
import {
  getPreInvoiceHistory, getPreInvoiceHistoryInvoice,
  type PreInvoiceHistory, type PreInvoiceHistoryFilters, type PreInvoiceHistorySummary,
} from "@/modules/preInvoices/preInvoiceApi";
import { Stat, TotalRow, isRequestCanceled, message, money, number } from "../facturas/components/facturacionShared";
import Pagination from "../clientes/Pagination";

export type HistoryMode = "plate" | "client" | "model";

/** Atajos que ofrece el modal a partir del vehículo ya elegido en la pre-factura (no se buscan solos). */
export interface HistoryShortcuts {
  plate?: string;
  client?: string;
  model?: string;
  year?: number;
}

const HISTORY_PAGE_SIZE = 20;

const MODES: Array<{ value: HistoryMode; label: string; placeholder: string }> = [
  { value: "plate", label: "Placa", placeholder: "Escribe la placa, ej. A123456" },
  { value: "client", label: "Cliente", placeholder: "Nombre o código del cliente" },
  { value: "model", label: "Modelo / año", placeholder: "Modelo o marca, ej. Corolla" },
];

const formatDate = (value: string) => new Date(value).toLocaleDateString("es-DO");

function toFilters(mode: HistoryMode, term: string, year: string): PreInvoiceHistoryFilters | null {
  const value = term.trim();
  if (!value) return null;
  if (mode === "plate") return { plate: value.toUpperCase() };
  if (mode === "client") return { client: value };
  const parsedYear = Number(year);
  return { model: value, year: Number.isInteger(parsedYear) && parsedYear >= 1900 ? parsedYear : undefined };
}

/**
 * Historial de facturas (F5) de la pre-factura. No consulta nada hasta que se escribe una placa,
 * un cliente o un modelo; al abrir una factura muestra su ficha técnica y permite cargarla.
 */
export function PreFacturaHistoryModal({ shortcuts, employeeNames, replacingLines, canLoad, onCancel, onLoad }: {
  shortcuts: HistoryShortcuts;
  employeeNames: Map<number, string>;
  replacingLines: number;
  canLoad: boolean;
  onCancel: () => void;
  onLoad: (invoice: PreInvoiceHistory) => Promise<void>;
}) {
  const [mode, setMode] = useState<HistoryMode>("plate");
  const [term, setTerm] = useState("");
  const [year, setYear] = useState("");
  const [filters, setFilters] = useState<PreInvoiceHistoryFilters | null>(null);
  const [page, setPage] = useState(1);
  const [items, setItems] = useState<PreInvoiceHistorySummary[]>([]);
  const [totalItems, setTotalItems] = useState(0);
  const [totalPages, setTotalPages] = useState(1);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [selectedNumber, setSelectedNumber] = useState<string | null>(null);

  const filtersKey = filters ? JSON.stringify(filters) : "";

  // Depende de filtersKey (no del objeto) para no repetir la consulta con los mismos valores.
  useEffect(() => {
    if (!filtersKey) {
      setItems([]);
      setTotalItems(0);
      setTotalPages(1);
      setLoading(false);
      setError(null);
      return;
    }
    const current = JSON.parse(filtersKey) as PreInvoiceHistoryFilters;
    const controller = new AbortController();
    setLoading(true);
    void getPreInvoiceHistory(current, page, HISTORY_PAGE_SIZE, controller.signal)
      .then((response) => {
        setItems(response.items);
        setTotalItems(response.totalItems);
        setTotalPages(response.totalPages || 1);
        setError(null);
      })
      .catch((reason: unknown) => {
        if (!isRequestCanceled(reason)) setError(message(reason, "No se pudo cargar el historial."));
      })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [filtersKey, page]);

  // Búsqueda mientras se escribe, igual que "Abrir pre-factura".
  useEffect(() => {
    const next = toFilters(mode, term, year);
    if ((next ? JSON.stringify(next) : "") === filtersKey) return;
    const timer = window.setTimeout(() => { setFilters(next); setPage(1); }, 350);
    return () => window.clearTimeout(timer);
  }, [mode, term, year, filtersKey]);

  const submitSearch = (event: FormEvent) => {
    event.preventDefault();
    setFilters(toFilters(mode, term, year));
    setPage(1);
  };

  const changeMode = (next: HistoryMode) => {
    setMode(next);
    setTerm("");
    setYear("");
  };

  const applyShortcut = (next: HistoryMode) => {
    setMode(next);
    setTerm(next === "plate" ? shortcuts.plate ?? "" : next === "client" ? shortcuts.client ?? "" : shortcuts.model ?? "");
    setYear(next === "model" && shortcuts.year ? String(shortcuts.year) : "");
  };

  const shortcutChips = [
    shortcuts.plate ? { mode: "plate" as const, text: `Placa ${shortcuts.plate}` } : null,
    shortcuts.client ? { mode: "client" as const, text: shortcuts.client } : null,
    shortcuts.model ? { mode: "model" as const, text: `${shortcuts.model}${shortcuts.year ? ` ${shortcuts.year}` : ""}` } : null,
  ].filter((chip) => chip !== null);

  const activeMode = MODES.find((item) => item.value === mode) ?? MODES[0];

  return (
    // Móvil: pantalla completa; tablet: hoja centrada; escritorio (xl): tabla. Mismo patrón que "Abrir pre-factura".
    <div
      className="fixed inset-0 z-50 grid place-items-center overflow-y-auto bg-slate-950/50 backdrop-blur-[2px] md:p-4"
      onMouseDown={(event) => { if (event.target === event.currentTarget) onCancel(); }}
      onKeyDown={(event) => {
        if (event.key === "Escape") { event.stopPropagation(); if (selectedNumber) setSelectedNumber(null); else onCancel(); }
      }}
    >
      <div className="my-auto flex h-dvh w-full flex-col overflow-hidden bg-background md:h-[min(90dvh,52rem)] md:max-w-2xl md:rounded-2xl md:border md:border-border md:shadow-2xl xl:max-w-5xl xl:bg-card" role="dialog" aria-modal="true" aria-labelledby="pre-invoice-history-title">
        {selectedNumber ? (
          <HistoryInvoiceDetail
            invoiceNumber={selectedNumber}
            employeeNames={employeeNames}
            replacingLines={replacingLines}
            canLoad={canLoad}
            onBack={() => setSelectedNumber(null)}
            onCancel={onCancel}
            onLoad={onLoad}
          />
        ) : (
          <>
            <div className="flex shrink-0 items-start justify-between gap-4 px-4 pb-3 pt-[max(1rem,env(safe-area-inset-top))] xl:border-b xl:border-border xl:px-6 xl:py-4">
              <div className="min-w-0">
                <p className="hidden text-xs font-semibold uppercase tracking-wider text-primary xl:block">Pre-factura · F5</p>
                <h2 id="pre-invoice-history-title" className="text-xl font-bold tracking-tight xl:mt-1">Historial de facturas</h2>
                <p className="mt-0.5 text-sm text-muted-foreground xl:mt-1">Busca por placa, cliente o modelo y abre una factura para ver su ficha técnica y cargarla.</p>
              </div>
              <button type="button" onClick={onCancel} className="grid size-10 shrink-0 place-items-center rounded-xl text-muted-foreground hover:bg-muted xl:size-9 xl:rounded-lg" aria-label="Cerrar"><FiX className="size-5 xl:size-4" /></button>
            </div>
            <form onSubmit={submitSearch} className="flex shrink-0 flex-col gap-2.5 px-4 pb-3 xl:border-b xl:border-border xl:px-6 xl:py-3">
              <div role="tablist" aria-label="Buscar historial por" className="grid grid-cols-3 gap-1 rounded-xl border border-border bg-muted/40 p-1">
                {MODES.map((item) => (
                  <button key={item.value} type="button" role="tab" aria-selected={mode === item.value} onClick={() => changeMode(item.value)} className={`min-h-9 rounded-lg px-2 text-sm font-semibold transition-colors ${mode === item.value ? "bg-card text-primary shadow-sm" : "text-muted-foreground hover:text-foreground"}`}>{item.label}</button>
                ))}
              </div>
              <div className="flex gap-2">
                <label className="relative block min-w-0 flex-1">
                  <span className="sr-only">{activeMode.label}</span>
                  <FiSearch aria-hidden="true" className="pointer-events-none absolute left-3.5 top-1/2 size-5 -translate-y-1/2 text-muted-foreground xl:size-4" />
                  <input autoFocus type="search" enterKeyHint="search" autoComplete="off" value={term} onChange={(event) => setTerm(mode === "plate" ? event.target.value.toUpperCase() : event.target.value)} placeholder={activeMode.placeholder} className="min-h-12 w-full bg-card pl-11 text-base xl:min-h-0 xl:py-2 xl:pl-10 xl:text-sm" />
                </label>
                {mode === "model" ? (
                  <label className="block w-24 shrink-0 xl:w-28">
                    <span className="sr-only">Año</span>
                    <input type="number" inputMode="numeric" min={1900} max={2100} value={year} onChange={(event) => setYear(event.target.value.slice(0, 4))} placeholder="Año" className="min-h-12 w-full bg-card text-base xl:min-h-0 xl:py-2 xl:text-sm" />
                  </label>
                ) : null}
                <button type="submit" className="hidden rounded-xl border border-border bg-card px-4 py-2 text-sm font-semibold hover:bg-muted xl:block">Buscar</button>
              </div>
              {shortcutChips.length > 0 ? (
                <div className="flex flex-wrap items-center gap-1.5 text-xs">
                  <span className="text-muted-foreground">Del vehículo actual:</span>
                  {shortcutChips.map((chip) => (
                    <button key={chip.mode} type="button" onClick={() => applyShortcut(chip.mode)} className="max-w-full truncate rounded-full border border-primary/20 bg-primary/[.05] px-2.5 py-1 font-semibold text-primary hover:bg-primary/10">{chip.text}</button>
                  ))}
                </div>
              ) : null}
            </form>
            <div className="min-h-0 flex-1 overflow-y-auto overscroll-contain">
              {error ? <p className="mx-4 mb-3 rounded-xl border border-red-100 bg-red-50 px-4 py-2.5 text-sm text-destructive xl:m-4" role="alert">{error}</p> : null}
              {!filters ? (
                <div className="grid h-full min-h-48 place-items-center p-6 text-center">
                  <div>
                    <FiClock className="mx-auto size-8 text-primary/35" />
                    <p className="mt-2 text-sm font-medium">Escribe una placa, un cliente o un modelo</p>
                    <p className="mt-1 text-xs leading-5 text-muted-foreground">El historial aparece en cuanto indicas qué buscar.</p>
                  </div>
                </div>
              ) : null}
              {filters && !error && !loading && items.length === 0 ? <p className="p-6 text-center text-sm text-muted-foreground">No se encontraron facturas.</p> : null}
              {filters && loading && items.length === 0 ? <p className="p-6 text-center text-sm text-muted-foreground">Buscando...</p> : null}
              {filters && items.length > 0 ? (
                <>
                  <ul className="flex flex-col gap-2.5 px-4 pb-4 xl:hidden">
                    {items.map((item) => (
                      <li key={item.invoiceNumber}>
                        <button type="button" onClick={() => setSelectedNumber(item.invoiceNumber)} className="flex w-full items-start gap-3 rounded-2xl border border-border bg-card px-4 py-3.5 text-left transition-colors hover:bg-muted/40">
                          <span className="min-w-0 flex-1">
                            <span className="flex items-center gap-2"><span className="font-mono text-base font-bold">{item.invoiceNumber}</span><span className="text-xs text-muted-foreground">{formatDate(item.date)}</span></span>
                            <span className="mt-1 block truncate text-sm text-muted-foreground">{item.plate ? <span className="font-mono font-semibold text-foreground">{item.plate}</span> : "Sin placa"}{item.vehicleDescription ? ` · ${item.vehicleDescription}` : ""}</span>
                            <span className="mt-0.5 block truncate text-sm text-muted-foreground">{item.clientName}{item.mileage > 0 ? ` · ${number.format(item.mileage)} km` : ""}</span>
                          </span>
                          <strong className="shrink-0 pt-0.5 tabular-nums">{money.format(item.total)}</strong>
                        </button>
                      </li>
                    ))}
                  </ul>
                  <table className="hidden w-full text-left text-[13px] xl:table">
                    <thead className="bg-muted/50 text-xs uppercase text-muted-foreground"><tr><th className="px-4 py-2">Factura</th><th className="px-4 py-2">Placa</th><th className="px-4 py-2">Vehículo</th><th className="px-4 py-2">Cliente</th><th className="px-4 py-2 text-right">Km</th><th className="px-4 py-2 text-right">Total</th></tr></thead>
                    <tbody className="divide-y divide-border">
                      {items.map((item) => (
                        <tr key={item.invoiceNumber} onClick={() => setSelectedNumber(item.invoiceNumber)} className="cursor-pointer hover:bg-muted/30">
                          <td className="px-4 py-2 font-mono"><button type="button" className="block text-left">{item.invoiceNumber}</button><span className="block font-sans text-xs font-normal text-muted-foreground">{formatDate(item.date)}</span></td>
                          <td className="px-4 py-2 font-mono">{item.plate || "—"}</td>
                          <td className="max-w-56 truncate px-4 py-2">{item.vehicleDescription || "—"}</td>
                          <td className="max-w-56 truncate px-4 py-2">{item.clientName}</td>
                          <td className="px-4 py-2 text-right tabular-nums">{item.mileage > 0 ? number.format(item.mileage) : "—"}</td>
                          <td className="px-4 py-2 text-right tabular-nums">{money.format(item.total)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </>
              ) : null}
            </div>
            {filters ? (
              <div className="shrink-0 bg-card pb-[env(safe-area-inset-bottom)]">
                <Pagination page={page} totalPages={totalPages} totalItems={totalItems} currentItems={items.length} cargando={loading} onPageChange={setPage} countLabel="facturas" />
              </div>
            ) : null}
          </>
        )}
      </div>
    </div>
  );
}

function HistoryInvoiceDetail({ invoiceNumber, employeeNames, replacingLines, canLoad, onBack, onCancel, onLoad }: {
  invoiceNumber: string;
  employeeNames: Map<number, string>;
  replacingLines: number;
  canLoad: boolean;
  onBack: () => void;
  onCancel: () => void;
  onLoad: (invoice: PreInvoiceHistory) => Promise<void>;
}) {
  const [invoice, setInvoice] = useState<PreInvoiceHistory | null>(null);
  const [loading, setLoading] = useState(true);
  const [loadingIntoDraft, setLoadingIntoDraft] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    void getPreInvoiceHistoryInvoice(invoiceNumber, controller.signal)
      .then((response) => { setInvoice(response); setError(null); })
      .catch((reason: unknown) => {
        if (!isRequestCanceled(reason)) setError(message(reason, "No se pudo cargar la factura."));
      })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [invoiceNumber]);

  const load = async () => {
    if (!invoice || loadingIntoDraft) return;
    setLoadingIntoDraft(true);
    setError(null);
    try {
      await onLoad(invoice);
    } catch (reason) {
      setError(message(reason, "No se pudo cargar la factura en la pre-factura."));
      setLoadingIntoDraft(false);
    }
  };

  const vehicle = invoice?.vehicle ?? null;
  const mechanics = invoice?.employeeIds.map((id) => employeeNames.get(id) ?? `#${id}`).join(", ") ?? "";

  return (
    <>
      <div className="flex shrink-0 items-start justify-between gap-3 px-4 pb-3 pt-[max(1rem,env(safe-area-inset-top))] xl:border-b xl:border-border xl:px-6 xl:py-4">
        <div className="flex min-w-0 items-start gap-2">
          <button type="button" onClick={onBack} className="grid size-10 shrink-0 place-items-center rounded-xl text-muted-foreground hover:bg-muted xl:size-9 xl:rounded-lg" aria-label="Volver al historial"><FiArrowLeft className="size-5 xl:size-4" /></button>
          <div className="min-w-0">
            <p className="hidden text-xs font-semibold uppercase tracking-wider text-primary xl:block">Historial de facturas</p>
            <h2 id="pre-invoice-history-title" className="truncate font-mono text-xl font-bold tracking-tight xl:mt-1">Factura {invoiceNumber}</h2>
            {invoice ? <p className="mt-0.5 truncate text-sm text-muted-foreground xl:mt-1">{formatDate(invoice.date)}{invoice.ncf ? ` · NCF ${invoice.ncf}` : ""}</p> : null}
          </div>
        </div>
        <button type="button" onClick={onCancel} className="grid size-10 shrink-0 place-items-center rounded-xl text-muted-foreground hover:bg-muted xl:size-9 xl:rounded-lg" aria-label="Cerrar"><FiX className="size-5 xl:size-4" /></button>
      </div>

      <div className="min-h-0 flex-1 overflow-y-auto overscroll-contain px-4 pb-4 xl:px-6 xl:py-4">
        {loading ? <p className="p-6 text-center text-sm text-muted-foreground">Cargando factura...</p> : null}
        {error ? <p className="mb-3 rounded-xl border border-red-100 bg-red-50 px-4 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}
        {invoice ? (
          <div className="grid gap-3 xl:grid-cols-[minmax(0,1fr)_minmax(300px,.55fr)]">
            <div className="flex min-w-0 flex-col gap-3">
              <section className="overflow-hidden rounded-2xl border border-border bg-card shadow-sm" aria-label="Productos de la factura">
                <div className="border-b border-border px-4 py-2.5"><h3 className="text-sm font-semibold">Productos y servicios</h3><p className="text-xs text-muted-foreground">{invoice.lines.length} {invoice.lines.length === 1 ? "línea" : "líneas"} · Al cargarlos se usa el precio actual de cada producto.</p></div>
                {invoice.lines.length === 0 ? <p className="p-4 text-sm text-muted-foreground">La factura no tiene productos pendientes de devolución.</p> : (
                  <>
                    <table className="hidden w-full text-left text-[13px] md:table">
                      <thead className="bg-muted/50 text-xs uppercase text-muted-foreground"><tr><th className="px-3 py-2">Código</th><th className="px-3 py-2">Descripción</th><th className="px-3 py-2 text-right">Cant.</th><th className="px-3 py-2 text-right">Precio</th><th className="px-3 py-2 text-right">Desc.</th><th className="px-3 py-2 text-right">Importe</th></tr></thead>
                      <tbody className="divide-y divide-border">
                        {invoice.lines.map((line) => (
                          <tr key={`${line.order}-${line.productId}`}>
                            <td className="px-3 py-1.5 font-mono text-xs text-muted-foreground">{line.productId}</td>
                            <td className="px-3 py-1.5 font-medium">{line.description}</td>
                            <td className="px-3 py-1.5 text-right tabular-nums">{number.format(line.quantity)} <span className="text-xs text-muted-foreground">{line.unit}</span></td>
                            <td className="px-3 py-1.5 text-right tabular-nums">{money.format(line.unitPrice)}</td>
                            <td className="px-3 py-1.5 text-right tabular-nums">{line.discountPercent > 0 ? `${number.format(line.discountPercent)}%` : "—"}</td>
                            <td className="px-3 py-1.5 text-right font-semibold tabular-nums">{money.format(line.amount)}</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                    <ul className="divide-y divide-border md:hidden">
                      {invoice.lines.map((line) => (
                        <li key={`${line.order}-${line.productId}`} className="flex items-start justify-between gap-3 px-4 py-2.5">
                          <span className="min-w-0"><span className="block text-sm font-medium">{line.description}</span><span className="block font-mono text-[11px] text-muted-foreground">Cód. {line.productId} · {number.format(line.quantity)} {line.unit} × {money.format(line.unitPrice)}</span></span>
                          <strong className="shrink-0 text-sm tabular-nums">{money.format(line.amount)}</strong>
                        </li>
                      ))}
                    </ul>
                  </>
                )}
                <div className="space-y-1 border-t border-border bg-muted/20 px-4 py-3 text-sm">
                  <TotalRow label="Subtotal" value={invoice.subtotal} />
                  <TotalRow label="Descuento" value={-invoice.discount} />
                  <TotalRow label="ITBIS" value={invoice.tax} />
                  <div className="flex items-end justify-between border-t border-border pt-1.5"><span className="font-semibold">Total</span><strong className="text-lg tracking-tight text-primary">{money.format(invoice.total)}</strong></div>
                </div>
              </section>
              {invoice.comment ? <div className="rounded-2xl border border-border bg-card px-4 py-3 text-sm"><p className="text-xs font-medium text-muted-foreground">Comentario</p><p className="mt-1 whitespace-pre-line">{invoice.comment}</p></div> : null}
            </div>

            <aside className="flex min-w-0 flex-col gap-3">
              <section className="overflow-hidden rounded-2xl border border-[#cdd4ff] bg-[#f5f6ff] shadow-sm" aria-label="Ficha técnica">
                <div className="border-b border-[#dfe3ff] px-4 py-2.5"><p className="text-xs font-semibold uppercase tracking-[.14em] text-primary">Ficha técnica</p></div>
                <div className="p-4">
                  <div className="flex items-start justify-between gap-3">
                    <div className="min-w-0">
                      <p className="font-mono text-xl font-bold tracking-tight">{invoice.plate || "Sin placa"}</p>
                      <p className="mt-0.5 text-sm text-muted-foreground">{vehicle ? [vehicle.make, vehicle.model, vehicle.year > 0 ? String(vehicle.year) : "", vehicle.color].filter(Boolean).join(" · ") : invoice.vehicleDescription || "Vehículo no registrado"}</p>
                    </div>
                    {vehicle ? <span className={`shrink-0 rounded-full px-2.5 py-1 text-xs font-semibold ${vehicle.isActive ? "bg-emerald-100 text-emerald-700" : "bg-muted text-muted-foreground"}`}>{vehicle.isActive ? "Activo" : "Inactivo"}</span> : null}
                  </div>
                  <dl className="mt-3 grid grid-cols-2 gap-x-4 gap-y-3 text-sm">
                    <Stat icon={<FiTool />} label="Km próximo cambio" value={invoice.mileage > 0 ? number.format(invoice.mileage) : "No registrado"} />
                    <Stat icon={<FiCalendar />} label="Próx. cambio" value={invoice.nextChangeDate ? formatDate(invoice.nextChangeDate) : "No definido"} />
                    {vehicle ? <Stat icon={<FiHash />} label="Cambio cada" value={vehicle.changeEvery > 0 ? `${number.format(vehicle.changeEvery)} km` : "No definido"} /> : null}
                    {vehicle ? <Stat icon={<FiClock />} label="Tiempo" value={vehicle.changeMonths > 0 ? `${vehicle.changeMonths} meses` : "No definido"} /> : null}
                    <Stat icon={<FiUser />} label="Cliente" value={invoice.clientName} wide />
                    {mechanics ? <Stat icon={<FiTruck />} label="Atendido por" value={mechanics} wide /> : null}
                  </dl>
                </div>
              </section>
              <section className="overflow-hidden rounded-2xl border border-border bg-card shadow-sm" aria-label="Requerimientos del modelo">
                <div className="border-b border-border px-4 py-2.5"><h3 className="text-sm font-semibold">Requerimientos del modelo</h3><p className="text-xs text-muted-foreground">{vehicle ? `Configurados para ${vehicle.model || "el modelo"}${vehicle.year > 0 ? ` ${vehicle.year}` : ""}.` : "La placa no está registrada como vehículo."}</p></div>
                {invoice.requirements.length === 0 ? <p className="px-4 py-3 text-sm text-muted-foreground">Sin requerimientos configurados.</p> : (
                  <ul className="divide-y divide-border">
                    {invoice.requirements.map((requirement) => (
                      <RequirementRow key={`${requirement.productId}-${requirement.department}`} department={requirement.department}>
                        <span className="block text-sm font-medium">{requirement.description || `Producto ${requirement.productId}`}</span>
                        <span className="block text-[11px] text-muted-foreground">Cód. {requirement.productId} · {number.format(requirement.quantity)} {requirement.unit} · <span className={requirement.stock > 0 ? "" : "font-semibold text-destructive"}>Disp. {number.format(requirement.stock)}</span></span>
                      </RequirementRow>
                    ))}
                  </ul>
                )}
              </section>
            </aside>
          </div>
        ) : null}
      </div>

      <div className="flex shrink-0 flex-col gap-2 border-t border-border bg-card px-4 pb-[max(.75rem,env(safe-area-inset-bottom))] pt-3 sm:flex-row sm:items-center sm:justify-between xl:px-6">
        <p className="text-xs text-muted-foreground">{!canLoad ? "Esta pre-factura no admite cambios." : replacingLines > 0 ? `Reemplaza los ${replacingLines} ${replacingLines === 1 ? "producto actual" : "productos actuales"} de la pre-factura.` : "Carga el vehículo, los productos y el personal en la pre-factura."}</p>
        <div className="flex gap-2">
          <button type="button" onClick={onBack} className="flex-1 rounded-xl border border-border px-4 py-2.5 text-sm font-medium hover:bg-muted sm:flex-none">Volver</button>
          <button type="button" disabled={!invoice || !canLoad || loadingIntoDraft || invoice.lines.length === 0} onClick={() => void load()} className="inline-flex flex-1 items-center justify-center gap-2 whitespace-nowrap rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground shadow-sm hover:opacity-90 disabled:opacity-50 sm:flex-none"><FiDownload />{loadingIntoDraft ? "Cargando..." : "Cargar en pre-factura"}</button>
        </div>
      </div>
    </>
  );
}

function RequirementRow({ department, children }: { department: string; children: ReactNode }) {
  return (
    <li className="flex items-start justify-between gap-3 px-4 py-2.5">
      <span className="min-w-0">{children}</span>
      {department ? <span className="shrink-0 rounded-full bg-primary/[.07] px-2 py-0.5 text-[11px] font-semibold text-primary">{department}</span> : null}
    </li>
  );
}
