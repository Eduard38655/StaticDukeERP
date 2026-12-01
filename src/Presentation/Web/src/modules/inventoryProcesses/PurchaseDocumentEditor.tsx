import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { FiArrowLeft, FiPrinter, FiSave, FiTrash2 } from "react-icons/fi";
import { PageHeader } from "@/components/ui/PageHeader";
import { ActionBar } from "@/components/ui/ActionBar";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import {
  createOrder, createPurchase, getEditableOrder, getWarehouses, quotePurchase, searchSuppliers, updateOrder,
  type CatalogOption, type PurchaseQuote, type PurchaseSaved, type Supplier,
} from "./processApi";
import { Field, Notice, TotalsPanel, buttonClass, inputClass, panelClass, primaryButtonClass } from "./ProcessUi";
import { ProductPicker } from "./ProductPicker";
import { addDays, errorMessage, formatMoney, formatQuantity, taxModes, todayInSantoDomingo, validatePurchaseLines, type DraftLine } from "./processDraft";

type Mode = "order" | "purchase";

const texts: Record<Mode, { title: string; history: string; code: number }> = {
  order: { title: "Orden de compra", history: "/inventario/ordenes-compra", code: 12 },
  purchase: { title: "Compra", history: "/inventario/compras", code: 13 },
};

export default function PurchaseDocumentEditor({ mode }: { mode: Mode }) {
  const [params] = useSearchParams();
  const editingNumber = mode === "order" ? params.get("numero")?.trim() || "" : "";
  const sourceOrder = mode === "purchase" ? params.get("orden")?.trim() || "" : "";
  const canSave = useAccess(texts[mode].code, editingNumber ? "modify" : "create");
  const [date, setDate] = useState(todayInSantoDomingo);
  const [supplierId, setSupplierId] = useState("");
  const [suppliers, setSuppliers] = useState<Supplier[]>([]);
  const [reference, setReference] = useState("");
  const [comment, setComment] = useState("");
  const [taxMode, setTaxMode] = useState("3");
  const [currencyId, setCurrencyId] = useState(1);
  const [freight, setFreight] = useState("0");
  const [ncf, setNcf] = useState("");
  const [informalNcf, setInformalNcf] = useState(false);
  const [credit, setCredit] = useState(true);
  const [dueDate, setDueDate] = useState(() => addDays(todayInSantoDomingo(), 30));
  const [warehouseId, setWarehouseId] = useState("1");
  const [warehouses, setWarehouses] = useState<CatalogOption[]>([]);
  const [exchangeRate, setExchangeRate] = useState("1");
  const [lines, setLines] = useState<DraftLine[]>([]);
  const [loading, setLoading] = useState(Boolean(editingNumber || sourceOrder));
  const [loadError, setLoadError] = useState("");
  const [locked, setLocked] = useState<string | null>(null);
  const [quote, setQuote] = useState<PurchaseQuote | null>(null);
  const [quoting, setQuoting] = useState(false);
  const [quoteError, setQuoteError] = useState("");
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState("");
  const [saved, setSaved] = useState<PurchaseSaved | null>(null);
  const busy = useRef(false);
  const keySeed = useRef(0);

  useEffect(() => {
    const controller = new AbortController();
    getWarehouses(controller.signal).then(setWarehouses).catch(() => { /* El almacén 1 sigue disponible. */ });
    return () => controller.abort();
  }, []);

  useEffect(() => {
    const number = editingNumber || sourceOrder;
    if (!number) return;
    const controller = new AbortController();
    getEditableOrder(number, controller.signal).then((order) => {
      if (controller.signal.aborted) return;
      if (!order.canEdit) setLocked(order.reason ?? "La orden no admite cambios.");
      setSupplierId(String(order.supplierId));
      setSuppliers([{ id: order.supplierId, name: order.supplierName, rnc: "", conditionId: 0, expenseCode: 0, isActive: true }]);
      if (editingNumber) { setDate(order.date.slice(0, 10)); setReference(order.reference); setComment(order.comment); setFreight(String(order.freight)); }
      setTaxMode(String([1, 2, 3].includes(order.taxMode) ? order.taxMode : 3));
      setCurrencyId(order.currencyId || 1);
      setLines(order.lines.map((line) => ({
        key: `o${line.position}`, productId: line.productId, productName: line.description, unitId: line.unitId, unitName: `Unidad ${line.unitId}`,
        quantity: String(line.quantity), unitPrice: String(line.unitPrice), discount: String(line.discount),
      })));
    }).catch((failure: unknown) => { if (!controller.signal.aborted) setLoadError(errorMessage(failure)); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [editingNumber, sourceOrder]);

  const validation = useMemo(() => validatePurchaseLines(lines), [lines]);
  const freightValue = Number(freight.replace(",", "."));

  const quotable = validation.lines.length > 0 && !Object.keys(validation.errors).length && Number.isFinite(freightValue) && freightValue >= 0;

  useEffect(() => {
    if (!quotable) return;
    const controller = new AbortController();
    const timer = window.setTimeout(() => {
      setQuoting(true);
      quotePurchase({ taxMode: Number(taxMode), freight: freightValue, lines: validation.lines }, controller.signal)
        .then((result) => { if (!controller.signal.aborted) { setQuote(result); setQuoteError(""); } })
        .catch((failure: unknown) => { if (!controller.signal.aborted) setQuoteError(errorMessage(failure)); })
        .finally(() => { if (!controller.signal.aborted) setQuoting(false); });
    }, 350);
    return () => { controller.abort(); window.clearTimeout(timer); };
  }, [quotable, validation, taxMode, freightValue]);

  const findSuppliers = useCallback(async (text: string, signal?: AbortSignal) => {
    try {
      const values = await searchSuppliers(text, signal);
      if (signal?.aborted) return [];
      setSuppliers((current) => [...values, ...current.filter((item) => !values.some((value) => value.id === item.id))]);
      return values.map((value) => ({ value: String(value.id), text: `${value.id} · ${value.name}`, sheetLines: value.rnc ? [`RNC ${value.rnc}`] : [] }));
    } catch {
      return [];
    }
  }, []);

  const updateLine = (key: string, patch: Partial<DraftLine>) => setLines((current) => current.map((line) => line.key === key ? { ...line, ...patch } : line));

  const currentQuote = quotable ? quote : null;
  const readOnly = Boolean(locked) || saving || Boolean(saved) || !canSave;

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (busy.current || readOnly) return;
    if (!supplierId) { setSaveError("Selecciona el suplidor."); return; }
    if (!validation.lines.length || Object.keys(validation.errors).length) { setSaveError("Revisa los renglones marcados."); return; }
    if (!Number.isFinite(freightValue) || freightValue < 0) { setSaveError("El flete no es válido."); return; }
    if (mode === "purchase" && !informalNcf && !ncf.trim()) { setSaveError("Indica el NCF del suplidor o genera un comprobante de compras."); return; }
    busy.current = true;
    setSaving(true);
    setSaveError("");
    try {
      const common = { date, supplierId: Number(supplierId), comment: comment.trim(), taxMode: Number(taxMode), currencyId, freight: freightValue, lines: validation.lines };
      const result = mode === "order"
        ? editingNumber ? await updateOrder(editingNumber, { ...common, reference: reference.trim() }) : await createOrder({ ...common, reference: reference.trim() })
        : await createPurchase({
          ...common, supplierInvoice: reference.trim(), ncf: informalNcf ? "" : ncf.trim(), generateInformalNcf: informalNcf, credit,
          dueDate: credit ? dueDate : null, warehouseId: Number(warehouseId), exchangeRate: Number(exchangeRate.replace(",", ".")) || 1,
          orderNumber: sourceOrder || null,
        });
      setSaved(result);
    } catch (failure) {
      setSaveError(errorMessage(failure));
    } finally {
      busy.current = false;
      setSaving(false);
    }
  };

  const title = editingNumber ? `Modificar ${texts[mode].title.toLowerCase()} ${editingNumber}` : sourceOrder ? `Recibir orden ${sourceOrder}` : `Nueva ${texts[mode].title.toLowerCase()}`;
  const kind = mode === "order" ? "purchaseOrders" : "purchases";

  return <section className="space-y-4" aria-labelledby="purchase-editor-title">
    <PageHeader id="purchase-editor-title" context="Compras · Proceso" title={title}
      description={mode === "order" ? "Registra la orden; el sistema calcula ITBIS, descuentos y totales." : "Registra la factura del suplidor; actualiza inventario, costo y cuentas por pagar."}
      action={<Link to={texts[mode].history} className={buttonClass} aria-label="Volver al historial"><FiArrowLeft aria-hidden="true" />Volver</Link>} />
    {!canSave ? <Notice tone="warning">No tienes permiso para {editingNumber ? "modificar" : "registrar"} este documento.</Notice> : null}
    {loading ? <Notice>Cargando orden…</Notice> : null}
    {loadError ? <Notice tone="error">{loadError}</Notice> : null}
    {locked ? <Notice tone="warning">{locked}</Notice> : null}
    {saved ? <Notice tone="success">
      <p className="font-semibold">Documento {saved.number} guardado. Total {formatMoney(saved.totals.total)}.</p>
      <div className="mt-2 flex flex-wrap gap-2">
        <Link className={buttonClass} to={`/inventario/documento-compra/imprimir?tipo=${kind}&numero=${encodeURIComponent(saved.number)}`}><FiPrinter aria-hidden="true" />Imprimir</Link>
        <Link className={buttonClass} to={texts[mode].history}>Ir al historial</Link>
        <Link reloadDocument className={buttonClass} to={mode === "order" ? "/inventario/ordenes-compra/editor" : "/inventario/compras/editor"}>Nuevo documento</Link>
      </div>
    </Notice> : null}
    <form onSubmit={submit} className="grid gap-4 xl:grid-cols-[minmax(0,1fr)_20rem]">
      <div className="min-w-0 space-y-4">
        <fieldset className={`${panelClass} grid gap-3 sm:grid-cols-2 lg:grid-cols-3`} disabled={readOnly}>
          <legend className="sr-only">Encabezado</legend>
          <Field label="Fecha"><input type="date" className={inputClass} value={date} onChange={(event) => setDate(event.target.value)} required /></Field>
          <div className="sm:col-span-2"><Field label="Suplidor">
            <SearchableSelect label="Suplidor" placeholder="Buscar nombre, RNC o código" value={supplierId} onChange={setSupplierId} disabled={readOnly || Boolean(sourceOrder)}
              searchOptions={findSuppliers} options={suppliers.map((supplier) => ({ value: String(supplier.id), text: `${supplier.id} · ${supplier.name}` }))}
              sheet={{ title: "Buscar suplidor", searchPlaceholder: "Nombre, RNC o código", touch: true }} />
          </Field></div>
          <Field label={mode === "order" ? "Referencia" : "Factura del suplidor"} hint="Máximo 15 caracteres"><input className={inputClass} maxLength={15} value={reference} onChange={(event) => setReference(event.target.value)} /></Field>
          <Field label="Tipo de ITBIS"><SearchableSelect label="Tipo de ITBIS" placeholder="Tipo de ITBIS" value={taxMode} onChange={setTaxMode} options={taxModes} disabled={readOnly} /></Field>
          <Field label="Flete"><input inputMode="decimal" className={inputClass} value={freight} onChange={(event) => setFreight(event.target.value)} /></Field>
          {mode === "purchase" ? <>
            <Field label="Almacén"><SearchableSelect label="Almacén" placeholder="Almacén" value={warehouseId} onChange={setWarehouseId} disabled={readOnly}
              options={(warehouses.length ? warehouses : [{ id: 1, name: "Almacén 1" }]).map((item) => ({ value: String(item.id), text: `${item.id} · ${item.name}` }))} /></Field>
            <Field label="NCF del suplidor" hint="Máximo 19 caracteres"><input className={inputClass} maxLength={19} value={ncf} disabled={informalNcf || readOnly} onChange={(event) => setNcf(event.target.value.toUpperCase())} /></Field>
            <label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" className="size-5" checked={informalNcf} onChange={(event) => setInformalNcf(event.target.checked)} />Generar comprobante de compras (11)</label>
            <Field label="Condición"><SearchableSelect label="Condición" placeholder="Condición" value={credit ? "1" : "0"} onChange={(value) => setCredit(value === "1")} disabled={readOnly}
              options={[{ value: "1", text: "Crédito (genera cuenta por pagar)" }, { value: "0", text: "Contado" }]} /></Field>
            {credit ? <Field label="Vencimiento"><input type="date" className={inputClass} value={dueDate} min={date} onChange={(event) => setDueDate(event.target.value)} /></Field> : null}
            <Field label="Tasa de cambio"><input inputMode="decimal" className={inputClass} value={exchangeRate} onChange={(event) => setExchangeRate(event.target.value)} /></Field>
          </> : null}
          <div className="sm:col-span-2 lg:col-span-3"><Field label="Comentario" hint={`${comment.length}/200`}><textarea className={`${inputClass} min-h-16`} maxLength={200} value={comment} onChange={(event) => setComment(event.target.value)} /></Field></div>
        </fieldset>
        <section className={`${panelClass} space-y-4`} aria-label="Renglones">
          <h2 className="text-sm font-semibold">Productos <span className="font-normal text-muted-foreground">({lines.length})</span></h2>
          {!readOnly ? <ProductPicker warehouseId={Number(warehouseId) || undefined} onAdd={(product, unit) => {
            if (lines.some((line) => line.productId === product.id)) { setSaveError("El producto ya está en la lista."); return; }
            keySeed.current += 1;
            setLines((current) => [...current, {
              key: `n${keySeed.current}`, productId: product.id, productName: product.name, unitId: unit.unitId, unitName: unit.unitName,
              quantity: "1", unitPrice: String(unit.purchasePrice || unit.cost || 0), discount: "0",
            }]);
          }} /> : null}
          {!lines.length ? <p className="rounded-xl border border-dashed border-border p-6 text-center text-sm text-muted-foreground">Agrega productos para calcular la {texts[mode].title.toLowerCase()}.</p> : <ul className="divide-y divide-border rounded-xl border border-border">
            {lines.map((line) => {
              const computed = currentQuote?.lines.find((item) => item.productId === line.productId);
              return <li key={line.key} className="grid gap-3 p-3 sm:grid-cols-[minmax(0,2fr)_repeat(3,minmax(6rem,1fr))_auto] sm:items-end">
                <div className="min-w-0"><p className="break-words text-sm font-medium">{line.productId} · {line.productName}</p><p className="text-xs text-muted-foreground">{line.unitName}{computed ? ` · ITBIS ${formatMoney(computed.tax)} · Importe ${formatMoney(computed.gross - computed.discount)} · Costo ${formatMoney(computed.unitCost)}` : ""}</p>{validation.errors[line.key] ? <p className="text-xs text-red-600" role="alert">{validation.errors[line.key]}</p> : null}</div>
                <Field label="Cantidad"><input inputMode="decimal" className={inputClass} value={line.quantity} disabled={readOnly} onChange={(event) => updateLine(line.key, { quantity: event.target.value })} /></Field>
                <Field label="Precio"><input inputMode="decimal" className={inputClass} value={line.unitPrice} disabled={readOnly} onChange={(event) => updateLine(line.key, { unitPrice: event.target.value })} /></Field>
                <Field label="Descuento"><input inputMode="decimal" className={inputClass} value={line.discount} disabled={readOnly} onChange={(event) => updateLine(line.key, { discount: event.target.value })} /></Field>
                <button type="button" className={buttonClass} aria-label={`Quitar ${line.productName}`} disabled={readOnly} onClick={() => setLines((current) => current.filter((item) => item.key !== line.key))}><FiTrash2 aria-hidden="true" /></button>
              </li>;
            })}
          </ul>}
        </section>
      </div>
      <aside className="space-y-3 xl:sticky xl:top-4 xl:self-start">
        <TotalsPanel totals={currentQuote?.totals ?? null} pending={quoting} error={quotable ? quoteError : ""} />
        {currentQuote ? <p className="text-xs text-muted-foreground">{formatQuantity(currentQuote.lines.reduce((sum, line) => sum + line.quantity, 0))} unidades en {currentQuote.lines.length} renglones.</p> : null}
        {saveError ? <Notice tone="error">{saveError}</Notice> : null}
        <button type="submit" className={`${primaryButtonClass} w-full max-xl:hidden!`} disabled={readOnly || !currentQuote || quoting}><FiSave aria-hidden="true" />{saving ? "Guardando…" : "Guardar"}</button>
      </aside>
      {/* Por debajo de xl el total y Guardar quedan fijos al pie (QA-UI-010); en xl siguen en el lateral. */}
      <ActionBar className="xl:hidden!" label={`Total · ${lines.length} ${lines.length === 1 ? "renglón" : "renglones"}`} value={currentQuote ? formatMoney(currentQuote.totals.total) : "—"} aria-label={`Guardar ${texts[mode].title.toLowerCase()}`}>
        <button type="submit" className={`${primaryButtonClass} action-bar-primary px-6 text-base`} disabled={readOnly || !currentQuote || quoting}><FiSave aria-hidden="true" />{saving ? "Guardando…" : "Guardar"}</button>
      </ActionBar>
    </form>
  </section>;
}
