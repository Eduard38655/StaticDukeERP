import { useAccess } from "@/modules/security/useAccess";
import { Access } from "@/modules/security/PermissionAccess";
import { useCallback, useEffect, useRef, useState, type FormEvent, type ReactNode } from "react";
import { Link, useNavigate } from "react-router-dom";
import { FiArrowLeft, FiCheck, FiClipboard, FiPlus, FiPrinter, FiRefreshCw, FiSearch, FiTrash2, FiX } from "react-icons/fi";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { ActionBar, KbdHint } from "@/components/ui/ActionBar";
import {
  cancelAdjustment, createAdjustment, getAdjustment, getAdjustmentOptions, getAdjustmentProducts, getAdjustments, getAdjustmentUnits,
  type AdjustmentDocument, type AdjustmentFilter, type AdjustmentLineInput, type AdjustmentOptions,
  type AdjustmentPage, type AdjustmentProduct, type AdjustmentSummary, type AdjustmentUnit,
} from "./adjustmentApi";
import { adjustmentTotal, formatDate, insufficientProducts, money, quantities, roundMoney, todayInSantoDomingo, validAdjustmentLine } from "./adjustmentCalculations";
import { AdjustmentDocumentContent } from "./AdjustmentDocumentContent";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";

interface DraftLine extends AdjustmentLineInput { key: number; description: string; unit: string }
const inputClass = "h-10 w-full rounded-lg border border-border bg-background px-3 text-sm outline-none focus:border-primary focus:ring-2 focus:ring-primary/15 disabled:opacity-60";
const buttonClass = "tap-target pointer-coarse:min-w-11 inline-flex items-center justify-center gap-2 rounded-lg border border-border bg-card px-3 py-2 text-sm font-medium hover:bg-muted disabled:opacity-50 disabled:cursor-not-allowed";
const primaryClass = `${buttonClass} border-transparent bg-primary text-primary-foreground hover:bg-primary/90`;
const errorMessage = (error: unknown) => error instanceof Error ? error.message : "No se pudo completar la operación.";
const printFormats = [{ value: "half", text: "Media página" }, { value: "ticket", text: "Punto de ventas · 80 mm" }, { value: "full", text: "Página completa" }];

export default function InventoryAdjustmentsPage() {
  const navigate = useNavigate();
  const canRegister = useAccess(9);
  const canCreate = useAccess(9, "create");
  const canHistory = useAccess(34);
  const [tab, setTab] = useState<"new" | "history">(canCreate || !canHistory ? "new" : "history");
  const [options, setOptions] = useState<AdjustmentOptions | null>(null);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [optionsVersion, setOptionsVersion] = useState(0);
  const [busy, setBusy] = useState(false);
  const busyRef = useRef(false);
  const [date, setDate] = useState(todayInSantoDomingo);
  const [typeId, setTypeId] = useState("");
  const [warehouseId, setWarehouseId] = useState("");
  const warehouseRef = useRef("");
  const [comment, setComment] = useState("");
  const [reference, setReference] = useState("");
  const [products, setProducts] = useState<AdjustmentProduct[]>([]);
  const [productCache, setProductCache] = useState<Record<number, AdjustmentProduct>>({});
  const [productId, setProductId] = useState("");
  const [units, setUnits] = useState<AdjustmentUnit[]>([]);
  const [unitId, setUnitId] = useState("");
  const [unitsLoading, setUnitsLoading] = useState(false);
  const [quantity, setQuantity] = useState("1");
  const [price, setPrice] = useState("");
  const [lines, setLines] = useState<DraftLine[]>([]);
  const nextKey = useRef(1);
  const [createdNumber, setCreatedNumber] = useState<string | null>(null);
  const [format, setFormat] = useState("half");
  const [filter, setFilter] = useState<AdjustmentFilter>({ page: 1 });
  const [historyVersion, setHistoryVersion] = useState(0);
  const [history, setHistory] = useState<AdjustmentPage | null>(null);
  const [historyLoading, setHistoryLoading] = useState(false);
  const [document, setDocument] = useState<AdjustmentDocument | null>(null);
  const [cancelTarget, setCancelTarget] = useState<AdjustmentSummary | null>(null);
  const [cancelDate, setCancelDate] = useState(todayInSantoDomingo);
  const [reason, setReason] = useState("");
  const [cancelError, setCancelError] = useState("");
  const productPicker = useRef<HTMLDivElement>(null);
  const formRef = useRef<HTMLFormElement>(null);
  const readOnly = !canCreate || busy || createdNumber !== null;
  const total = adjustmentTotal(lines);
  const isEntry = options?.types.find((type) => type.id === Number(typeId))?.direction === 1;
  const selectedProduct = productCache[Number(productId)];
  const stocks = Object.fromEntries(Object.values(productCache).map((product) => [product.id, product.stock]));
  const insufficient = isEntry ? [] : insufficientProducts(lines, stocks);

  useEffect(() => {
    const controller = new AbortController();
    if (!canRegister) return;
    getAdjustmentOptions(controller.signal).then((value) => {
      setOptions(value);
      setWarehouseId((current) => current || String(value.warehouses.find((w) => w.name.toUpperCase() === "GENERAL")?.id ?? value.warehouses[0]?.id ?? ""));
    }).catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); });
    return () => controller.abort();
  }, [optionsVersion, canRegister]);

  const searchProducts = useCallback(async (search: string, signal?: AbortSignal) => {
    try {
      const values = await getAdjustmentProducts(search, Number(warehouseId), signal);
      if (signal?.aborted || warehouseRef.current !== warehouseId) return [];
      setProductCache((current) => ({ ...current, ...Object.fromEntries(values.map((value) => [value.id, value])) }));
      setProducts(values);
      return values.map((value) => ({ value: String(value.id), text: `${value.id} · ${value.name} · ${quantities.format(value.stock)} disponibles` }));
    } catch (failure) {
      if (!signal?.aborted) setError(errorMessage(failure));
      return [];
    }
  }, [warehouseId]);

  useEffect(() => {
    warehouseRef.current = warehouseId;
    if (!warehouseId) return;
    const controller = new AbortController();
    getAdjustmentProducts("", Number(warehouseId), controller.signal).then((values) => {
      if (controller.signal.aborted || warehouseRef.current !== warehouseId) return;
      setProductCache((current) => ({ ...current, ...Object.fromEntries(values.map((value) => [value.id, value])) }));
      setProducts(values);
    }).catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); });
    return () => controller.abort();
  }, [warehouseId, searchProducts, historyVersion]);

  useEffect(() => {
    const controller = new AbortController();
    if (!productId) return;
    getAdjustmentUnits(Number(productId), controller.signal).then((values) => {
      setUnits(values);
      setUnitId(String(values[0]?.id ?? ""));
      setPrice(values[0] ? String(roundMoney(values[0].cost)) : "");
      if (!values.length) setError("Este producto no tiene unidades activas con factor 1.");
    }).catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); })
      .finally(() => { if (!controller.signal.aborted) setUnitsLoading(false); });
    return () => controller.abort();
  }, [productId]);

  useEffect(() => {
    if (tab !== "history" || !canHistory) return;
    const controller = new AbortController();
    getAdjustments(filter, controller.signal).then(setHistory)
      .catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); })
      .finally(() => { if (!controller.signal.aborted) setHistoryLoading(false); });
    return () => controller.abort();
  }, [tab, filter, historyVersion, canHistory]);

  useEffect(() => {
    const keydown = (event: KeyboardEvent) => {
      if (tab !== "new" || document || cancelTarget) return;
      if (event.key === "F5") { event.preventDefault(); productPicker.current?.querySelector<HTMLElement>(".ss-main")?.click(); }
      if (event.key === "F10") { event.preventDefault(); if (!readOnly) formRef.current?.requestSubmit(); }
    };
    window.addEventListener("keydown", keydown);
    return () => window.removeEventListener("keydown", keydown);
  }, [tab, readOnly, document, cancelTarget]);

  const reset = () => {
    setCreatedNumber(null); setDate(todayInSantoDomingo()); setTypeId(""); setComment(""); setReference("");
    setLines([]); setProductId(""); setQuantity("1"); setError(""); setNotice(""); setTab("new");
    setUnits([]); setUnitId(""); setPrice(""); setUnitsLoading(false);
  };

  const chooseProduct = (value: string) => {
    if (value === productId) return;
    setProductId(value); setUnits([]); setUnitId(""); setPrice(""); setUnitsLoading(Boolean(value));
  };

  const addLine = () => {
    const unit = units.find((value) => value.id === Number(unitId));
    const line: AdjustmentLineInput = { productId: Number(productId), unitId: Number(unitId), quantity: Number(quantity), unitPrice: Number(price) };
    if (!selectedProduct || !unit || !price.trim() || !validAdjustmentLine(line)) {
      setError("Selecciona producto y unidad, cantidad positiva y precio válido, con hasta dos decimales."); return;
    }
    setLines((current) => [...current, { ...line, key: nextKey.current++, description: selectedProduct.name, unit: unit.abbreviation }]);
    chooseProduct(""); setQuantity("1"); setError("");
    productPicker.current?.querySelector<HTMLElement>(".ss-main")?.focus();
  };

  const process = async (event: FormEvent) => {
    event.preventDefault();
    if (busyRef.current || createdNumber) return;
    if (!options || !typeId || !warehouseId || !comment.trim() || !lines.length || lines.some((line) => !validAdjustmentLine(line)) || total <= 0) {
      setError("Completa el encabezado y agrega renglones válidos con total positivo."); return;
    }
    if (insufficient.length) { setError("Hay productos con cantidad superior a la existencia disponible."); return; }
    busyRef.current = true; setBusy(true); setError(""); setNotice("");
    try {
      const saved = await createAdjustment({ date, typeId: Number(typeId), warehouseId: Number(warehouseId), comment: comment.trim(), reference: reference.trim(), lines: lines.map(({ productId: id, unitId: unit, quantity: qty, unitPrice }) => ({ productId: id, unitId: unit, quantity: qty, unitPrice })) });
      setCreatedNumber(saved.number);
      setNotice(`Ajuste ${saved.number} procesado · ${money.format(saved.total)}`);
      setHistoryVersion((version) => version + 1);
    } catch (failure) { setError(errorMessage(failure)); }
    finally { busyRef.current = false; setBusy(false); }
  };

  const openDocument = async (number: string) => {
    if (busyRef.current) return;
    busyRef.current = true; setBusy(true); setError("");
    try { setDocument(await getAdjustment(number)); }
    catch (failure) { setError(errorMessage(failure)); }
    finally { busyRef.current = false; setBusy(false); }
  };

  const cancel = async (event: FormEvent) => {
    event.preventDefault();
    if (!cancelTarget || busyRef.current || !reason.trim()) return;
    busyRef.current = true; setBusy(true); setCancelError("");
    try {
      await cancelAdjustment(cancelTarget.number, { date: cancelDate, reason: reason.trim() });
      setNotice(`Ajuste ${cancelTarget.number} cancelado.`); setCancelTarget(null); setDocument(null); setHistoryLoading(true);
      setHistoryVersion((version) => version + 1);
    } catch (failure) { setCancelError(errorMessage(failure)); }
    finally { busyRef.current = false; setBusy(false); }
  };

  const updateFilter = (value: Partial<AdjustmentFilter>) => { setHistoryLoading(true); setFilter((current) => ({ ...current, ...value, page: 1 })); };
  const printUrl = (number: string) => `/inventario/ajustes/${encodeURIComponent(number)}/imprimir?format=${format}`;

  return <section className="mx-auto flex max-w-7xl flex-col gap-5 desktop-fit:p-4">
    <header className="flex flex-wrap items-center justify-between gap-3"><div><p className="text-xs font-semibold uppercase tracking-widest text-primary">Inventario</p><h1 className="mt-1 text-2xl font-bold">Ajustes de inventario</h1><p className="mt-1 text-sm text-muted-foreground">Entradas, salidas y mermas por almacén.</p></div><button type="button" className={buttonClass} onClick={() => navigate("/inventario")} disabled={busy}><FiArrowLeft />Retornar</button></header>
    <div className="flex gap-1 rounded-xl border border-border bg-muted/30 p-1" role="group" aria-label="Sección de ajustes"><Access capability="create"><button type="button" aria-pressed={tab === "new"} className={`${buttonClass} ${tab === "new" ? "shadow-sm" : "border-transparent bg-transparent"}`} onClick={() => setTab("new")}><FiPlus />Registro</button></Access><button type="button" aria-pressed={tab === "history"} className={`${buttonClass} ${tab === "history" ? "shadow-sm" : "border-transparent bg-transparent"}`} onClick={() => { if (tab !== "history") { setTab("history"); setHistoryLoading(true); } }}><FiClipboard />Historial</button></div>
    {error ? <div role="alert" className="flex items-start justify-between gap-3 rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-800"><span>{error}</span><button type="button" onClick={() => setError("")} aria-label="Cerrar error"><FiX /></button></div> : null}
    {notice ? <p role="status" className="rounded-xl border border-emerald-200 bg-emerald-50 p-4 text-sm text-emerald-800">{notice}</p> : null}
    {!options ? <div className="rounded-xl border border-border bg-card p-5"><p>Cargando tipos y almacenes…</p>{error ? <button type="button" className={`${buttonClass} mt-3`} onClick={() => { setError(""); setOptionsVersion((value) => value + 1); }}><FiRefreshCw />Reintentar</button> : null}</div> : null}
    {tab === "new" ? options ? <form ref={formRef} onSubmit={(event) => void process(event)} className="flex flex-col gap-5">
      <fieldset disabled={readOnly || !options} className="grid min-w-0 gap-4 rounded-2xl border border-border bg-card p-5 sm:grid-cols-2 lg:grid-cols-4">
        <Field label="Tipo de ajuste"><SearchableSelect label="Tipo de ajuste" placeholder="Seleccionar tipo" value={typeId} onChange={setTypeId} disabled={readOnly} options={(options?.types ?? []).map((type) => ({ value: String(type.id), text: type.name }))} /></Field>
        <Field label="Fecha"><input aria-label="Fecha del ajuste" type="date" required value={date} onChange={(event) => setDate(event.target.value)} className={inputClass} /></Field>
        <Field label="Almacén"><SearchableSelect label="Almacén" placeholder="Seleccionar almacén" value={warehouseId} disabled={readOnly} onChange={(value) => { warehouseRef.current = value; setWarehouseId(value); chooseProduct(""); setProductCache({}); setProducts([]); }} options={(options?.warehouses ?? []).map((warehouse) => ({ value: String(warehouse.id), text: warehouse.name }))} /></Field>
        <Field label="Ajuste #"><input aria-label="Número del ajuste" readOnly value={createdNumber ?? "Pendiente"} className={`${inputClass} font-mono`} /></Field>
        <Field label="Comentario / concepto *" className="sm:col-span-2 lg:col-span-3"><input aria-label="Comentario" required maxLength={100} value={comment} onChange={(event) => setComment(event.target.value)} placeholder="Motivo del ajuste" className={inputClass} /></Field>
        <Field label="Referencia"><input aria-label="Referencia" maxLength={15} value={reference} onChange={(event) => setReference(event.target.value)} placeholder="Opcional" className={inputClass} /></Field>
      </fieldset>
      <section className="rounded-2xl border border-border bg-card p-5">
        <div className="mb-4 flex items-start justify-between gap-3"><div><h2 className="font-semibold">Productos del ajuste</h2><p className="mt-1 text-xs text-muted-foreground">Unidades con factor 1 · costo editable · sin ITBIS ni descuentos</p></div><span className="rounded-lg bg-muted px-3 py-1 text-xs">{lines.length} renglones</span></div>
        {!createdNumber ? <fieldset disabled={readOnly || !options} className="grid min-w-0 items-end gap-3 rounded-xl bg-muted/30 p-3 sm:grid-cols-2 lg:grid-cols-12">
          <Field label={<>Producto<KbdHint> · F5</KbdHint></>} className="min-w-0 sm:col-span-2 lg:col-span-5"><div ref={productPicker} className="min-w-0"><SearchableSelect label="Producto" placeholder="Buscar código, descripción o referencia" value={productId} disabled={readOnly || !warehouseId} onChange={chooseProduct} searchOptions={searchProducts} options={products.map((product) => ({ value: String(product.id), text: `${product.id} · ${product.name}` }))} /></div>{selectedProduct ? <p className="mt-1 text-xs text-muted-foreground">Existencia: <strong>{quantities.format(selectedProduct.stock)}</strong> en este almacén</p> : null}</Field>
          <Field label="Unidad" className="lg:col-span-2">{unitsLoading || !units.length ? <input aria-label="Unidad del producto" disabled placeholder={unitsLoading ? "Cargando unidades..." : "Seleccionar producto"} className={inputClass} /> : <SearchableSelect label="Unidad del producto" placeholder={unitsLoading ? "Cargando…" : "Seleccionar"} disabled={readOnly || unitsLoading || !units.length} value={unitId} onChange={(value) => { setUnitId(value); setPrice(String(roundMoney(units.find((unit) => unit.id === Number(value))?.cost ?? 0))); }} options={units.map((unit) => ({ value: String(unit.id), text: unit.abbreviation || unit.name }))} />}</Field>
          <Field label="Cantidad" className="lg:col-span-2"><input aria-label="Cantidad a agregar" type="number" inputMode="decimal" min="0.01" step="0.01" value={quantity} onChange={(event) => setQuantity(event.target.value)} className={`${inputClass} text-right`} /></Field>
          <Field label="Precio" className="lg:col-span-2"><input aria-label="Precio a agregar" disabled={unitsLoading} type="number" inputMode="decimal" min="0" step="0.01" value={price} onChange={(event) => setPrice(event.target.value)} className={`${inputClass} text-right`} /></Field>
          <Access capability="create"><button type="button" onClick={addLine} disabled={readOnly || unitsLoading || !productId || !unitId} className={`${primaryClass} h-10 pointer-coarse:h-11 lg:col-span-1`} aria-label="Agregar producto"><FiPlus /><span className="lg:sr-only">Agregar</span></button></Access>
        </fieldset> : null}
        <ResponsiveTable wrapperClassName="relative mt-4 overflow-x-auto" className="w-full text-left text-sm"><thead className="border-b border-border text-xs text-muted-foreground"><tr><th className="py-3 pr-3">Producto</th><th className="p-3">Unidad</th><th className="p-3 text-right">Cantidad</th><th className="p-3 text-right">Precio</th><th className="p-3 text-right">Importe</th><th className="py-3 pl-3"><span className="sr-only">Acciones</span></th></tr></thead><tbody className="divide-y divide-border">{lines.map((line) => <tr key={line.key} className={insufficient.includes(line.productId) ? "bg-red-50" : ""}><td className="min-w-48 py-3 pr-3"><strong className="block">{line.description}</strong><span className="text-xs text-muted-foreground">Código {line.productId}{insufficient.includes(line.productId) ? " · Existencia insuficiente" : ""}</span></td><td className="p-3">{line.unit}</td><td className="p-3"><input aria-label={`Cantidad de ${line.description}`} disabled={readOnly} type="number" inputMode="decimal" min="0.01" step="0.01" value={line.quantity || ""} className={`${inputClass} min-w-24 text-right`} onChange={(event) => setLines((current) => current.map((item) => item.key === line.key ? { ...item, quantity: Number(event.target.value) } : item))} /></td><td className="p-3"><input aria-label={`Precio de ${line.description}`} disabled={readOnly} type="number" inputMode="decimal" min="0" step="0.01" value={line.unitPrice} className={`${inputClass} min-w-28 text-right`} onChange={(event) => setLines((current) => current.map((item) => item.key === line.key ? { ...item, unitPrice: Number(event.target.value) } : item))} /></td><td className="whitespace-nowrap p-3 text-right tabular-nums">{money.format(roundMoney(line.quantity * line.unitPrice))}</td><td className="py-3 pl-3"><button type="button" aria-label={`Quitar ${line.description}`} className={buttonClass} disabled={readOnly} onClick={() => setLines((current) => current.filter((item) => item.key !== line.key))}><FiTrash2 /></button></td></tr>)}{!lines.length ? <tr><td colSpan={6} className="py-12 text-center text-muted-foreground"><FiSearch className="mx-auto mb-3 text-2xl" /><p>Busca un producto para comenzar.</p></td></tr> : null}</tbody></ResponsiveTable>
      </section>
      <div className="max-w-xs"><p className="mb-1.5 text-xs font-medium text-muted-foreground">Formato de impresión</p><SearchableSelect label="Formato de impresión" value={format} onChange={setFormat} options={printFormats} placeholder="Formato" /></div>
      {/* Total y Procesar fijos al pie en móvil y tablet (QA-UI-010); en escritorio alto, pie normal. */}
      <ActionBar label={`Total del ajuste · ${lines.length} ${lines.length === 1 ? "renglón" : "renglones"}`} value={money.format(total)} aria-label="Procesar ajuste">
        <Access capability="create"><button type="button" disabled={busy} onClick={reset} className={buttonClass} aria-label="Nuevo ajuste"><FiPlus /><span className="action-bar-secondary-label">Nuevo</span></button></Access>{createdNumber ? <><button type="button" className={buttonClass} disabled={busy} onClick={() => void openDocument(createdNumber)}>Consultar</button><Access capability="print"><Link className={`${primaryClass} action-bar-primary`} to={printUrl(createdNumber)}><FiPrinter />Imprimir</Link></Access></> : <Access capability="create"><button type="submit" disabled={busy || !options || !lines.length || insufficient.length > 0} className={`${primaryClass} action-bar-primary px-5 text-base`}><FiCheck />{busy ? "Procesando…" : <><KbdHint>F10 · </KbdHint>Procesar</>}</button></Access>}
      </ActionBar>
    </form> : null : <section className="rounded-2xl border border-border bg-card p-5">
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <Field label="Buscar"><input aria-label="Buscar ajustes" value={filter.search ?? ""} onChange={(event) => updateFilter({ search: event.target.value })} placeholder="Número, comentario o referencia" className={inputClass} /></Field>
        <Field label="Desde"><input aria-label="Fecha inicial" type="date" value={filter.from ?? ""} onChange={(event) => updateFilter({ from: event.target.value || undefined })} className={inputClass} /></Field>
        <Field label="Hasta"><input aria-label="Fecha final" type="date" value={filter.to ?? ""} onChange={(event) => updateFilter({ to: event.target.value || undefined })} className={inputClass} /></Field>
        <Field label="Estado"><SearchableSelect label="Estado del ajuste" placeholder="Todos los estados" value={filter.isCanceled === undefined ? "" : String(filter.isCanceled)} onChange={(value) => updateFilter({ isCanceled: value === "" ? undefined : value === "true" })} options={[{ value: "false", text: "Activo" }, { value: "true", text: "Cancelado" }]} /></Field>
        <Field label="Tipo"><SearchableSelect label="Filtrar tipo" placeholder="Todos los tipos" value={String(filter.typeId ?? "")} onChange={(value) => updateFilter({ typeId: value ? Number(value) : undefined })} options={(options?.types ?? []).map((type) => ({ value: String(type.id), text: type.name }))} /></Field>
        <Field label="Almacén"><SearchableSelect label="Filtrar almacén" placeholder="Todos los almacenes" value={String(filter.warehouseId ?? "")} onChange={(value) => updateFilter({ warehouseId: value ? Number(value) : undefined })} options={(options?.warehouses ?? []).map((warehouse) => ({ value: String(warehouse.id), text: warehouse.name }))} /></Field>
        <Field label="Impresión"><SearchableSelect label="Formato del historial" value={format} onChange={setFormat} options={printFormats} placeholder="Formato" /></Field>
        <div className="flex items-end gap-2"><button type="button" disabled={historyLoading} className={buttonClass} onClick={() => { setHistoryLoading(true); setHistoryVersion((version) => version + 1); }}><FiRefreshCw />Actualizar</button><button type="button" className={buttonClass} onClick={() => { setHistoryLoading(true); setFilter({ page: 1 }); }}>Limpiar</button></div>
      </div>
      <div className="relative mt-5 overflow-x-auto" aria-busy={historyLoading}>{historyLoading ? <p className="py-3 text-sm text-muted-foreground">Cargando historial…</p> : null}<table className="w-full text-left text-sm"><thead className="border-b border-border text-xs text-muted-foreground"><tr><th className="py-3">Documento</th><th className="p-3">Tipo / concepto</th><th className="p-3">Almacén</th><th className="p-3 text-right">Total</th><th className="p-3">Estado</th><th className="py-3 text-right">Acciones</th></tr></thead><tbody className="divide-y divide-border">{(historyLoading ? [] : history?.items ?? []).map((item) => <tr key={item.number}><td className="py-3"><strong className="block font-mono">{item.number}</strong><span className="text-xs text-muted-foreground">{formatDate(item.date)}</span></td><td className="p-3"><strong className="block text-xs">{item.typeName}</strong><span>{item.comment}</span>{item.reference ? <p className="text-xs text-muted-foreground">Ref. {item.reference}</p> : null}</td><td className="p-3">{item.warehouseName || "—"}</td><td className="whitespace-nowrap p-3 text-right tabular-nums">{money.format(item.total)}</td><td className="p-3"><span className={`rounded-full px-2 py-1 text-xs ${item.isCanceled ? "bg-red-100 text-red-800" : "bg-emerald-100 text-emerald-800"}`}>{item.isCanceled ? "Cancelado" : "Activo"}</span>{item.isCanceled ? <p className="mt-2 max-w-48 text-xs text-muted-foreground">{item.cancellationReason}</p> : null}</td><td className="py-3"><div className="flex justify-end gap-2"><button type="button" disabled={busy} className={buttonClass} onClick={() => void openDocument(item.number)}>Ver</button><Access capability="print"><Link className={buttonClass} to={printUrl(item.number)} aria-label={`Imprimir ${item.number}`}><FiPrinter /></Link></Access>{!item.isCanceled ? <Access capability="cancel"><button type="button" className={buttonClass} disabled={busy || !options?.cancellationEnabled} title={options?.cancellationEnabled ? "Cancelar ajuste" : "Disponible después de verificar la corrección SQL"} onClick={() => { setCancelTarget(item); setCancelDate(todayInSantoDomingo()); setReason(""); setCancelError(""); }} aria-label={`Cancelar ${item.number}`}><FiX /></button></Access> : null}</div></td></tr>)}{!historyLoading && !history?.items.length ? <tr><td colSpan={6} className="py-12 text-center text-muted-foreground">No hay ajustes para estos filtros.</td></tr> : null}</tbody></table></div>
      <div className="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-border pt-4"><p className="text-xs text-muted-foreground">{history?.totalItems ?? 0} ajustes · Página {history?.page ?? 1} de {Math.max(1, history?.totalPages ?? 1)}</p><div className="flex gap-2"><button type="button" disabled={historyLoading || (filter.page ?? 1) <= 1} className={buttonClass} onClick={() => { setHistoryLoading(true); setFilter((current) => ({ ...current, page: (current.page ?? 1) - 1 })); }}>Anterior</button><button type="button" disabled={historyLoading || !history || (filter.page ?? 1) >= history.totalPages} className={buttonClass} onClick={() => { setHistoryLoading(true); setFilter((current) => ({ ...current, page: (current.page ?? 1) + 1 })); }}>Siguiente</button></div></div>
    </section>}
    {document ? <Modal title={`Ajuste ${document.header.number}`} onClose={() => setDocument(null)}><AdjustmentDocumentContent document={document} /><div className="mt-5 flex justify-end"><Access capability="print"><Link className={primaryClass} to={printUrl(document.header.number)}><FiPrinter />Imprimir</Link></Access></div></Modal> : null}
    {cancelTarget ? <Modal title="Cancelar ajuste" onClose={() => { if (!busy) setCancelTarget(null); }}><form onSubmit={(event) => void cancel(event)} className="flex flex-col gap-4"><p className="text-sm">Se revertirá el ajuste <strong>{cancelTarget.number}</strong> de {money.format(cancelTarget.total)} en {cancelTarget.warehouseName}.</p><Field label="Fecha de cancelación"><input aria-label="Fecha de cancelación" type="date" required disabled={busy} value={cancelDate} onChange={(event) => setCancelDate(event.target.value)} className={inputClass} /></Field><Field label="Motivo *"><textarea aria-label="Motivo de cancelación" required maxLength={100} disabled={busy} value={reason} onChange={(event) => setReason(event.target.value)} className={`${inputClass} h-24 py-2`} /></Field>{cancelError ? <p role="alert" className="text-sm text-red-700">{cancelError}</p> : null}<div className="flex justify-end gap-2"><Access capability="cancel"><button type="button" className={buttonClass} disabled={busy} onClick={() => setCancelTarget(null)}>Volver</button></Access><Access capability="cancel"><button type="submit" disabled={busy || !reason.trim()} className={`${primaryClass} bg-red-700 hover:bg-red-800`}>{busy ? "Cancelando…" : "Confirmar cancelación"}</button></Access></div></form></Modal> : null}
  </section>;
}

function Field({ label, children, className = "" }: { label: ReactNode; children: ReactNode; className?: string }) {
  return <div className={className}><p className="mb-1.5 text-xs font-medium text-muted-foreground">{label}</p>{children}</div>;
}

function Modal({ title, children, onClose }: { title: string; children: ReactNode; onClose: () => void }) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => { const dialog = ref.current; dialog?.showModal(); return () => dialog?.close(); }, []);
  return <dialog ref={ref} onCancel={(event) => { event.preventDefault(); onClose(); }} aria-label={title} className="m-auto max-h-[90vh] w-[min(95vw,800px)] overflow-y-auto rounded-2xl border border-border bg-card p-6 text-foreground shadow-xl backdrop:bg-black/40"><div className="mb-5 flex items-center justify-between gap-4"><h2 className="font-semibold">{title}</h2><button type="button" onClick={onClose} aria-label="Cerrar" className={buttonClass}><FiX /></button></div>{children}</dialog>;
}
