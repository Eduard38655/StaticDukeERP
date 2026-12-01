import { useAccess } from "@/modules/security/useAccess";
import { Access } from "@/modules/security/PermissionAccess";
import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { FiCheck, FiFileText, FiFolder, FiPrinter, FiSave, FiSlash, FiTool, FiTrash2, FiX } from "react-icons/fi";
import { useNavigate } from "react-router-dom";
import {
  findCustomerById,
  getCustomerCatalogs,
  InsertarCliente,
  obtenerCustomer,
  type CreateCustomer,
  type Customer,
} from "@/api/Customer";
import { obtenerInventory, obtenerInventoryById, type Inventory } from "@/api/Inventory";
import { PageHeader } from "@/components/ui/PageHeader";
import { ActionBar, KbdHint } from "@/components/ui/ActionBar";
import { ErrorNotice } from "@/components/ui/StatusViews";
import { SearchableSelect, type SearchableSelectOption } from "@/components/ui/SearchableSelect";
import {
  cancelQuote,
  createQuote,
  getNextQuoteNumber,
  getQuote,
  getQuoteFormats,
  getQuotes,
  updateQuote,
  type Quote,
  type QuoteFormat,
  type QuoteStatus,
  type QuoteSummary,
  type SaveQuoteInput,
} from "@/modules/quotes/quoteApi";
import { calculateQuoteLine, calculateQuoteTotals } from "@/modules/quotes/quoteCalculations";
import { addSalesDocumentQuantities, isValidSalesDocumentLine } from "@/modules/salesOrders/salesDocumentValidation";
import Pagination from "../clientes/Pagination";
import CustomerCreationDialog from "../clientes/CustomerCreationDialog";
import {
  Field, FieldLabel, QuickAddLine, TotalRow,
  isRequestCanceled, message, money, number, toProductOption,
  type DraftLine,
} from "../facturas/components/facturacionShared";

/**
 * Cotización de venta (pantalla legacy "Cotización"): cliente con búsqueda y alta rápida,
 * condición de pago, líneas de productos con precio con ITBIS incluido, totales, comentario e
 * impresión con el formato elegido. Atajos legacy: F10 procesa, F5 va a productos, F9 abre una
 * cotización existente.
 */

interface ConditionOption {
  code: number;
  description: string;
}

const today = () => {
  const now = new Date();
  return new Date(now.getTime() - now.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
};

const toCustomerOption = (customer: Customer): SearchableSelectOption => ({
  value: String(customer.codcli),
  text: `${customer.nomcli.trim()} · #${customer.codcli}${customer.telcli.trim() && customer.telcli.trim() !== "-  -" ? ` · ${customer.telcli.trim()}` : ""}`,
});

export default function CotizacionView() {
  const navigate = useNavigate();
  const productCache = useRef(new Map<number, Inventory>());
  const customerCache = useRef(new Map<number, Customer>());
  const savingRef = useRef(false);

  const [nextNumber, setNextNumber] = useState("");
  const [loadedQuote, setLoadedQuote] = useState<Quote | null>(null);

  const [date, setDate] = useState(today);
  const [reference, setReference] = useState("");
  const [customer, setCustomer] = useState<Customer | null>(null);
  const [customerName, setCustomerName] = useState("");
  const [customerOptions, setCustomerOptions] = useState<SearchableSelectOption[]>([]);
  const [customerSelectKey, setCustomerSelectKey] = useState(0);
  const [customerCreation, setCustomerCreation] = useState<string | null>(null);
  const [conditions, setConditions] = useState<ConditionOption[]>([]);
  const [conditionId, setConditionId] = useState(1);

  const [productOptions, setProductOptions] = useState<SearchableSelectOption[]>([]);
  const [productSelectKey, setProductSelectKey] = useState(0);
  const [lines, setLines] = useState<DraftLine[]>([]);

  const [comment, setComment] = useState("");
  const [printAfterSave, setPrintAfterSave] = useState(true);
  const [formats, setFormats] = useState<QuoteFormat[]>([]);
  const [formatId, setFormatId] = useState(0);

  const [openModal, setOpenModal] = useState(false);
  const [cancelOpen, setCancelOpen] = useState(false);
  const [loadingQuote, setLoadingQuote] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [catalogLoadError, setCatalogLoadError] = useState<unknown>(null);
  const [retryingCatalogs, setRetryingCatalogs] = useState(false);
  const [saved, setSaved] = useState<{ number: string; total: number; updated: boolean } | null>(null);

  const canCreate = useAccess(10, "create");
  const canModify = useAccess(10, "modify");
  const canCreateCustomer = useAccess(39, "create");
  const canPrint = useAccess(35, "print");
  const readOnly = (loadedQuote ? !canModify : !canCreate) || loadedQuote !== null && !loadedQuote.isEditable;
  const customerTaxExempt = customer?.noitbi === 1;
  const totals = useMemo(() => calculateQuoteTotals(lines, customerTaxExempt), [lines, customerTaxExempt]);

  const refreshNextNumber = useCallback((signal?: AbortSignal) => {
    if (!canCreate) return;
    return getNextQuoteNumber(signal)
      .then(setNextNumber)
      .catch((reason: unknown) => { if (!isRequestCanceled(reason)) setNextNumber(""); });
  }, [canCreate]);

  // Clientes, condiciones de pago y productos iniciales: sin ellos no se puede capturar. Si falla alguno
  // (p. ej. 503 en frío), se guarda el error completo para mostrar Reintentar y el código de
  // seguimiento, y el reintento vuelve a pedir los tres (QA-UI-037).
  const loadCaptureCatalogs = useCallback((signal?: AbortSignal) => {
    const fail = (reason: unknown) => {
      if (!isRequestCanceled(reason)) setCatalogLoadError((current: unknown) => current ?? reason);
    };
    return Promise.all([
      getCustomerCatalogs(signal)
        .then((catalogs) => setConditions(catalogs.conditions))
        .catch(fail),
      obtenerCustomer("", 1, 25, signal)
        .then((response) => {
          response.items.forEach((item) => customerCache.current.set(item.codcli, item));
          setCustomerOptions(response.items.map(toCustomerOption));
        })
        .catch(fail),
      obtenerInventory("", 1, 20, signal)
        .then((response) => {
          const products = response.items.filter((item) => item.nulo === 0);
          products.forEach((item) => productCache.current.set(item.codPro, item));
          setProductOptions(products.map(toProductOption));
        })
        .catch(fail),
    ]);
  }, []);

  const retryCaptureCatalogs = () => {
    setCatalogLoadError(null);
    setRetryingCatalogs(true);
    void loadCaptureCatalogs().finally(() => setRetryingCatalogs(false));
  };

  useEffect(() => {
    const controller = new AbortController();
    if (!canCreate && !canModify) return () => controller.abort();
    void refreshNextNumber(controller.signal);
    void loadCaptureCatalogs(controller.signal);
    void getQuoteFormats(controller.signal)
      .then((response) => {
        setFormats(response);
        const preferred = response.find((format) => format.name.startsWith("1")) ?? response[0];
        if (preferred) setFormatId(preferred.id);
      })
      .catch(() => undefined);
    return () => controller.abort();
  }, [canCreate, canModify, refreshNextNumber, loadCaptureCatalogs]);

  const searchCustomers = async (search: string, signal?: AbortSignal): Promise<SearchableSelectOption[]> => {
    const response = await obtenerCustomer(search.trim(), 1, 25, signal);
    const active = response.items.filter((item) => item.nulo === 0);
    active.forEach((item) => customerCache.current.set(item.codcli, item));
    const options = active.map(toCustomerOption);
    setCustomerOptions(options);
    return options;
  };

  const searchProducts = async (search: string): Promise<SearchableSelectOption[]> => {
    const response = await obtenerInventory(search.trim(), 1, 20);
    const products = response.items.filter((item) => item.nulo === 0);
    products.forEach((item) => productCache.current.set(item.codPro, item));
    const options = products.map(toProductOption);
    setProductOptions(options);
    return options;
  };

  const resolveProductByCode = async (code: number): Promise<Inventory | null> => {
    const cached = productCache.current.get(code);
    if (cached) return cached.nulo === 0 ? cached : null;
    try {
      const found = await obtenerInventoryById(code);
      if (found.nulo !== 0) return null;
      productCache.current.set(found.codPro, found);
      return found;
    } catch {
      return null;
    }
  };

  const applyCustomer = (selected: Customer | null, keepCondition = false) => {
    setCustomer(selected);
    setCustomerName(selected?.nomcli.trim() ?? "");
    if (selected && !keepCondition && selected.codcon > 0) setConditionId(selected.codcon);
    if (selected) {
      const option = toCustomerOption(selected);
      setCustomerOptions((current) => [option, ...current.filter((item) => item.value !== option.value)]);
    }
  };

  const chooseCustomer = (value: string) => {
    setSaved(null);
    const code = Number(value);
    if (!code) { applyCustomer(null); return; }
    const cached = customerCache.current.get(code);
    if (cached) { applyCustomer(cached); return; }
    void findCustomerById(code).then((found) => applyCustomer(found)).catch(() => applyCustomer(null));
  };

  const createCustomer = async (customerToCreate: CreateCustomer) => {
    if (!canCreateCustomer) throw new Error("No tienes permiso para crear clientes.");
    const created = await InsertarCliente(customerToCreate);
    customerCache.current.set(created.codcli, created);
    applyCustomer(created);
    setCustomerSelectKey((current) => current + 1);
    setCustomerCreation(null);
  };

  const addProductLine = (product: Inventory, quantity: number, unitPrice: number) => {
    if (!isValidSalesDocumentLine({ quantity, unitPrice, discountPercent: 0 })) {
      return "Revisa cantidad y precio: usa como máximo dos decimales y valores dentro de los límites permitidos.";
    }
    const existingLine = lines.find((line) => line.productId === product.codPro);
    if (existingLine && addSalesDocumentQuantities(existingLine.quantity, quantity) === null) {
      return "Corrige la cantidad de la línea existente antes de agregar más unidades.";
    }
    setSaved(null);
    setLines((current) => {
      const existing = current.find((line) => line.productId === product.codPro);
      if (existing) {
        return current.map((line) =>
          line.productId === product.codPro ? { ...line, quantity: addSalesDocumentQuantities(line.quantity, quantity) ?? line.quantity } : line,
        );
      }
      return [
        ...current,
        {
          productId: product.codPro,
          description: product.desPro.trim(),
          unit: product.abrUni.trim(),
          stock: product.exiPro,
          taxable: product.itbPro === 1,
          quantity,
          unitPrice,
          discountPercent: 0,
        },
      ];
    });
    setProductSelectKey((current) => current + 1);
  };

  const updateLine = (productId: number, changes: Partial<DraftLine>) => {
    setSaved(null);
    setLines((current) => current.map((line) => (line.productId === productId ? { ...line, ...changes } : line)));
  };

  const clearForm = () => {
    setLoadedQuote(null);
    setDate(today());
    setReference("");
    setCustomer(null);
    setCustomerName("");
    setConditionId(1);
    setLines([]);
    setComment("");
    setError(null);
    setCustomerSelectKey((current) => current + 1);
    setProductSelectKey((current) => current + 1);
    void refreshNextNumber();
  };

  const loadQuote = async (targetNumber: string) => {
    setLoadingQuote(true);
    setError(null);
    setSaved(null);
    try {
      const quote = await getQuote(targetNumber);
      const products = await Promise.all(
        quote.lines.map((line) => obtenerInventoryById(line.productId).catch(() => null)),
      );
      products.forEach((product) => { if (product) productCache.current.set(product.codPro, product); });
      let loadedCustomer: Customer | null = null;
      try {
        loadedCustomer = await findCustomerById(quote.customerId);
        customerCache.current.set(loadedCustomer.codcli, loadedCustomer);
      } catch {
        loadedCustomer = null;
      }
      applyCustomer(loadedCustomer, true);
      setCustomerName(quote.customerName);
      setConditionId(quote.conditionId);
      setDate(quote.date.slice(0, 10));
      setReference(quote.reference);
      setComment(quote.comment);
      setLines(quote.lines.map((line, index) => ({
        productId: line.productId,
        description: line.description,
        unit: line.unit,
        stock: products[index]?.exiPro ?? 0,
        // El ITBIS guardado indica si la línea es gravada aunque el producto haya cambiado después.
        taxable: line.tax > 0 || (products[index]?.itbPro ?? 0) === 1,
        quantity: line.quantity,
        unitPrice: line.unitPrice,
        discountPercent: line.discountPercent,
      })));
      setLoadedQuote(quote);
      setCustomerSelectKey((current) => current + 1);
      setProductSelectKey((current) => current + 1);
    } catch (reason) {
      setError(message(reason, "No se pudo cargar la cotización."));
    } finally {
      setLoadingQuote(false);
    }
  };

  const goToPrint = (quoteNumber: string, autoPrint: boolean) => {
    const format = formats.find((item) => item.id === formatId);
    navigate(`/inventario/cotizacion/${quoteNumber}/imprimir`, {
      state: { autoPrint, formatId: format?.id, formatName: format?.name },
    });
  };

  const processQuote = async () => {
    if (savingRef.current || readOnly) return;
    setError(null);
    setSaved(null);
    if (!customer) { setError("Selecciona el cliente de la cotización."); return; }
    if (!customerName.trim()) { setError("El nombre del cliente no puede quedar vacío."); return; }
    if (!conditionId) { setError("Selecciona la condición de pago."); return; }
    if (lines.length === 0) { setError("Agrega al menos un producto a la cotización."); return; }
    if (lines.some((line) => !isValidSalesDocumentLine(line))) {
      setError("Revisa cantidad, precio y descuento: usa como máximo dos decimales y valores dentro de los límites permitidos.");
      return;
    }

    const input: SaveQuoteInput = {
      date: date || null,
      reference: reference.trim(),
      customerId: customer.codcli,
      customerName: customerName.trim(),
      conditionId,
      comment: comment.trim(),
      lines: lines.map((line) => ({
        productId: line.productId,
        quantity: line.quantity,
        unitPrice: line.unitPrice,
        discountPercent: line.discountPercent,
      })),
    };

    savingRef.current = true;
    setSaving(true);
    try {
      const updating = loadedQuote !== null;
      const result = updating ? await updateQuote(loadedQuote.number, input) : await createQuote(input);
      setSaved({ number: result.number, total: result.total, updated: updating });
      clearForm();
      if (printAfterSave && canPrint) goToPrint(result.number, true);
    } catch (reason) {
      setError(message(reason, "No se pudo guardar la cotización."));
    } finally {
      savingRef.current = false;
      setSaving(false);
    }
  };

  const confirmCancel = async (reason: string) => {
    if (!loadedQuote) return;
    const cancelled = await cancelQuote(loadedQuote.number, reason);
    setCancelOpen(false);
    setLoadedQuote(cancelled);
  };

  // Atajos del sistema legacy, registrados en window para que funcionen con cualquier foco.
  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.target instanceof Element && event.target.closest("dialog[open], [role=dialog]")) return;
      if (openModal || cancelOpen || customerCreation !== null) return;
      if (event.key === "F10") {
        event.preventDefault();
        void processQuote();
      } else if (event.key === "F5") {
        event.preventDefault();
        if (!readOnly) setProductSelectKey((current) => current + 1);
      } else if (event.key === "F9") {
        event.preventDefault();
        if (!saving) setOpenModal(true);
      } else if (event.key === "Escape") {
        setOpenModal((current) => {
          if (current) event.preventDefault();
          return false;
        });
      }
    };
    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  });

  const displayNumber = loadedQuote?.number ?? nextNumber;
  const conditionOptions = conditions.some((item) => item.code === conditionId) || !loadedQuote
    ? conditions
    : [...conditions, { code: conditionId, description: loadedQuote.conditionName || `Condición ${conditionId}` }];

  return (
    <section className="flex min-h-0 flex-col gap-3 text-[13px] xl:h-full" aria-labelledby="quote-title">
      <div className="shrink-0">
        <PageHeader
          id="quote-title"
          context="Inventario · Ventas"
          title="Cotización"
          description="Prepara una cotización para el cliente con precios con ITBIS incluido, guárdala e imprímela."
        />
      </div>

      <div className="shrink-0 rounded-2xl border border-[#cdd4ff] bg-[#f5f6ff] px-4 py-2.5 shadow-sm">
        <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
          <div className="flex flex-wrap items-center gap-3">
            <div>
              <p className="text-[10px] font-bold uppercase tracking-[.14em] text-primary">
                {loadedQuote ? "Cotización existente" : "Cotización nueva"}
              </p>
              <p className="font-mono text-lg font-bold tracking-tight">{displayNumber || "—"}</p>
            </div>
            {loadedQuote ? <StatusBadge status={loadedQuote.status} /> : null}
            {loadedQuote?.invoiceNumber ? <span className="text-xs text-muted-foreground">Factura {loadedQuote.invoiceNumber}</span> : null}
          </div>
          <div className="flex flex-wrap gap-2">
            {loadedQuote ? (
              <Access capability="print"><button type="button" onClick={() => goToPrint(loadedQuote.number, false)} className="inline-flex min-h-9 pointer-coarse:min-h-11 items-center gap-2 rounded-xl border border-border bg-card px-3 text-sm font-semibold hover:bg-muted">
                <FiPrinter />Imprimir
              </button></Access>
            ) : null}
            {loadedQuote?.isEditable ? (
              <Access capability="cancel"><button type="button" onClick={() => setCancelOpen(true)} className="inline-flex min-h-9 pointer-coarse:min-h-11 items-center gap-2 rounded-xl border border-red-200 bg-card px-3 text-sm font-semibold text-destructive hover:bg-red-50">
                <FiSlash />Anular
              </button></Access>
            ) : null}
            <button type="button" onClick={() => setOpenModal(true)} disabled={loadingQuote} className="inline-flex min-h-9 pointer-coarse:min-h-11 items-center gap-2 rounded-xl border border-primary/20 bg-card px-3 text-sm font-semibold text-primary hover:border-primary/40 hover:bg-primary/[.04] disabled:opacity-50">
              <FiFolder />
              {loadingQuote ? "Cargando..." : <><KbdHint>F9 · </KbdHint>Abrir cotización</>}
            </button>
          </div>
        </div>
      </div>

      <form onSubmit={(event) => { event.preventDefault(); void processQuote(); }} className="flex flex-col gap-3 [&_input:not([type=checkbox])]:min-h-9 [&_input:not([type=checkbox])]:py-1.5 [&_select]:min-h-9 [&_select]:py-1.5 xl:min-h-0 xl:flex-1">
        <fieldset disabled={readOnly || saving || loadingQuote} className="grid min-w-0 shrink-0 grid-cols-1 gap-3 lg:grid-cols-[minmax(0,1.4fr)_minmax(300px,.6fr)]">
          <div className="min-w-0 overflow-visible rounded-2xl border border-border bg-card shadow-sm">
            <div className="flex items-center gap-2.5 border-b border-border px-4 py-2.5">
              <div className="grid size-8 place-items-center rounded-xl bg-primary/[.08] text-primary"><FiFileText /></div>
              <div>
                <h2 className="text-sm font-semibold">Datos de la cotización</h2>
                <p className="text-xs text-muted-foreground">Busca el cliente por nombre, código o RNC, o créalo desde la lista.</p>
              </div>
            </div>
            <div className="grid grid-cols-1 gap-3 p-4 md:grid-cols-2 xl:grid-cols-4">
              <Field label="Fecha"><input type="date" required value={date} onChange={(event) => setDate(event.target.value)} /></Field>
              <Field label="Referencia"><input value={reference} maxLength={15} onChange={(event) => setReference(event.target.value)} placeholder="Opcional" /></Field>
              <Field label="Cliente" className="md:col-span-2">
                <SearchableSelect
                  key={customerSelectKey}
                  label="Cliente"
                  value={customer ? String(customer.codcli) : ""}
                  options={customerOptions}
                  placeholder="Buscar cliente por nombre o código"
                  disabled={readOnly}
                  searchOptions={searchCustomers}
                  createActionLabel="Crear cliente nuevo"
                  onCreateAction={canCreateCustomer ? (search) => setCustomerCreation(search) : undefined}
                  sheet={{ title: "Seleccionar cliente", showCode: true, touch: true }}
                  onChange={chooseCustomer}
                />
              </Field>
              {catalogLoadError ? (
                <div className="grid gap-1.5 md:col-span-2 xl:col-span-4">
                  <p className="text-xs font-semibold text-destructive">No se pudo cargar la lista de clientes, condiciones o productos.</p>
                  <ErrorNotice error={catalogLoadError} fallback="No se pudieron cargar los datos para capturar la cotización." onRetry={retryCaptureCatalogs} retrying={retryingCatalogs} />
                </div>
              ) : null}
              <Field label="Nombre" className="md:col-span-2"><input value={customerName} maxLength={100} onChange={(event) => setCustomerName(event.target.value)} placeholder="Nombre que aparece en la cotización" /></Field>
              <div className="block">
                <FieldLabel>Condición</FieldLabel>
                <SearchableSelect label="Condición" value={String(conditionId)} options={conditionOptions.map((condition) => ({ value: String(condition.code), text: condition.description }))} placeholder="Seleccionar condición" disabled={readOnly || saving} sheet={{ title: "Condición de pago", touch: true }} onChange={(value) => setConditionId(Number(value))} />
              </div>
              <Field label="RNC / Cédula"><input readOnly value={customer?.rnccli.trim() ?? ""} placeholder="—" className="bg-muted/40 text-muted-foreground" /></Field>
              {customerTaxExempt ? <p className="rounded-lg bg-amber-50 px-3 py-2 text-xs font-medium text-amber-700 md:col-span-2 xl:col-span-4">Este cliente está marcado como "No ITBIS": la cotización no lleva ITBIS.</p> : null}
            </div>
          </div>
          {/* Escritorio y tablet horizontal: a la derecha, arriba; móvil y tablet vertical: después de los productos. */}
          <QuoteTotalsCard totals={totals} className="hidden lg:flex lg:self-start" />
        </fieldset>

        <div className="flex flex-col overflow-visible rounded-2xl border border-border bg-card shadow-sm xl:min-h-[22rem] xl:flex-1">
          <div className="flex shrink-0 flex-col gap-0.5 border-b border-border px-4 py-2.5">
            <h2 className="text-sm font-semibold">Productos</h2>
            <p className="text-xs text-muted-foreground">El precio incluye ITBIS cuando el producto está gravado.<KbdHint> F5 vuelve al buscador de productos.</KbdHint></p>
          </div>
          {!readOnly && !saving ? <QuickAddLine key={productSelectKey} productOptions={productOptions} searchProducts={searchProducts} resolveProduct={resolveProductByCode} onAdd={addProductLine} onError={setError} layout="container" sheetOnTouch capability={loadedQuote ? "modify" : "create"} /> : null}
          <div className="min-h-40 xl:min-h-0 xl:flex-1 xl:overflow-y-auto">
            {lines.length > 0
              ? <QuoteLineTable lines={lines} readOnly={readOnly} customerTaxExempt={customerTaxExempt} updateLine={updateLine} removeLine={(productId) => setLines((current) => current.filter((item) => item.productId !== productId))} />
              : <div className="flex h-full min-h-40 items-center justify-center gap-2 p-4 text-xs text-muted-foreground"><FiTool className="size-4 shrink-0 text-primary/40" />Busca el primer producto para comenzar.</div>}
          </div>
        </div>

        <QuoteTotalsCard totals={totals} className="flex lg:hidden" />

        <div className="grid shrink-0 gap-3 rounded-2xl border border-border bg-card p-4 shadow-sm lg:grid-cols-[minmax(0,1fr)_auto_minmax(220px,280px)] lg:items-end">
          <label className="block">
            <FieldLabel>Comentario</FieldLabel>
            <input value={comment} maxLength={200} disabled={readOnly} onChange={(event) => setComment(event.target.value)} placeholder="Observaciones de la cotización" className="w-full" />
          </label>
          <label className="inline-flex min-h-9 pointer-coarse:min-h-11 cursor-pointer items-center gap-2 pr-2 text-sm font-medium">
            <input type="checkbox" checked={printAfterSave && canPrint} disabled={!canPrint} onChange={(event) => setPrintAfterSave(event.target.checked)} />
            Imprimir al procesar
          </label>
          <div className="block">
            <FieldLabel>Formato</FieldLabel>
            <SearchableSelect label="Formato" value={String(formatId)} options={formats.length ? formats.map((format) => ({ value: String(format.id), text: format.name })) : [{ value: "0", text: "1-> Cotizaciones" }]} placeholder="Seleccionar formato" sheet={{ title: "Formato de cotización", touch: true }} onChange={(value) => setFormatId(Number(value))} />
          </div>
          <div className="grid grid-cols-3 gap-2 lg:col-span-3 lg:flex lg:justify-end">
            <Access capability="create"><button type="button" onClick={() => { setSaved(null); clearForm(); }} disabled={saving} className="tap-target rounded-xl border border-border px-4 py-2.5 text-sm font-medium hover:bg-muted disabled:opacity-50">Nuevo</button></Access>
            <button type="button" onClick={() => setProductSelectKey((current) => current + 1)} disabled={readOnly} className="tap-target rounded-xl border border-border px-4 py-2.5 text-sm font-medium hover:bg-muted disabled:opacity-50"><KbdHint>F5 · </KbdHint>Productos</button>
            <button type="button" onClick={() => navigate(-1)} className="tap-target rounded-xl border border-border px-4 py-2.5 text-sm font-medium hover:bg-muted">Retornar</button>
          </div>
        </div>

        {error ? <p className="shrink-0 rounded-xl border border-red-100 bg-red-50 px-4 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}
        {saved ? (
          <div className="flex shrink-0 items-center gap-3 rounded-xl border border-primary/25 bg-primary/[.06] px-4 py-2.5 text-sm text-primary" role="status">
            <span className="grid size-8 shrink-0 place-items-center rounded-full bg-primary text-primary-foreground"><FiCheck /></span>
            <span className="flex-1"><strong className="block">Cotización {saved.number} {saved.updated ? "actualizada" : "registrada"}</strong>Total {money.format(saved.total)}</span>
            <Access capability="print"><button type="button" onClick={() => goToPrint(saved.number, false)} className="tap-target inline-flex shrink-0 items-center gap-1.5 rounded-lg border border-primary/30 bg-card px-3 py-1.5 text-xs font-semibold text-primary hover:bg-primary/10"><FiPrinter />Imprimir</button></Access>
          </div>
        ) : null}

        {/* Acción primaria fija al pie en móvil y tablet (QA-UI-010); en escritorio alto queda como pie normal. */}
        <ActionBar label={`Total${lines.length > 0 ? ` · ${lines.length} ${lines.length === 1 ? "producto" : "productos"}` : ""}`} value={money.format(totals.total)} desktop="actions-only" aria-label="Procesar cotización">
          <Access capability={loadedQuote ? "modify" : "create"}><button type="submit" disabled={saving || readOnly || lines.length === 0 || !customer} className="action-bar-primary inline-flex shrink-0 items-center justify-center gap-2 whitespace-nowrap rounded-2xl bg-primary px-6 text-base font-semibold text-primary-foreground shadow-sm hover:opacity-90 disabled:opacity-50 desktop-fit:min-h-11 desktop-fit:rounded-xl desktop-fit:text-sm">
            <FiSave className="size-5" />{saving ? "Procesando..." : loadedQuote ? <><KbdHint>F10 · </KbdHint>Guardar cambios</> : <><KbdHint>F10 · </KbdHint>Procesar</>}
          </button></Access>
        </ActionBar>
      </form>

      {openModal ? (
        <OpenQuoteModal
          onCancel={() => setOpenModal(false)}
          onSelect={(selected) => { setOpenModal(false); void loadQuote(selected); }}
        />
      ) : null}
      {cancelOpen && loadedQuote ? (
        <CancelQuoteDialog number={loadedQuote.number} onCancel={() => setCancelOpen(false)} onConfirm={confirmCancel} />
      ) : null}
      {customerCreation !== null ? (
        <CustomerCreationDialog
          suggestion={customerCreation}
          sourceLabel="Cotización"
          selectionLabel="cliente de esta cotización"
          onCancel={() => setCustomerCreation(null)}
          onCreate={createCustomer}
        />
      ) : null}
    </section>
  );
}

function QuoteTotalsCard({ totals, className }: { totals: { subtotal: number; discount: number; tax: number; total: number }; className: string }) {
  return (
    <aside className={`flex-col overflow-hidden rounded-2xl border border-[#cdd4ff] bg-[#f5f6ff] shadow-sm ${className}`} aria-label="Totales de la cotización">
      <div className="border-b border-[#dfe3ff] px-4 py-2.5"><p className="text-xs font-semibold uppercase tracking-[.14em] text-primary">Totales</p></div>
      <div className="space-y-1.5 p-4 text-sm">
        <TotalRow label="Sub total" value={totals.subtotal} />
        <TotalRow label="Descuento" value={-totals.discount} />
        <TotalRow label="ITBIS" value={totals.tax} />
        <div className="mt-2 flex items-end justify-between border-t border-[#dfe3ff] pt-2">
          <span className="font-semibold">Total</span>
          <strong className="text-2xl tracking-tight text-primary tabular-nums">{money.format(totals.total)}</strong>
        </div>
      </div>
    </aside>
  );
}

function StatusBadge({ status }: { status: QuoteStatus }) {
  const styles: Record<QuoteStatus, string> = {
    Activa: "bg-emerald-100 text-emerald-700",
    Anulada: "bg-red-100 text-red-700",
    Facturada: "bg-muted text-muted-foreground",
  };
  return <span className={`rounded-full px-2 py-0.5 text-xs font-semibold ${styles[status]}`}>{status}</span>;
}

function QuoteLineTable({ lines, readOnly, customerTaxExempt, updateLine, removeLine }: {
  lines: DraftLine[];
  readOnly: boolean;
  customerTaxExempt: boolean;
  updateLine: (id: number, changes: Partial<DraftLine>) => void;
  removeLine: (id: number) => void;
}) {
  return (
    <>
      <div className="hidden overflow-x-auto lg:block">
        <table className="w-full min-w-[720px] text-[13px] [&_td]:px-2.5 [&_td]:py-1 [&_th]:px-2.5 [&_th]:py-1.5 [&_input]:min-h-8 [&_input]:py-1">
          <thead>
            <tr>
              <th className="w-10">No.</th>
              <th className="w-20">Código</th>
              <th>Descripción</th>
              <th className="w-24">Unidad</th>
              <th className="w-28">Cantidad</th>
              <th className="w-32">Precio</th>
              <th className="w-24">Desc. %</th>
              <th className="w-32 text-right">Importe</th>
              <th className="w-10"><span className="sr-only">Quitar</span></th>
            </tr>
          </thead>
          <tbody>
            {lines.map((line, index) => {
              const lineTotals = calculateQuoteLine(line, customerTaxExempt);
              return (
                <tr key={line.productId}>
                  <td className="font-mono text-xs text-muted-foreground">{index + 1}</td>
                  <td className="font-mono text-xs">{line.productId}</td>
                  <td><span className="block font-medium">{line.description}</span><span className="text-[11px] text-muted-foreground">{line.taxable && !customerTaxExempt ? "ITBIS incluido" : "Exento"}</span></td>
                  <td className="text-xs">{line.unit || "—"}</td>
                  <td><input aria-label={`Cantidad de ${line.description}`} type="number" inputMode="decimal" min={0.01} step="0.01" disabled={readOnly} value={line.quantity === 0 ? "" : line.quantity} onChange={(event) => updateLine(line.productId, { quantity: Number(event.target.value) })} className="w-24" /></td>
                  <td><input aria-label={`Precio de ${line.description}`} type="number" inputMode="decimal" min={0} step="0.01" disabled={readOnly} value={line.unitPrice} onChange={(event) => updateLine(line.productId, { unitPrice: Number(event.target.value) })} className="w-28" /></td>
                  <td><input aria-label={`Descuento de ${line.description}`} type="number" inputMode="decimal" min={0} max={100} step="0.01" disabled={readOnly} value={line.discountPercent === 0 ? "" : line.discountPercent} onChange={(event) => updateLine(line.productId, { discountPercent: Number(event.target.value) })} className="w-20" /></td>
                  <td className="text-right font-semibold tabular-nums">{number.format(lineTotals.amount)}</td>
                  <td>{!readOnly ? <button type="button" onClick={() => removeLine(line.productId)} className="grid size-8 place-items-center rounded-lg text-muted-foreground hover:bg-red-50 hover:text-destructive active:bg-red-100 pointer-coarse:size-11" aria-label={`Quitar ${line.description}`}><FiTrash2 /></button> : null}</td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
      <ul className="grid grid-cols-1 gap-2.5 p-3 lg:hidden">
        {lines.map((line, index) => {
          const lineTotals = calculateQuoteLine(line, customerTaxExempt);
          return (
            <li key={line.productId} className="flex flex-col gap-2 rounded-xl border border-border bg-card p-3 shadow-sm">
              <div className="flex items-start justify-between gap-2">
                <div className="min-w-0">
                  <p className="truncate text-sm font-medium" title={line.description}>{line.description}</p>
                  <p className="mt-0.5 truncate font-mono text-[11px] text-muted-foreground">#{index + 1} · Cód. {line.productId} · {line.unit || "—"}</p>
                </div>
                {!readOnly ? <button type="button" onClick={() => removeLine(line.productId)} className="-mr-1 -mt-1 grid size-9 shrink-0 place-items-center rounded-lg text-muted-foreground hover:bg-red-50 hover:text-destructive active:bg-red-100 pointer-coarse:size-11" aria-label={`Quitar ${line.description}`}><FiTrash2 className="size-4" /></button> : null}
              </div>
              <div className="grid grid-cols-3 gap-2">
                <label className="block"><FieldLabel>Cantidad</FieldLabel><input aria-label={`Cantidad de ${line.description}`} type="number" inputMode="decimal" min={0.01} step="0.01" disabled={readOnly} value={line.quantity === 0 ? "" : line.quantity} onChange={(event) => updateLine(line.productId, { quantity: Number(event.target.value) })} className="w-full" /></label>
                <label className="block"><FieldLabel>Precio</FieldLabel><input aria-label={`Precio de ${line.description}`} type="number" inputMode="decimal" min={0} step="0.01" disabled={readOnly} value={line.unitPrice} onChange={(event) => updateLine(line.productId, { unitPrice: Number(event.target.value) })} className="w-full" /></label>
                <label className="block"><FieldLabel>Desc. %</FieldLabel><input aria-label={`Descuento de ${line.description}`} type="number" inputMode="decimal" min={0} max={100} step="0.01" disabled={readOnly} value={line.discountPercent === 0 ? "" : line.discountPercent} onChange={(event) => updateLine(line.productId, { discountPercent: Number(event.target.value) })} className="w-full" /></label>
              </div>
              <div className="flex items-center justify-between border-t border-border pt-2 text-xs">
                <span className="text-muted-foreground">Importe</span>
                <strong className="text-sm font-semibold tabular-nums">{number.format(lineTotals.amount)}</strong>
              </div>
            </li>
          );
        })}
      </ul>
    </>
  );
}

function CancelQuoteDialog({ number: quoteNumber, onCancel, onConfirm }: {
  number: string;
  onCancel: () => void;
  onConfirm: (reason: string) => Promise<void>;
}) {
  const submittingRef = useRef(false);
  const [reason, setReason] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (submittingRef.current) return;
    if (!reason.trim()) { setError("Escribe el motivo de la anulación."); return; }
    submittingRef.current = true;
    setSaving(true);
    setError(null);
    try {
      await onConfirm(reason.trim());
    } catch (failure) {
      setError(message(failure, "No se pudo anular la cotización."));
      setSaving(false);
    } finally {
      submittingRef.current = false;
    }
  };

  return (
    <div className="fixed inset-0 z-50 grid place-items-center bg-slate-950/50 p-4 backdrop-blur-[2px]" onMouseDown={(event) => { if (event.target === event.currentTarget && !saving) onCancel(); }}>
      <form onSubmit={submit} className="w-full max-w-md overflow-hidden rounded-2xl border border-border bg-card shadow-2xl" role="dialog" aria-modal="true" aria-labelledby="cancel-quote-title">
        <div className="border-b border-border px-6 py-4">
          <p className="text-xs font-semibold uppercase tracking-wider text-destructive">Anular cotización</p>
          <h2 id="cancel-quote-title" className="mt-1 font-mono text-xl font-bold">{quoteNumber}</h2>
          <p className="mt-1 text-sm text-muted-foreground">La cotización quedará anulada y no se podrá modificar.</p>
        </div>
        <div className="p-6">
          <label className="block">
            <FieldLabel>Motivo</FieldLabel>
            <input autoFocus value={reason} maxLength={100} onChange={(event) => setReason(event.target.value)} className="w-full" placeholder="Ej. El cliente desistió" />
          </label>
          {error ? <p className="mt-3 rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}
        </div>
        <div className="flex justify-end gap-3 border-t border-border bg-muted/30 px-6 py-4">
          <button type="button" onClick={onCancel} disabled={saving} className="rounded-xl border border-border bg-card px-4 py-2.5 text-sm font-medium hover:bg-muted disabled:opacity-50">Volver</button>
          <Access capability={"cancel"}><button type="submit" disabled={saving || !reason.trim()} className="rounded-xl bg-destructive px-4 py-2.5 text-sm font-semibold text-white disabled:opacity-50">{saving ? "Anulando..." : "Anular cotización"}</button></Access>
        </div>
      </form>
    </div>
  );
}

const QUOTE_LIST_PAGE_SIZE = 20;

function OpenQuoteModal({ onCancel, onSelect }: { onCancel: () => void; onSelect: (number: string) => void }) {
  const [search, setSearch] = useState("");
  const [activeSearch, setActiveSearch] = useState("");
  const [page, setPage] = useState(1);
  const [items, setItems] = useState<QuoteSummary[]>([]);
  const [totalItems, setTotalItems] = useState(0);
  const [totalPages, setTotalPages] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    void getQuotes(activeSearch, page, QUOTE_LIST_PAGE_SIZE, controller.signal)
      .then((response) => {
        setItems(response.items);
        setTotalItems(response.totalItems);
        setTotalPages(response.totalPages || 1);
        setError(null);
      })
      .catch((reason: unknown) => {
        if (!isRequestCanceled(reason)) setError(message(reason, "No se pudieron cargar las cotizaciones."));
      })
      .finally(() => setLoading(false));
    return () => controller.abort();
  }, [activeSearch, page]);

  const submitSearch = (event: FormEvent) => {
    event.preventDefault();
    setActiveSearch(search.trim());
    setPage(1);
  };

  return (
    <div className="fixed inset-0 z-50 grid place-items-center overflow-y-auto bg-slate-950/50 p-4 backdrop-blur-[2px]" onMouseDown={(event) => { if (event.target === event.currentTarget) onCancel(); }}>
      <div className="my-auto flex max-h-[85vh] w-full max-w-3xl flex-col overflow-hidden rounded-2xl border border-border bg-card shadow-2xl" role="dialog" aria-modal="true" aria-labelledby="open-quote-title">
        <div className="flex items-start justify-between gap-4 border-b border-border px-6 py-4">
          <div>
            <p className="text-xs font-semibold uppercase tracking-wider text-primary">Cotizaciones</p>
            <h2 id="open-quote-title" className="mt-1 text-xl font-bold">Abrir una cotización</h2>
            <p className="mt-1 text-sm text-muted-foreground">Las activas se pueden modificar o anular; las demás se abren solo para consultar o imprimir.</p>
          </div>
          <button type="button" onClick={onCancel} className="grid size-9 shrink-0 place-items-center rounded-lg text-muted-foreground hover:bg-muted" aria-label="Cerrar"><FiX /></button>
        </div>
        <form onSubmit={submitSearch} className="flex gap-2 border-b border-border px-6 py-3">
          <input autoFocus value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Buscar por número, cliente, código o referencia" className="flex-1 rounded-xl border border-border px-3 py-2 text-sm" />
          <button type="submit" className="rounded-xl border border-border bg-card px-4 py-2 text-sm font-semibold hover:bg-muted">Buscar</button>
        </form>
        <div className="min-h-0 flex-1 overflow-y-auto">
          {error ? <p className="m-4 rounded-xl border border-red-100 bg-red-50 px-4 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}
          {!error && !loading && items.length === 0 ? <p className="p-6 text-center text-sm text-muted-foreground">No se encontraron cotizaciones.</p> : null}
          {items.length > 0 ? (
            <table className="w-full text-left text-[13px]">
              <thead className="bg-muted/50 text-xs uppercase text-muted-foreground"><tr><th className="px-4 py-2">Número</th><th className="px-4 py-2">Cliente</th><th className="px-4 py-2">Referencia</th><th className="px-4 py-2 text-right">Total</th><th className="px-4 py-2">Estado</th></tr></thead>
              <tbody className="divide-y divide-border">
                {items.map((item) => (
                  <tr key={item.number} onClick={() => onSelect(item.number)} className="cursor-pointer hover:bg-muted/30">
                    <td className="px-4 py-2 font-mono"><span className="block">{item.number}</span><span className="block font-sans text-xs font-normal text-muted-foreground">{new Date(item.date).toLocaleDateString("es-DO")}</span></td>
                    <td className="px-4 py-2"><span className="block">{item.customerName}</span><span className="block font-mono text-xs text-muted-foreground">#{item.customerId}</span></td>
                    <td className="px-4 py-2">{item.reference || "—"}</td>
                    <td className="px-4 py-2 text-right tabular-nums">{money.format(item.total)}</td>
                    <td className="px-4 py-2"><StatusBadge status={item.status} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          ) : null}
        </div>
        <Pagination page={page} totalPages={totalPages} totalItems={totalItems} currentItems={items.length} cargando={loading} onPageChange={setPage} countLabel="cotizaciones" />
      </div>
    </div>
  );
}
