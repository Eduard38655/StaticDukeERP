import { useEffect, useMemo, useRef, useState, type ComponentRef } from "react";
import { FiChevronDown } from "react-icons/fi";
import SlimSelect from "slim-select/react";
import { PickerSheet, type PickerSheetConfig } from "./PickerSheet";
import { useCompactViewport } from "./useCompactViewport";

export interface SearchableSelectOption {
  value: string;
  text: string;
  /** Visible pero no seleccionable (p. ej. producto sin existencia), en el desplegable y en la hoja móvil. */
  disabled?: boolean;
  /** Solo para la hoja móvil: título en negrita de la tarjeta (por defecto, `text`). */
  sheetTitle?: string;
  /** Solo para la hoja móvil: líneas secundarias bajo el título. */
  sheetLines?: string[];
  /** Solo para la hoja móvil: etiqueta corta a la derecha (p. ej. existencia), con color según `tone`. */
  sheetBadge?: { text: string; tone?: "neutral" | "success" | "danger" };
}

interface SearchableSelectBaseProps {
  label: string;
  options: SearchableSelectOption[];
  placeholder: string;
  disabled?: boolean;
  searchOptions?: (search: string, signal?: AbortSignal) => Promise<SearchableSelectOption[]>;
  createActionLabel?: string;
  onCreateAction?: (search: string) => void;
  /** En móvil y tablet (< xl) abre una hoja a pantalla completa en vez del desplegable. */
  sheet?: PickerSheetConfig;
}

interface SingleSearchableSelectProps extends SearchableSelectBaseProps {
  multiple?: false;
  maxSelected?: never;
  value: string;
  onChange: (value: string) => void;
}

interface MultipleSearchableSelectProps extends SearchableSelectBaseProps {
  multiple: true;
  value: string[];
  maxSelected: number;
  onChange: (value: string[]) => void;
}

type SearchableSelectProps = SingleSearchableSelectProps | MultipleSearchableSelectProps;

export function SearchableSelect({
  label,
  value,
  options,
  placeholder,
  disabled = false,
  searchOptions,
  createActionLabel,
  onCreateAction,
  multiple = false,
  maxSelected,
  sheet,
  onChange,
}: SearchableSelectProps) {
  const emitChange = onChange as (nextValue: string | string[]) => void;
  const compactViewport = useCompactViewport({ includeTouch: sheet?.touch });
  const useSheet = Boolean(sheet) && compactViewport;
  const [sheetOpen, setSheetOpen] = useState(false);
  // Opciones elegidas en la hoja: conservan su texto aunque el padre reemplace `options` con otra búsqueda.
  const [pickedOptions, setPickedOptions] = useState<SearchableSelectOption[]>([]);
  const wrapperRef = useRef<HTMLDivElement>(null);
  const slimSelectRef = useRef<ComponentRef<typeof SlimSelect>>(null);
  const lastSearchRef = useRef("");
  const searchControllerRef = useRef<AbortController | null>(null);
  const latestSearchResultsRef = useRef<SearchableSelectOption[]>([]);
  const searchOptionsRef = useRef(searchOptions);
  const createActionRef = useRef(onCreateAction);
  const createActionLabelRef = useRef(createActionLabel);

  useEffect(() => { searchOptionsRef.current = searchOptions; }, [searchOptions]);
  useEffect(() => { createActionRef.current = onCreateAction; }, [onCreateAction]);
  useEffect(() => { createActionLabelRef.current = createActionLabel; }, [createActionLabel]);
  useEffect(() => () => searchControllerRef.current?.abort(), []);

  // Habilita/deshabilita la instancia ya montada en lugar de forzar un remount
  // (antes se hacía con key={disabled ? "disabled" : "enabled"}), que destruía
  // y reconstruía todo el select cada vez que cambiaba `disabled`.
  useEffect(() => {
    const instance = slimSelectRef.current?.slimSelect;
    if (!instance) return;
    if (disabled) instance.disable();
    else instance.enable();
  }, [disabled]);

  const removeCreateAction = () => {
    const main = wrapperRef.current?.querySelector<HTMLElement>(".ss-main");
    const listboxId = main?.getAttribute("aria-controls");
    const content = listboxId ? document.getElementById(listboxId)?.closest(".ss-content") : null;
    content?.querySelector("[data-slim-create-action]")?.remove();
  };

  // Nota: slim-select solo lee `events` una vez, al construir la instancia
  // (no en cada render), así que installCreateAction/removeCreateAction quedan
  // "congeladas" con los valores de ese momento. Por eso createActionLabel y
  // onCreateAction se leen desde refs (createActionLabelRef/createActionRef)
  // en vez de capturarlos directo del closure: así reflejan siempre el valor
  // más reciente sin depender de un remount del select.
  const installCreateAction = () => {
    const label = createActionLabelRef.current;
    if (!label || !createActionRef.current) return;
    const main = wrapperRef.current?.querySelector<HTMLElement>(".ss-main");
    const listboxId = main?.getAttribute("aria-controls");
    const content = listboxId ? document.getElementById(listboxId)?.closest(".ss-content") : null;
    if (!content || content.querySelector("[data-slim-create-action]")) return;

    const action = document.createElement("button");
    action.type = "button";
    action.dataset.slimCreateAction = "true";
    action.className = "slim-select-create-action";
    action.textContent = label;
    action.addEventListener("mousedown", (event) => event.preventDefault());
    action.addEventListener("click", () => {
      // Cerrar el dropdown antes de disparar la acción: si no, queda abierto
      // flotando junto al modal/diálogo de creación que abre onCreateAction.
      slimSelectRef.current?.slimSelect?.close();
      createActionRef.current?.(lastSearchRef.current.trim());
    });
    content.append(action);
  };

  // slim-select "debounce-a" internamente sus eventos afterOpen/afterClose
  // (100ms), lo que hacía que el botón "Crear ..." tardara en aparecer. En
  // cambio, aria-expanded en .ss-main cambia de forma síncrona al abrir/cerrar
  // (SlimSelect#render.open()/close()), así que observamos ese atributo
  // directamente para instalar/quitar el botón sin ese retraso.
  useEffect(() => {
    const wrapper = wrapperRef.current;
    if (!wrapper) return;
    const observer = new MutationObserver((mutations) => {
      for (const mutation of mutations) {
        if (mutation.type !== "attributes" || mutation.attributeName !== "aria-expanded") continue;
        const target = mutation.target as HTMLElement;
        if (!target.classList.contains("ss-main")) continue;
        if (target.getAttribute("aria-expanded") === "true") installCreateAction();
        else removeCreateAction();
      }
    });
    observer.observe(wrapper, { attributes: true, attributeFilter: ["aria-expanded"], subtree: true });
    return () => { observer.disconnect(); removeCreateAction(); };
    // useSheet: al pasar de la hoja móvil al desplegable (p. ej. al girar la tablet) el wrapper recién aparece.
  }, [useSheet]);

  // Referencia estable: si `options`/`placeholder` no cambian, slim-select evita
  // su comparación profunda interna y no reconstruye la lista en cada render.
  const data = useMemo(() => {
    const selectedValues = Array.isArray(value) ? value : value ? [value] : [];
    return [
      { text: placeholder, value: "", placeholder: true, selected: selectedValues.length === 0 },
      ...options.map((option) => ({ ...option, selected: selectedValues.includes(option.value) })),
    ];
  }, [options, placeholder, value]);

  // SlimSelect procesa setData de forma diferida. Cuando una entidad se crea y
  // en el mismo render cambian `options` y `value`, el wrapper puede aplicar
  // primero la lista anterior y dejar visible el placeholder. Reafirmamos el
  // valor controlado después de que la nueva lista haya sido procesada.
  useEffect(() => {
    const frame = window.requestAnimationFrame(() => {
      const selectedValues = Array.isArray(value) ? value : value ? [value] : [];
      slimSelectRef.current?.slimSelect?.setSelected(selectedValues, false);
    });
    return () => window.cancelAnimationFrame(frame);
  }, [data, value, useSheet]);

  const settings = useMemo(() => ({
    ariaLabel: label,
    disabled,
    searchPlaceholder: `Buscar ${label.toLocaleLowerCase()}...`,
    searchText: "No hay resultados",
    searchingText: "Buscando...",
    resultsText: "{count} resultados disponibles",
    placeholderText: placeholder,
    timeoutDelay: 150,
    searchHighlight: true,
    closeOnSelect: !multiple,
    hideSelected: multiple,
    keepOrder: multiple,
    maxSelected: multiple ? maxSelected : undefined,
    maxValuesShown: multiple ? maxSelected : undefined,
    maxValuesMessage: "{number} seleccionados",
    removeText: "Quitar",
    modal: "mobile" as const,
    modalTitle: label,
  }), [label, disabled, maxSelected, multiple, placeholder]);

  // afterOpen/afterClose no se usan aquí: slim-select los debounce-a 100ms, y
  // el botón de crear ya se instala/quita vía el MutationObserver de arriba.
  const events = useMemo(() => (searchOptions ? {
    search: async (search: string) => {
      lastSearchRef.current = search;
      searchControllerRef.current?.abort();
      const controller = new AbortController();
      searchControllerRef.current = controller;
      try {
        const results = await searchOptionsRef.current?.(search.trim(), controller.signal) ?? [];
        if (searchControllerRef.current !== controller) return latestSearchResultsRef.current;
        latestSearchResultsRef.current = results;
        return results;
      } catch (error) {
        if (controller.signal.aborted) return latestSearchResultsRef.current;
        throw error;
      } finally {
        if (searchControllerRef.current === controller) searchControllerRef.current = null;
      }
    },
  } : {}), [searchOptions]);

  if (useSheet && sheet) {
    const selectedValues = Array.isArray(value) ? value : value ? [value] : [];
    const selectedText = selectedValues
      .map((selectedValue) => (options.find((option) => option.value === selectedValue) ?? pickedOptions.find((option) => option.value === selectedValue))?.text ?? "")
      .filter(Boolean)
      .join(", ");
    return (
      <>
        <button
          type="button"
          disabled={disabled}
          onClick={() => setSheetOpen(true)}
          aria-haspopup="dialog"
          aria-label={selectedText ? `${label}: ${selectedText}` : label}
          className="searchable-select-trigger flex min-h-11 w-full min-w-0 items-center gap-2 rounded-xl border border-border bg-background pl-3 pr-2 text-left text-sm disabled:cursor-not-allowed disabled:opacity-60"
        >
          <span className={`min-w-0 flex-1 truncate ${selectedText ? "" : "text-muted-foreground"}`}>{selectedText || placeholder}</span>
          <FiChevronDown aria-hidden="true" className="size-4 shrink-0 text-muted-foreground" />
        </button>
        {sheetOpen ? (
          <PickerSheet
            {...sheet}
            options={options}
            selected={selectedValues}
            multiple={multiple}
            maxSelected={maxSelected}
            searchOptions={searchOptions}
            createActionLabel={createActionLabel}
            onCreateAction={onCreateAction}
            onChange={(chosen) => {
              setPickedOptions(chosen);
              emitChange(multiple ? chosen.map((option) => option.value) : chosen[0]?.value ?? "");
            }}
            onClose={() => setSheetOpen(false)}
          />
        ) : null}
      </>
    );
  }

  return (
    <div ref={wrapperRef} className="vehicle-search-select">
      <SlimSelect
        ref={slimSelectRef}
        data={data}
        value={value}
        multiple={multiple}
        settings={settings}
        events={events}
        onChange={(nextValue) => {
          if (multiple) {
            emitChange((Array.isArray(nextValue) ? nextValue : [nextValue]).filter(Boolean));
            return;
          }
          emitChange(String(Array.isArray(nextValue) ? nextValue[0] ?? "" : nextValue));
        }}
      />
    </div>
  );
}
