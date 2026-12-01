import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useRef, useState, type ComponentProps, type KeyboardEvent, type ReactNode } from "react";
import { FiCheck, FiChevronDown, FiSearch, FiTrash2 } from "react-icons/fi";
import type { Inventory } from "@/api/Inventory";
import type { SearchableSelectOption } from "@/components/ui/SearchableSelect";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { PickerSheet } from "@/components/ui/PickerSheet";
import { useCompactViewport } from "@/components/ui/useCompactViewport";
import { calculateLine } from "@/modules/preInvoices/preInvoiceCalculations";
import { CHANGE_INTERVAL_OPTIONS, CHANGE_TIME_OPTIONS, DEFAULT_CHANGE_CODE, intervalCodeFromVehicle, nextChangeMileage, timeCodeFromVehicle } from "@/modules/vehicles/oilChangeSchedule";
import type { Vehiculo } from "@/Types/vehiculo";

/**
 * Componentes y helpers compartidos entre la Pre-Factura de taller (PreFacturaView) y la
 * Facturación directa (FacturaView): ambas pantallas capturan vehículo + productos con el
 * mismo flujo (buscador de placa, alta rápida de producto por código/descripción, grid de
 * líneas editable) y calculan el ITBIS de la misma forma, así que viven en un solo lugar
 * para no divergir con el tiempo.
 */

export interface DraftLine {
  productId: number;
  description: string;
  unit: string;
  stock: number;
  taxable: boolean;
  quantity: number;
  unitPrice: number;
  discountPercent: number;
}

// Formato fijo «RD$1,234.50»: con `es-DO` + `currency: "DOP"`, Chrome en Android (sin datos de es-DO)
// mostraba «DOP 1000,00», sin la coma de miles.
const moneyAmount = new Intl.NumberFormat("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
export const money = {
  format: (value: number) => `${value < 0 ? "-" : ""}RD$${moneyAmount.format(Math.abs(value))}`,
};
export const number = new Intl.NumberFormat("en-US", { maximumFractionDigits: 2 });

const paymentNumber = new Intl.NumberFormat("en-US", {
  minimumFractionDigits: 0,
  maximumFractionDigits: 2,
});

export function formatPaymentAmount(value: number): string {
  if (value === 0) return "";
  return paymentNumber.format(Number.isFinite(value) && value >= 0 ? value : 0);
}

function formatPaymentDraft(rawValue: string): string {
  const cleaned = rawValue.replace(/,/g, "").replace(/[^\d.]/g, "");
  if (!cleaned) return "";
  const decimalIndex = cleaned.indexOf(".");
  const hasDecimal = decimalIndex >= 0;
  const integerPart = (hasDecimal ? cleaned.slice(0, decimalIndex) : cleaned).replace(/^0+(?=\d)/, "") || "0";
  const decimalPart = hasDecimal ? cleaned.slice(decimalIndex + 1).replace(/\./g, "").slice(0, 2) : "";
  const formattedInteger = Number(integerPart).toLocaleString("en-US", { maximumFractionDigits: 0 });
  return `${formattedInteger}${hasDecimal ? `.${decimalPart}` : ""}`;
}

/**
 * Monto editable con coma de miles («1,250.75»): se formatea mientras se escribe y el valor numérico
 * sale por `onChange`. El 0 se muestra vacío (usar `placeholder`).
 */
export function AmountInput({ value, onChange, ...props }: Omit<ComponentProps<"input">, "value" | "onChange" | "type" | "inputMode"> & {
  value: number;
  onChange: (value: number) => void;
}) {
  // Texto en edición solo mientras el campo tiene el foco; sin foco se muestra el valor formateado.
  const [draft, setDraft] = useState<string | null>(null);
  return (
    <input
      {...props}
      type="text"
      inputMode="decimal"
      autoComplete="off"
      value={draft ?? formatPaymentAmount(value)}
      onFocus={(event) => {
        setDraft(formatPaymentAmount(value));
        event.currentTarget.select();
        props.onFocus?.(event);
      }}
      onChange={(event) => {
        const nextDraft = formatPaymentDraft(event.target.value);
        setDraft(nextDraft);
        onChange(nextDraft ? Number(nextDraft.replace(/,/g, "")) : 0);
      }}
      onBlur={(event) => {
        setDraft(null);
        props.onBlur?.(event);
      }}
    />
  );
}

export function PaymentAmountInput({ label, value, onChange }: {
  label: string;
  value: number;
  onChange: (value: number) => void;
}) {
  const focusedRef = useRef(false);
  const [draft, setDraft] = useState(() => formatPaymentAmount(value));

  useEffect(() => {
    if (!focusedRef.current) setDraft(formatPaymentAmount(value));
  }, [value]);

  return (
    <input
      aria-label={`Monto en ${label.toLowerCase()}`}
      inputMode="decimal"
      value={draft}
      onFocus={(event) => {
        focusedRef.current = true;
        event.currentTarget.select();
      }}
      onChange={(event) => {
        const nextDraft = formatPaymentDraft(event.target.value);
        setDraft(nextDraft);
        onChange(nextDraft ? Number(nextDraft.replace(/,/g, "")) : 0);
      }}
      onBlur={() => {
        focusedRef.current = false;
        setDraft(formatPaymentAmount(value));
      }}
      className="w-full pl-10 text-right font-semibold tabular-nums"
    />
  );
}

export function PaymentMethodFields({ cashAmount, cardAmount, checkAmount, onCashChange, onCardChange, onCheckChange }: {
  cashAmount: number;
  cardAmount: number;
  checkAmount: number;
  onCashChange: (value: number) => void;
  onCardChange: (value: number) => void;
  onCheckChange: (value: number) => void;
}) {
  const methods = [
    { label: "Efectivo", value: cashAmount, onChange: onCashChange },
    { label: "Tarjeta", value: cardAmount, onChange: onCardChange },
    { label: "Cheque", value: checkAmount, onChange: onCheckChange },
  ];

  return (
    <div className="grid gap-2 min-[420px]:grid-cols-3">
      {methods.map((method) => (
        <label key={method.label} className="block min-w-0 rounded-xl border border-border bg-card p-2.5 shadow-sm">
          <span className="mb-1.5 block text-[11px] font-medium text-foreground">{method.label}</span>
          <span className="relative block">
            <span className="pointer-events-none absolute inset-y-0 left-3 flex items-center text-[11px] font-semibold text-muted-foreground">RD$</span>
            <PaymentAmountInput label={method.label} value={method.value} onChange={method.onChange} />
          </span>
        </label>
      ))}
    </div>
  );
}

export function Field({ label, children, wide = false, className = "" }: { label: string; children: ReactNode; wide?: boolean; className?: string }) {
  return <label className={`block [&_input]:w-full ${wide ? "md:col-span-2 xl:col-span-1" : ""} ${className}`}><FieldLabel>{label}</FieldLabel>{children}</label>;
}

export function FieldLabel({ children }: { children: ReactNode }) {
  return <span className="mb-1 block text-xs font-medium text-foreground">{children}</span>;
}

export function Stat({ icon, label, value, wide = false }: { icon: ReactNode; label: string; value: string; wide?: boolean }) {
  return <div className={wide ? "col-span-2" : undefined}><dt className="flex items-center gap-1.5 text-xs text-muted-foreground">{icon}{label}</dt><dd className="mt-1 truncate font-medium">{value || "—"}</dd></div>;
}

export function TotalRow({ label, value }: { label: string; value: number }) {
  return <div className="flex justify-between gap-4 text-muted-foreground"><span>{label}</span><span className="tabular-nums text-foreground">{money.format(value)}</span></div>;
}

export function message(error: unknown, fallback: string) {
  return error instanceof Error ? error.message : fallback;
}

export function isRequestCanceled(error: unknown) {
  return error instanceof DOMException && error.name === "AbortError"
    || error instanceof Error && (error.name === "CanceledError" || error.message.toLowerCase() === "canceled");
}

export async function loadAllPages<T>(loadPage: (page: number) => Promise<{ items: T[]; totalPages: number }>): Promise<T[]> {
  const firstPage = await loadPage(1);
  if (firstPage.totalPages <= 1) return firstPage.items;
  const remainingPages = await Promise.all(Array.from(
    { length: firstPage.totalPages - 1 },
    (_, index) => loadPage(index + 2),
  ));
  return [firstPage, ...remainingPages].flatMap((page) => page.items);
}

export function sortOptions<T extends SearchableSelectOption>(options: T[]): T[] {
  return [...options].sort((left, right) => left.text.localeCompare(right.text, "es", { sensitivity: "base" }));
}

/** Códigos «Cambios cada» / «Tiempo» que el legacy preselecciona al elegir el vehículo (2000 / 1 MES si no tiene). */
export function vehicleChangeCodes(vehicle: Pick<Vehiculo, "kmsCam" | "tieCam"> | null) {
  return {
    intervalCode: (vehicle && intervalCodeFromVehicle(vehicle.kmsCam)) || DEFAULT_CHANGE_CODE,
    timeCode: (vehicle && timeCodeFromVehicle(vehicle.tieCam)) || DEFAULT_CHANGE_CODE,
  };
}

/**
 * Bloque «KMS / MILLAS · Cambios cada · Tiempo · Próx. Cambio» de la pantalla legacy de Pre Factura.
 * Devuelve un fragmento para que cada campo ocupe su celda en la grilla de la pantalla.
 */
export function ChangeScheduleFields({ currentMileage, intervalCode, timeCode, nextChangeDate, disabled = false, mileageRequired = true, mileagePlaceholder, onCurrentMileageChange, onIntervalCodeChange, onTimeCodeChange, onNextChangeDateChange }: {
  currentMileage: number;
  intervalCode: number;
  timeCode: number;
  nextChangeDate?: string;
  disabled?: boolean;
  /** La pre-factura se puede guardar sin kilometraje (pedido del usuario, 2026-11-06); la factura lo sigue exigiendo. */
  mileageRequired?: boolean;
  mileagePlaceholder?: string;
  onCurrentMileageChange: (value: number) => void;
  onIntervalCodeChange: (code: number) => void;
  onTimeCodeChange: (code: number) => void;
  onNextChangeDateChange?: (value: string) => void;
}) {
  const nextMileage = nextChangeMileage(currentMileage, intervalCode);
  return (
    <>
      <Field label="KMS / MILLAS"><input disabled={disabled} required={mileageRequired} type="number" inputMode="numeric" min={0} step={1} value={currentMileage === 0 ? "" : currentMileage} onChange={(event) => onCurrentMileageChange(Number(event.target.value))} placeholder={mileagePlaceholder} /></Field>
      <Field label="Cambios cada"><select disabled={disabled} className="w-full" value={intervalCode} onChange={(event) => onIntervalCodeChange(Number(event.target.value))}>{CHANGE_INTERVAL_OPTIONS.map((option) => <option key={option.code} value={option.code}>{option.label}</option>)}</select></Field>
      <Field label="Tiempo"><select disabled={disabled} className="w-full" value={timeCode} onChange={(event) => onTimeCodeChange(Number(event.target.value))}>{CHANGE_TIME_OPTIONS.map((option) => <option key={option.code} value={option.code}>{option.label}</option>)}</select></Field>
      <Field label="Próx. Cambio"><input readOnly tabIndex={-1} value={nextMileage > 0 ? number.format(nextMileage) : ""} className="bg-muted/40 text-muted-foreground" /></Field>
      {onNextChangeDateChange ? <Field label="Próxima fecha"><input disabled={disabled} required type="date" value={nextChangeDate ?? ""} onChange={(event) => onNextChangeDateChange(event.target.value)} /></Field> : null}
    </>
  );
}

export function toVehicleOption(vehicle: Vehiculo): SearchableSelectOption {
  const description = (vehicle.desVeh || `${vehicle.desMar} ${vehicle.desMod}`).trim();
  const year = vehicle.anoVeh > 0 && !description.includes(String(vehicle.anoVeh)) ? ` · ${vehicle.anoVeh}` : "";
  return {
    value: String(vehicle.codVeh),
    text: `${vehicle.plaVeh.trim()} · ${vehicle.desVeh || `${vehicle.desMar} ${vehicle.desMod}`} · ${vehicle.nomCli}`,
    // Tarjeta de la hoja móvil: placa en negrita, vehículo y cliente debajo.
    sheetTitle: vehicle.plaVeh.trim(),
    sheetLines: [`${description}${year}`, vehicle.nomCli.trim()].filter(Boolean),
  };
}

/** Vehículo como "MARCA MODELO - COLOR" (p. ej. "TOYOTA COROLLA - BLANCO"); sin marca/modelo usa la descripción. */
export function vehicleTitle(vehicle: Pick<Vehiculo, "desMar" | "desMod" | "desCol" | "desVeh">) {
  const makeModel = `${vehicle.desMar} ${vehicle.desMod}`.trim();
  if (!makeModel) return vehicle.desVeh.trim();
  const color = vehicle.desCol.trim();
  return color ? `${makeModel} - ${color}` : makeModel;
}

/** Variante de pre-factura: el modelo del vehículo va primero y la placa después. */
export function toVehicleOptionModelFirst(vehicle: Vehiculo): SearchableSelectOption {
  const description = vehicleTitle(vehicle);
  const plate = vehicle.plaVeh.trim();
  return {
    value: String(vehicle.codVeh),
    text: [description, plate, vehicle.nomCli.trim()].filter(Boolean).join(" · "),
    // Tarjeta de la hoja móvil: modelo en negrita, placa y cliente debajo.
    sheetTitle: description || plate,
    sheetLines: [description ? plate : "", vehicle.nomCli.trim()].filter(Boolean),
  };
}

/** Precio con el que entra un producto a la línea: el de contado si existe, si no el de lista. */
export function defaultPrice(product: Inventory) {
  return product.preCon > 0 ? product.preCon : product.prePro;
}

export function toProductOption(product: Inventory): SearchableSelectOption {
  return buildProductOption(product, false);
}

/**
 * La pre-factura no descuenta existencias, así que permite elegir productos sin existencia;
 * facturas, cotizaciones y pedidos (`toProductOption`) los muestran deshabilitados.
 */
export function toPreInvoiceProductOption(product: Inventory): SearchableSelectOption {
  return buildProductOption(product, true);
}

function buildProductOption(product: Inventory, allowWithoutStock: boolean): SearchableSelectOption {
  const price = defaultPrice(product);
  const available = product.exiPro > 0;
  return {
    value: String(product.codPro),
    text: `#${product.codPro} · ${product.desPro.trim()} · ${available ? `Disponible ${number.format(product.exiPro)}` : allowWithoutStock ? "Sin existencia" : "No disponible"}`,
    // Sin existencia: se ve en la lista pero no se puede elegir (salvo en pre-factura).
    disabled: !available && !allowWithoutStock,
    // Tarjeta de la hoja móvil: descripción en negrita, medida y precio debajo, existencia a la derecha.
    sheetTitle: product.desPro.trim(),
    sheetLines: [[product.abrUni.trim(), money.format(price)].filter(Boolean).join(" · ")],
    sheetBadge: available ? { text: `Disponible ${number.format(product.exiPro)}`, tone: "success" } : { text: allowWithoutStock ? "Sin existencia" : "No disponible", tone: "danger" },
  };
}

/**
 * Clases de la fila rápida. `viewport`: pasa a una sola línea desde `lg` (ancho de pantalla).
 * `container`: pasa a una sola línea cuando la propia fila mide 46rem o más; así no se aprieta en
 * tablet horizontal, donde el menú lateral fijo le quita ~250 px. Literales completos para Tailwind.
 */
const QUICK_ADD_LAYOUT = {
  viewport: {
    root: "shrink-0 border-b border-border bg-muted/20 p-3",
    grid: "grid grid-cols-[minmax(0,1fr)_minmax(0,1.85fr)] gap-2 lg:grid-cols-[0.5fr_1.3fr_1.5fr_0.45fr_0.55fr_0.55fr_2.75rem] lg:items-center",
    description: "col-span-2 min-w-0 bg-muted/40 text-muted-foreground lg:col-span-1",
    details: "col-span-2 grid grid-cols-[minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)_auto] items-end gap-2 lg:contents",
    field: "min-w-0 lg:contents",
    caption: "mb-1 block text-[11px] font-medium text-muted-foreground lg:hidden",
    header: "mb-1 hidden gap-2 px-0.5 text-[11px] font-medium text-muted-foreground lg:grid lg:grid-cols-[0.5fr_1.3fr_1.5fr_0.45fr_0.55fr_0.55fr_2.75rem]",
  },
  container: {
    root: "@container shrink-0 border-b border-border bg-muted/20 p-3",
    grid: "grid grid-cols-[minmax(0,1fr)_minmax(0,1.85fr)] gap-2 @min-[46rem]:grid-cols-[0.5fr_1.3fr_1.5fr_0.45fr_0.55fr_0.55fr_2.75rem] @min-[46rem]:items-center",
    description: "col-span-2 min-w-0 bg-muted/40 text-muted-foreground @min-[46rem]:col-span-1",
    details: "col-span-2 grid grid-cols-[minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)_auto] items-end gap-2 @min-[46rem]:contents",
    field: "min-w-0 @min-[46rem]:contents",
    caption: "mb-1 block text-[11px] font-medium text-muted-foreground @min-[46rem]:hidden",
    header: "mb-1 hidden gap-2 px-0.5 text-[11px] font-medium text-muted-foreground @min-[46rem]:grid @min-[46rem]:grid-cols-[0.5fr_1.3fr_1.5fr_0.45fr_0.55fr_0.55fr_2.75rem]",
  },
} as const;

export function QuickAddLine({ productOptions, searchProducts, resolveProduct, onAdd, onError, layout = "viewport", sheetOnTouch = false, capability = "create" }: {
  capability?: "create" | "modify";
  productOptions: SearchableSelectOption[];
  searchProducts: (search: string) => Promise<SearchableSelectOption[]>;
  resolveProduct: (code: number) => Promise<Inventory | null>;
  onAdd: (product: Inventory, quantity: number, unitPrice: number) => string | null | void;
  /** Errores al agregar varios productos desde la hoja móvil. Agregar una línea remonta este
   *  componente (cambia su `key`), así que el error local se perdería; el padre lo muestra. */
  onError?: (message: string) => void;
  /** Cuándo pasa a una sola línea: por ancho de pantalla (`lg`) o por el ancho de la propia fila. */
  layout?: keyof typeof QUICK_ADD_LAYOUT;
  /** Hoja de productos también en pantallas táctiles de 1280 px o más (tablet horizontal). */
  sheetOnTouch?: boolean;
}) {
  const styles = QUICK_ADD_LAYOUT[layout];
  const codeInputRef = useRef<HTMLInputElement>(null);
  const [codeInput, setCodeInput] = useState("");
  const [product, setProduct] = useState<Inventory | null>(null);
  const [quantity, setQuantity] = useState(1);
  const [unitPrice, setUnitPrice] = useState(0);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const compactViewport = useCompactViewport({ includeTouch: sheetOnTouch });
  const [sheetOpen, setSheetOpen] = useState(false);
  const [picked, setPicked] = useState<SearchableSelectOption[]>([]);

  // En pantallas táctiles no se enfoca solo: abriría el teclado y desplazaría la página hasta aquí.
  useEffect(() => { if (window.matchMedia?.("(pointer: fine)").matches) codeInputRef.current?.focus(); }, []);

  const applyProduct = (found: Inventory) => {
    setProduct(found);
    setCodeInput(String(found.codPro));
    setQuantity(1);
    setUnitPrice(defaultPrice(found));
    setError(null);
  };

  const resolveCode = async (raw: string) => {
    const trimmed = raw.trim();
    if (!trimmed) return;
    const code = Number(trimmed);
    if (!Number.isInteger(code) || code <= 0) { setError("Escribe un código válido."); return; }
    setLoading(true);
    setError(null);
    const found = await resolveProduct(code);
    setLoading(false);
    if (!found) { setError(`No se encontró el producto ${code}.`); setProduct(null); return; }
    applyProduct(found);
  };

  const commit = () => {
    if (!product) return;
    if (!(quantity > 0)) { setError("La cantidad debe ser mayor a cero."); return; }
    if (unitPrice < 0) { setError("El precio no puede ser negativo."); return; }
    const addError = onAdd(product, quantity, unitPrice);
    setError(addError ?? null);
  };

  const handleCodeKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key !== "Enter") return;
    event.preventDefault();
    if (product && String(product.codPro) === codeInput.trim()) commit();
    else void resolveCode(codeInput);
  };

  const handleCodeBlur = () => {
    if (!codeInput.trim()) return;
    if (product && String(product.codPro) === codeInput.trim()) return;
    void resolveCode(codeInput);
  };

  const handleCommitKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key !== "Enter") return;
    event.preventDefault();
    commit();
  };

  const chooseByName = async (value: string) => {
    const code = Number(value);
    if (!code) return;
    const found = await resolveProduct(code);
    if (found) applyProduct(found);
  };

  // Móvil y tablet: los productos marcados en la hoja entran directo a la tabla con cantidad 1 y su precio.
  const addPicked = async (chosen: SearchableSelectOption[]) => {
    if (chosen.length === 0) return;
    setLoading(true);
    setError(null);
    const found = await Promise.all(chosen.map((option) => resolveProduct(Number(option.value))));
    setLoading(false);
    const errors: string[] = [];
    chosen.forEach((option, index) => {
      const item = found[index];
      if (!item) { errors.push(`No se encontró el producto ${option.value}.`); return; }
      const addError = onAdd(item, 1, defaultPrice(item));
      if (addError) errors.push(addError);
    });
    if (errors.length > 0) (onError ?? setError)(errors.join(" "));
  };

  const pickedCount = picked.length;

  return (
    <div className={styles.root}>
      {/* En una sola línea (tablet horizontal, escritorio) las etiquetas de cada campo van arriba, visibles. */}
      <div className={styles.header} aria-hidden="true"><span>Código</span><span>Producto</span><span>Descripción</span><span>Medida</span><span>Cantidad</span><span>Precio</span><span /></div>
      <div className={styles.grid}>
        <input ref={codeInputRef} aria-label="Código" inputMode="numeric" pattern="[1-9][0-9]*" placeholder="Código" value={codeInput} onChange={(event) => setCodeInput(event.target.value.replace(/\D/g, "").replace(/^0+/, ""))} onKeyDown={handleCodeKeyDown} onBlur={handleCodeBlur} className="min-w-0 font-mono" />
        {compactViewport ? (
          <Access capability={capability}>
            <button type="button" onClick={() => setSheetOpen(true)} disabled={loading} aria-haspopup="dialog" className="flex min-h-11 w-full min-w-0 items-center gap-2 rounded-xl border border-border bg-background pl-3 pr-2 text-left text-sm text-muted-foreground disabled:opacity-60">
              <FiSearch aria-hidden="true" className="size-4 shrink-0" />
              <span className="min-w-0 flex-1 truncate">Buscar productos</span>
              <FiChevronDown aria-hidden="true" className="size-4 shrink-0" />
            </button>
          </Access>
        ) : (
          <SearchableSelect label="Buscar producto" value="" options={productOptions} placeholder="Buscar por descripción" searchOptions={searchProducts} onChange={(value) => void chooseByName(value)} />
        )}
        <input aria-label="Descripción" value={product?.desPro.trim() ?? ""} placeholder="Descripción" readOnly className={styles.description} />
        <div className={styles.details}>
          <label className={styles.field}><span className={styles.caption}>Medida</span><input aria-label="Medida" value={product?.abrUni.trim() ?? ""} placeholder="—" readOnly className="w-full min-w-0 bg-muted/40 text-muted-foreground" /></label>
          <label className={styles.field}><span className={styles.caption}>Cantidad</span><input aria-label="Cantidad" type="number" inputMode="decimal" min={0.01} step="0.01" value={quantity === 0 ? "" : quantity} onChange={(event) => setQuantity(Number(event.target.value))} onKeyDown={handleCommitKeyDown} className="w-full min-w-0" /></label>
          <label className={styles.field}><span className={styles.caption}>Precio</span><input aria-label="Precio" type="number" inputMode="decimal" min={0} step="0.01" value={unitPrice} onChange={(event) => setUnitPrice(Number(event.target.value))} onKeyDown={handleCommitKeyDown} className="w-full min-w-0" /></label>
          <Access capability={capability}><button type="button" onClick={commit} disabled={!product || loading} className="grid size-11 place-items-center rounded-lg bg-emerald-600 text-white disabled:opacity-40" aria-label="Agregar producto a la tabla"><FiCheck /></button></Access>
        </div>
      </div>
      {sheetOpen ? (
        <PickerSheet
          title="Buscar productos"
          searchPlaceholder="Buscar producto"
          showCode
          options={productOptions}
          selected={picked.map((option) => option.value)}
          multiple
          searchOptions={searchProducts}
          confirmLabel={pickedCount === 0 ? "Agregar" : `Agregar ${pickedCount} ${pickedCount === 1 ? "producto" : "productos"}`}
          onConfirm={(chosen) => void addPicked(chosen)}
          onChange={setPicked}
          onClose={() => { setSheetOpen(false); setPicked([]); }}
        />
      ) : null}
      {loading ? <p className="mt-1.5 text-xs text-muted-foreground">Buscando...</p> : null}
      {error ? <p className="mt-1.5 text-xs text-destructive" role="alert">{error}</p> : null}
    </div>
  );
}

export function LineTable({ lines, updateLine, removeLine, readOnly = false, calculateTotals = calculateLine }: { readOnly?: boolean; lines: DraftLine[]; updateLine: (id: number, changes: Partial<DraftLine>) => void; removeLine: (id: number) => void; calculateTotals?: (line: DraftLine) => { total: number } }) {
  return (
    <>
      <div className="hidden overflow-x-auto lg:block"><table className="w-full min-w-[620px] text-[13px] [&_th]:py-1.5 [&_th]:px-2.5 [&_td]:py-1 [&_td]:px-2.5 [&_input:not([type=checkbox])]:min-h-8 [&_input:not([type=checkbox])]:py-1"><thead><tr><th>#</th><th className="w-[38%]">Descripción</th><th className="w-32">Cantidad</th><th className="w-36">Precio</th><th className="w-28">Desc. %</th><th className="text-right">Importe</th><th><span className="sr-only">Eliminar</span></th></tr></thead><tbody>{lines.map((line, index) => { const lineTotals = calculateTotals(line); return <tr key={line.productId}><td className="font-mono text-xs text-muted-foreground">{index + 1}</td><td><span className="block font-medium">{line.description}</span><span className="font-mono text-[11px] text-muted-foreground">Código {line.productId}{line.taxable ? " · ITBIS incluido" : " · Exento"}</span></td><td><div className="flex items-center gap-1.5"><input disabled={readOnly} aria-label={`Cantidad de ${line.description}`} type="number" inputMode="decimal" min={0.01} step="0.01" value={line.quantity === 0 ? "" : line.quantity} onChange={(event) => updateLine(line.productId, { quantity: Number(event.target.value) })} className="w-16" /><span className="text-xs text-muted-foreground">{line.unit || "—"}</span></div>{!readOnly ? <span className={`mt-0.5 block text-[11px] ${line.stock < line.quantity ? "font-semibold text-destructive" : "text-muted-foreground"}`}>Disp. {number.format(line.stock)}</span> : null}</td><td><input disabled={readOnly} aria-label={`Precio de ${line.description}`} type="number" inputMode="decimal" min={0} step="0.01" value={line.unitPrice} onChange={(event) => updateLine(line.productId, { unitPrice: Number(event.target.value) })} className="w-32" /></td><td><input disabled={readOnly} aria-label={`Descuento de ${line.description}`} type="number" inputMode="decimal" min={0} max={100} step="0.01" value={line.discountPercent === 0 ? "" : line.discountPercent} onChange={(event) => updateLine(line.productId, { discountPercent: Number(event.target.value) })} className="w-24" /></td><td className="text-right font-semibold tabular-nums">{money.format(lineTotals.total)}</td><td><button disabled={readOnly} type="button" onClick={() => removeLine(line.productId)} className="grid size-8 place-items-center rounded-lg text-destructive hover:bg-red-50 active:bg-red-100 disabled:opacity-40 pointer-coarse:size-11" aria-label={`Quitar ${line.description}`}><FiTrash2 /></button></td></tr>; })}</tbody></table></div>
      <ul className="grid grid-cols-1 gap-2.5 p-3 lg:hidden">
        {lines.map((line, index) => {
          const lineTotals = calculateTotals(line);
          return (
            <li key={line.productId} className="@container flex min-w-0 flex-col gap-2 rounded-xl border border-border bg-card p-3 shadow-sm">
              <div className="flex items-start justify-between gap-2">
                <div className="min-w-0">
                  <p className="line-clamp-2 break-words text-sm font-medium" title={line.description}>{line.description}</p>
                  <p className="mt-0.5 truncate font-mono text-[11px] text-muted-foreground">#{index + 1} · Cód. {line.productId}{line.taxable ? " · ITBIS" : " · Exento"}</p>
                </div>
                <button disabled={readOnly} type="button" onClick={() => removeLine(line.productId)} className="-mr-1 -mt-1 grid size-9 shrink-0 place-items-center rounded-lg text-destructive hover:bg-red-50 active:bg-red-100 disabled:opacity-40 pointer-coarse:size-11" aria-label={`Quitar ${line.description}`}><FiTrash2 className="size-4" /></button>
              </div>
              {/* Tarjeta angosta (2 por fila en móvil): Cantidad + Desc. % juntos y Precio a lo ancho; con espacio, los 3 en una fila. */}
              <div className="grid grid-cols-2 gap-2 @min-[16rem]:grid-cols-3">
                <label className="block min-w-0"><FieldLabel>Cantidad</FieldLabel><input disabled={readOnly} aria-label={`Cantidad de ${line.description}`} type="number" inputMode="decimal" min={0.01} step="0.01" value={line.quantity === 0 ? "" : line.quantity} onChange={(event) => updateLine(line.productId, { quantity: Number(event.target.value) })} className="w-full min-w-0" /></label>
                <label className="order-last col-span-2 block min-w-0 @min-[16rem]:order-none @min-[16rem]:col-span-1"><FieldLabel>Precio</FieldLabel><input disabled={readOnly} aria-label={`Precio de ${line.description}`} type="number" inputMode="decimal" min={0} step="0.01" value={line.unitPrice} onChange={(event) => updateLine(line.productId, { unitPrice: Number(event.target.value) })} className="w-full min-w-0" /></label>
                <label className="block min-w-0"><FieldLabel>Desc. %</FieldLabel><input disabled={readOnly} aria-label={`Descuento de ${line.description}`} type="number" inputMode="decimal" min={0} max={100} step="0.01" value={line.discountPercent === 0 ? "" : line.discountPercent} onChange={(event) => updateLine(line.productId, { discountPercent: Number(event.target.value) })} className="w-full min-w-0" /></label>
              </div>
              <div className="mt-auto flex flex-wrap items-center justify-between gap-x-2 gap-y-0.5 border-t border-border pt-2 text-xs">
                {!readOnly ? <span className={line.stock < line.quantity ? "font-semibold text-destructive" : "text-muted-foreground"}>Disp. {number.format(line.stock)}</span> : null}
                <strong className="text-sm font-semibold tabular-nums">{money.format(lineTotals.total)}</strong>
              </div>
            </li>
          );
        })}
      </ul>
    </>
  );
}
