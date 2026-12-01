import { useDeferredValue, useEffect, useId, useMemo, useRef, useState, type ReactNode } from "react";
import { createPortal } from "react-dom";
import { FiCheck, FiPlus, FiSearch, FiX } from "react-icons/fi";
import type { SearchableSelectOption } from "./SearchableSelect";

/**
 * Hoja de selección a pantalla completa para móvil y tablet (en tablet se muestra centrada).
 * La usa SearchableSelect cuando recibe `sheet` y la pantalla es menor que xl: en vez del
 * desplegable de slim-select, muestra buscador + tarjetas grandes fáciles de tocar.
 */
export interface PickerSheetConfig {
  title: string;
  searchPlaceholder?: string;
  /** Buscador opcional. El segundo argumento de onChange permite distinguir consulta y sugerencia de creación. */
  renderSearch?: (query: string, onChange: (query: string, creationSearch?: string) => void) => ReactNode;
  /** Muestra el código (`#value`) a la derecha de cada opción, p. ej. empleados. */
  showCode?: boolean;
  /** Usa la hoja también en pantallas táctiles de 1280 px o más (tablet horizontal), no solo por ancho. */
  touch?: boolean;
}

interface PickerSheetProps extends PickerSheetConfig {
  options: SearchableSelectOption[];
  selected: string[];
  multiple: boolean;
  maxSelected?: number;
  searchOptions?: (search: string, signal?: AbortSignal) => Promise<SearchableSelectOption[]>;
  createActionLabel?: string;
  onCreateAction?: (search: string) => void;
  /** Texto del botón principal en selección múltiple (por defecto, "Listo"). */
  confirmLabel?: string;
  /** Selección múltiple: se llama con lo elegido al tocar el botón principal, justo antes de cerrar. */
  onConfirm?: (selected: SearchableSelectOption[]) => void;
  onChange: (selected: SearchableSelectOption[]) => void;
  onClose: () => void;
}

const SEARCH_DELAY_MS = 250;
/**
 * Tarjetas que se pintan de una vez; el resto entra por tandas al acercarse al final de la lista.
 * Pintar miles juntas (~3,400 productos) congelaba varios segundos la apertura y cada tecla en tablet.
 */
const RENDER_STEP = 60;

const BADGE_TONES = {
  neutral: "bg-muted text-muted-foreground",
  success: "bg-emerald-50 text-emerald-700",
  danger: "bg-red-50 text-red-700",
} as const;

function normalize(value: string) {
  return value.normalize("NFD").replace(/\p{Diacritic}/gu, "").toLocaleLowerCase("es");
}

function searchText(option: SearchableSelectOption) {
  return normalize([option.text, option.sheetTitle ?? "", ...(option.sheetLines ?? []), option.value].join(" "));
}

export function PickerSheet({
  title,
  searchPlaceholder = "Buscar...",
  renderSearch,
  showCode = false,
  options,
  selected,
  multiple,
  maxSelected,
  searchOptions,
  createActionLabel,
  onCreateAction,
  confirmLabel = "Listo",
  onConfirm,
  onChange,
  onClose,
}: PickerSheetProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const searchRef = useRef<HTMLInputElement>(null);
  const titleId = useId();
  const [query, setQuery] = useState("");
  const [creationSearch, setCreationSearch] = useState<string | null>(null);
  const [remoteResults, setRemoteResults] = useState<{ query: string; items: SearchableSelectOption[] } | null>(null);
  const [searchError, setSearchError] = useState<string | null>(null);
  // Opciones ya vistas (lista inicial + resultados remotos), para no perder el texto de lo seleccionado.
  const [known, setKnown] = useState(() => new Map(options.map((option) => [option.value, option])));

  const updateQuery = (nextQuery: string, nextCreationSearch?: string) => {
    setQuery(nextQuery);
    setCreationSearch(nextCreationSearch ?? null);
    setSearchError(null);
  };

  useEffect(() => {
    const dialog = dialogRef.current;
    if (dialog && !dialog.open) dialog.showModal();
    // Con teclado físico se enfoca el buscador; en táctil no, para no abrir el teclado en pantalla.
    if (window.matchMedia?.("(pointer: fine)").matches) searchRef.current?.focus();
  }, []);

  const trimmedQuery = query.trim();
  useEffect(() => {
    if (!searchOptions || !trimmedQuery) return;
    const controller = new AbortController();
    const timer = window.setTimeout(() => {
      searchOptions(trimmedQuery, controller.signal)
        .then((items) => {
          if (controller.signal.aborted) return;
          setRemoteResults({ query: trimmedQuery, items });
          setSearchError(null);
          setKnown((current) => {
            const next = new Map(current);
            items.forEach((item) => next.set(item.value, item));
            return next;
          });
        })
        .catch(() => {
          if (!controller.signal.aborted) setSearchError("No se pudo buscar. Intenta de nuevo.");
        });
    }, SEARCH_DELAY_MS);
    return () => { window.clearTimeout(timer); controller.abort(); };
  }, [searchOptions, trimmedQuery]);

  // Diferido: el buscador responde al teclear y el filtrado de listas largas va detrás.
  const normalizedQuery = normalize(useDeferredValue(trimmedQuery));
  const remoteReady = Boolean(searchOptions && trimmedQuery && remoteResults?.query === trimmedQuery);
  const searching = Boolean(searchOptions && trimmedQuery && !remoteReady && !searchError);

  // Texto normalizado de cada opción, calculado una vez por lista y no en cada tecla.
  const searchIndex = useMemo(() => new Map(options.map((option) => [option.value, searchText(option)])), [options]);

  const visibleOptions = useMemo(() => {
    // Con búsqueda remota se confía en lo que devuelve el servidor; mientras llega, se filtra localmente.
    const base = remoteReady && remoteResults ? remoteResults.items : options.filter((option) => !normalizedQuery || (searchIndex.get(option.value) ?? "").includes(normalizedQuery));
    if (!multiple || normalizedQuery) return base;
    // Sin búsqueda, lo seleccionado siempre aparece aunque ya no esté en la lista recibida.
    const missing = selected.filter((value) => !base.some((option) => option.value === value)).map((value) => known.get(value)).filter((option): option is SearchableSelectOption => Boolean(option));
    return [...missing, ...base];
  }, [known, multiple, normalizedQuery, options, remoteReady, remoteResults, searchIndex, selected]);

  // Cada búsqueda vuelve a empezar por la primera tanda.
  const listKey = `${normalizedQuery}|${remoteReady}`;
  const [renderState, setRenderState] = useState({ key: listKey, limit: RENDER_STEP });
  const renderLimit = renderState.key === listKey ? renderState.limit : RENDER_STEP;
  const shownOptions = visibleOptions.length > renderLimit ? visibleOptions.slice(0, renderLimit) : visibleOptions;
  const hasMore = shownOptions.length < visibleOptions.length;
  const listRef = useRef<HTMLDivElement>(null);
  const moreRef = useRef<HTMLParagraphElement>(null);

  useEffect(() => {
    const target = moreRef.current;
    if (!hasMore || !target || typeof IntersectionObserver === "undefined") return;
    // Se vuelve a observar tras cada tanda: si el aviso sigue visible (pantalla alta), entra otra.
    const observer = new IntersectionObserver((entries) => {
      if (entries.some((entry) => entry.isIntersecting)) setRenderState({ key: listKey, limit: renderLimit + RENDER_STEP });
    }, { root: listRef.current, rootMargin: "0px 0px 600px 0px" });
    observer.observe(target);
    return () => observer.disconnect();
  }, [hasMore, listKey, renderLimit]);

  const selectedSet = new Set(selected);
  const limitReached = multiple && maxSelected !== undefined && selected.length >= maxSelected;

  const resolve = (values: string[]) => values.map((value) => known.get(value) ?? options.find((option) => option.value === value) ?? { value, text: value });

  const choose = (option: SearchableSelectOption) => {
    if (option.disabled && !selectedSet.has(option.value)) return;
    setKnown((current) => new Map(current).set(option.value, option));
    if (!multiple) {
      onChange([option]);
      onClose();
      return;
    }
    if (selectedSet.has(option.value)) {
      onChange(resolve(selected.filter((value) => value !== option.value)));
      return;
    }
    if (limitReached) return;
    onChange([...resolve(selected), option]);
  };

  const confirm = () => {
    onConfirm?.(resolve(selected));
    onClose();
  };

  const create = () => {
    onClose();
    onCreateAction?.(creationSearch?.trim() ?? trimmedQuery);
  };

  const showCreate = Boolean(createActionLabel && onCreateAction);

  return createPortal(
    <dialog
      ref={dialogRef}
      aria-labelledby={titleId}
      onCancel={(event) => { event.preventDefault(); onClose(); }}
      onClick={(event) => { if (event.target === event.currentTarget) onClose(); }}
      className="m-0 h-dvh max-h-none w-full max-w-none flex-col overflow-hidden rounded-none border-0 bg-background bg-none p-0 shadow-none open:flex md:m-auto md:h-[min(88dvh,46rem)] md:max-w-xl md:rounded-2xl md:border md:shadow-2xl"
    >
      <header className="flex shrink-0 items-start justify-between gap-3 px-4 pb-3 pt-[max(1rem,env(safe-area-inset-top))]">
        <div className="min-w-0">
          <h2 id={titleId} className="truncate text-xl font-bold tracking-tight">{title}</h2>
          {multiple ? (
            <p aria-live="polite" className={`mt-0.5 text-sm ${selected.length > 0 ? "font-semibold text-primary" : "text-muted-foreground"}`}>
              {maxSelected !== undefined ? `${selected.length} de ${maxSelected} seleccionados` : selected.length === 0 ? "Ninguno seleccionado" : `${selected.length} ${selected.length === 1 ? "seleccionado" : "seleccionados"}`}
            </p>
          ) : null}
        </div>
        <button type="button" onClick={onClose} className="grid size-10 shrink-0 place-items-center rounded-xl text-muted-foreground hover:bg-muted" aria-label="Cerrar"><FiX className="size-5" /></button>
      </header>

      <div className={renderSearch ? "max-h-[55%] shrink-0 overflow-y-auto overscroll-contain px-4 pb-3" : "shrink-0 px-4 pb-3"}>
        {renderSearch ? renderSearch(query, updateQuery) : <label className="relative block">
          <span className="sr-only">{searchPlaceholder}</span>
          <FiSearch aria-hidden="true" className="pointer-events-none absolute left-3.5 top-1/2 size-5 -translate-y-1/2 text-muted-foreground" />
          <input ref={searchRef} type="search" enterKeyHint="search" autoComplete="off" value={query} onChange={(event) => updateQuery(event.target.value)} placeholder={searchPlaceholder} className="w-full min-h-12 bg-card pl-11 text-base" />
        </label>}
      </div>

      <div ref={listRef} role="listbox" aria-multiselectable={multiple || undefined} aria-label={title} className="flex min-h-0 flex-1 flex-col gap-2.5 overflow-y-auto overscroll-contain px-4 pb-4">
        {shownOptions.map((option) => {
          const isSelected = selectedSet.has(option.value);
          // Una opción deshabilitada que ya estaba elegida se deja tocar para poder quitarla.
          const unavailable = Boolean(option.disabled) && !isSelected;
          const blocked = unavailable || (!isSelected && limitReached);
          return (
            <button
              key={option.value}
              type="button"
              role="option"
              aria-selected={isSelected}
              aria-disabled={blocked || undefined}
              disabled={unavailable}
              onClick={() => choose(option)}
              className={`flex w-full shrink-0 items-center gap-3 rounded-2xl border px-4 py-3.5 text-left transition-colors ${isSelected ? "border-primary/60 bg-primary/[.07]" : "border-border bg-card hover:bg-muted/40"} ${blocked ? "opacity-50" : ""} ${unavailable ? "cursor-not-allowed hover:bg-card" : ""}`}
            >
              {multiple ? <span aria-hidden="true" className={`grid size-6 shrink-0 place-items-center rounded-md border-2 ${isSelected ? "border-primary bg-primary text-primary-foreground" : "border-border bg-card"}`}>{isSelected ? <FiCheck className="size-4" /> : null}</span> : null}
              <span className="min-w-0 flex-1">
                <span className="block truncate font-semibold">{option.sheetTitle ?? option.text}</span>
                {option.sheetLines?.map((line) => <span key={line} className="mt-0.5 block truncate text-sm text-muted-foreground">{line}</span>)}
              </span>
              {showCode || option.sheetBadge ? (
                <span className="flex shrink-0 flex-col items-end gap-1">
                  {showCode ? <span className="font-mono text-sm text-muted-foreground">#{option.value}</span> : null}
                  {option.sheetBadge ? <span className={`rounded-full px-2.5 py-0.5 text-xs font-semibold tabular-nums ${BADGE_TONES[option.sheetBadge.tone ?? "neutral"]}`}>{option.sheetBadge.text}</span> : null}
                </span>
              ) : null}
              {!multiple && isSelected ? <FiCheck aria-hidden="true" className="size-5 shrink-0 text-primary" /> : null}
            </button>
          );
        })}
        {hasMore ? <p ref={moreRef} aria-hidden="true" className="py-2 text-center text-xs text-muted-foreground">Mostrando {shownOptions.length} de {visibleOptions.length}; desliza para ver más o escribe para filtrar.</p> : null}
        {visibleOptions.length === 0 ? <p className="py-10 text-center text-sm text-muted-foreground">{searching ? "Buscando..." : searchError ?? "No hay resultados"}</p> : searching ? <p className="py-2 text-center text-xs text-muted-foreground">Buscando...</p> : null}
      </div>

      {multiple ? (
        <footer className="grid shrink-0 grid-cols-[minmax(0,.8fr)_minmax(0,1.4fr)] gap-3 border-t border-border bg-card px-4 pb-[max(.75rem,env(safe-area-inset-bottom))] pt-3">
          <button type="button" onClick={() => onChange([])} disabled={selected.length === 0} className="min-h-12 rounded-2xl border border-border bg-card font-semibold text-primary hover:bg-muted disabled:opacity-50">Limpiar</button>
          <button type="button" onClick={confirm} disabled={Boolean(onConfirm) && selected.length === 0} className="inline-flex min-h-12 items-center justify-center gap-2 rounded-2xl bg-primary font-semibold text-primary-foreground hover:opacity-90 disabled:opacity-50"><FiCheck className="size-5" />{confirmLabel}</button>
        </footer>
      ) : showCreate ? (
        <footer className="shrink-0 border-t border-border bg-card px-4 pb-[max(.75rem,env(safe-area-inset-bottom))] pt-3">
          <button type="button" onClick={create} className="inline-flex min-h-12 w-full items-center justify-center gap-2 rounded-2xl border border-primary/25 bg-primary/[.06] font-semibold text-primary hover:bg-primary/10"><FiPlus className="size-5" />{createActionLabel}</button>
        </footer>
      ) : null}
    </dialog>,
    document.body,
  );
}
