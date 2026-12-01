import { useEffect, useId, useRef, useState, type ClipboardEvent } from "react";
import { FiChevronDown, FiSearch } from "react-icons/fi";
import { COMMON_PLATE_PREFIXES, PLATE_PREFIX_GROUPS, plateFromPaste, plateInputError, splitDominicanPlate } from "../dominicanPlate";

const prefixDescriptions = new Map<string, string>(PLATE_PREFIX_GROUPS.flatMap((group) => group.prefixes.map(([prefix, description]) => [prefix, description] as const)));

interface PlateInputProps {
  value: string;
  onChange: (value: string) => void;
  disabled?: boolean;
  maxLength?: number;
  required?: boolean;
  label?: string;
}

export function PlateInput({ value, onChange, disabled = false, maxLength = 10, required = false, label = "Placa" }: PlateInputProps) {
  const id = useId();
  const inputRef = useRef<HTMLInputElement>(null);
  const [mode, setMode] = useState<"assisted" | "full">(() => splitDominicanPlate(value) ? "assisted" : "full");
  const [prefixesOpen, setPrefixesOpen] = useState(false);
  const [allPrefixes, setAllPrefixes] = useState(false);
  const parts = splitDominicanPlate(value);
  const assisted = mode === "assisted" && parts !== null;
  const pickerOpen = assisted && (prefixesOpen || !parts.prefix);
  const lengthError = value.length > maxLength ? plateInputError(value, required, maxLength) : "";

  useEffect(() => {
    inputRef.current?.setCustomValidity(assisted ? plateInputError(value, required, maxLength) : lengthError);
  }, [assisted, lengthError, maxLength, required, value]);

  const choosePrefix = (prefix: string) => {
    if (disabled) return;
    // Cambiar las letras conserva los dígitos, incluso si el usuario debe acortarlos después.
    onChange(prefix + (parts?.digits ?? ""));
    setPrefixesOpen(false);
    setAllPrefixes(false);
    inputRef.current?.focus({ preventScroll: true });
  };

  const paste = (event: ClipboardEvent<HTMLInputElement>, preservePrefix: boolean) => {
    event.preventDefault();
    const nextValue = plateFromPaste(event.clipboardData.getData("text"), maxLength, preservePrefix ? parts?.prefix : "");
    setMode(splitDominicanPlate(nextValue) ? "assisted" : "full");
    setPrefixesOpen(false);
    setAllPrefixes(false);
    onChange(nextValue);
  };

  const prefixButton = (prefix: string, description?: string) => (
    <button
      key={prefix}
      type="button"
      disabled={disabled}
      aria-label={`${prefix} · ${description ?? prefixDescriptions.get(prefix)}`}
      aria-pressed={parts?.prefix === prefix}
      onClick={() => choosePrefix(prefix)}
      className={`min-h-11 min-w-0 rounded-xl border px-2 py-2 text-left text-sm disabled:opacity-50 ${parts?.prefix === prefix ? "border-primary bg-primary/10 text-primary" : "border-border bg-card hover:bg-muted"}`}
    >
      <span className={`block font-mono font-bold ${description ? "" : "text-center"}`}>{prefix}</span>
      {description ? <span className="mt-0.5 block text-xs leading-4 text-muted-foreground">{description}</span> : null}
    </button>
  );

  return (
    <div className="@container min-w-0">
      <label htmlFor={id} className="mb-1 block text-xs font-medium text-foreground">{label}</label>
      <div className="flex min-h-12 overflow-hidden rounded-xl border border-border bg-card focus-within:ring-2 focus-within:ring-primary/25">
        {assisted ? <button
          type="button"
          disabled={disabled}
          aria-label={parts.prefix ? `Cambiar prefijo ${parts.prefix}` : "Elegir prefijo"}
          aria-expanded={pickerOpen}
          aria-controls={`${id}-prefixes`}
          onClick={() => setPrefixesOpen(!pickerOpen)}
          className="flex min-w-24 shrink-0 items-center justify-between gap-2 border-r border-border bg-muted/40 px-3 font-mono font-semibold text-primary disabled:opacity-50"
        >
          {parts.prefix || "Prefijo"}<FiChevronDown aria-hidden="true" />
        </button> : null}
        <input
          key="plate-input"
          id={id}
          ref={inputRef}
          type="text"
          inputMode={assisted ? "numeric" : "text"}
          enterKeyHint={required ? "next" : "search"}
          autoComplete="off"
          autoCapitalize="characters"
          spellCheck={false}
          aria-label={assisted ? "Números de la placa" : label}
          aria-describedby={lengthError ? `${id}-error` : undefined}
          disabled={disabled}
          required={required}
          maxLength={assisted ? Math.max(0, maxLength - parts.prefix.length) : maxLength}
          value={assisted ? parts.digits : value}
          onChange={(event) => onChange(assisted ? parts.prefix + event.target.value.replace(/\D/g, "").slice(0, Math.max(0, maxLength - parts.prefix.length)) : event.target.value.toUpperCase())}
          onPaste={(event) => paste(event, assisted)}
          onKeyDown={(event) => { if (event.key === "Enter" && !required) { event.preventDefault(); event.currentTarget.blur(); } }}
          placeholder={assisted ? "Ej. 001234" : "Ej. AA001234"}
          className="min-h-12 min-w-0 flex-1 rounded-none border-0 bg-transparent px-3 font-mono text-base tracking-wide focus:outline-none focus:ring-0"
        />
      </div>
      {pickerOpen ? (
        <div id={`${id}-prefixes`} className="mt-2 max-h-[min(40dvh,16rem)] overflow-y-auto overscroll-contain rounded-xl border border-border bg-muted/25 p-2">
          {allPrefixes ? (
            <div className="space-y-3">
              {PLATE_PREFIX_GROUPS.map((group) => (
                <fieldset key={group.label}>
                  <legend className="mb-2 text-xs font-semibold text-muted-foreground">{group.label}</legend>
                  <div className="grid grid-cols-2 gap-1.5">{group.prefixes.map(([prefix, description]) => prefixButton(prefix, description))}</div>
                </fieldset>
              ))}
            </div>
          ) : <div className="grid grid-cols-4 gap-1">{COMMON_PLATE_PREFIXES.map((prefix) => prefixButton(prefix))}</div>}
          <button type="button" disabled={disabled} onClick={() => setAllPrefixes(!allPrefixes)} className="mt-1 min-h-11 w-full rounded-lg px-2 text-sm font-medium text-primary hover:bg-primary/5 disabled:opacity-50">{allPrefixes ? "Prefijos frecuentes" : "Más prefijos"}</button>
        </div>
      ) : null}
      {lengthError ? <p id={`${id}-error`} role="alert" className="mt-1 text-xs text-destructive">{lengthError}</p> : null}
      {assisted || parts ? (
        <button type="button" disabled={disabled} onClick={() => { setMode(assisted ? "full" : "assisted"); setPrefixesOpen(false); }} className="mt-1 min-h-11 text-left text-xs font-medium text-primary underline-offset-4 hover:underline disabled:opacity-50">
          {assisted ? "Escribir placa completa" : "Usar prefijo y números"}
        </button>
      ) : null}
    </div>
  );
}

/** La búsqueda por cliente nunca se usa como sugerencia de placa al crear un vehículo. */
export function PlateSearchInput({ value, onChange }: { value: string; onChange: (query: string, creationSearch?: string) => void }) {
  const [byVehicle, setByVehicle] = useState(false);
  const plateDraft = useRef(value);
  const vehicleDraft = useRef("");
  const id = useId();

  const switchSearch = (nextByVehicle: boolean) => {
    if (nextByVehicle === byVehicle) return;
    if (byVehicle) vehicleDraft.current = value;
    else plateDraft.current = value;
    setByVehicle(nextByVehicle);
    const nextValue = nextByVehicle ? vehicleDraft.current : plateDraft.current;
    onChange(nextValue, nextByVehicle ? "" : nextValue);
  };

  return (
    <div className="space-y-2">
      <div role="group" aria-label="Buscar vehículo por" className="grid grid-cols-2 gap-1 rounded-xl bg-muted p-1">
        {[false, true].map((vehicleSearch) => (
          <button key={String(vehicleSearch)} type="button" aria-pressed={byVehicle === vehicleSearch} onClick={() => switchSearch(vehicleSearch)} className={`min-h-11 rounded-lg px-2 text-sm font-medium ${byVehicle === vehicleSearch ? "bg-card text-foreground shadow-sm" : "text-muted-foreground"}`}>{vehicleSearch ? "Cliente o vehículo" : "Placa"}</button>
        ))}
      </div>
      {byVehicle ? (
        <label htmlFor={id} className="relative block">
          <span className="sr-only">Buscar por cliente o vehículo</span>
          <FiSearch aria-hidden="true" className="pointer-events-none absolute left-3.5 top-1/2 size-5 -translate-y-1/2 text-muted-foreground" />
          <input id={id} type="search" enterKeyHint="search" autoComplete="off" value={value} onChange={(event) => onChange(event.target.value, "")} placeholder="Nombre, marca o modelo" className="min-h-12 w-full bg-card pl-11 text-base" />
        </label>
      ) : <PlateInput value={value} onChange={(plate) => onChange(plate, plate)} label="Buscar placa" />}
    </div>
  );
}
