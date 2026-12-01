import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { FiArrowLeft, FiCheckCircle, FiSave, FiTrash2 } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { PageHeader } from "@/components/ui/PageHeader";
import { ActionBar } from "@/components/ui/ActionBar";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import { createOpening, getEditableOpening, getWarehouses, processOpening, updateOpening, type CatalogOption } from "./processApi";
import { Field, Notice, buttonClass, inputClass, panelClass, primaryButtonClass } from "./ProcessUi";
import { ProductPicker } from "./ProductPicker";
import { errorMessage, formatQuantity, parseDecimal, todayInSantoDomingo } from "./processDraft";

interface OpeningDraftLine { key: string; productId: number; productName: string; unitId: number; unitName: string; factor: number; quantity: string; cost: string; previous?: number }

export default function OpeningInventoryEditor() {
  const [params, setParams] = useSearchParams();
  const number = params.get("numero")?.trim() ?? "";
  const canCreate = useAccess(15, "create");
  const canModify = useAccess(15, "modify");
  const [date, setDate] = useState(todayInSantoDomingo);
  const [warehouseId, setWarehouseId] = useState("1");
  const [warehouses, setWarehouses] = useState<CatalogOption[]>([]);
  const [reference, setReference] = useState("");
  const [lines, setLines] = useState<OpeningDraftLine[]>([]);
  const [loading, setLoading] = useState(Boolean(number));
  const [status, setStatus] = useState<{ canEdit: boolean; canProcess: boolean; reason: string | null } | null>(null);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [saving, setSaving] = useState(false);
  const [confirmProcess, setConfirmProcess] = useState(false);
  const [revision, setRevision] = useState(0);
  const busy = useRef(false);
  const seed = useRef(0);

  useEffect(() => {
    const controller = new AbortController();
    getWarehouses(controller.signal).then(setWarehouses).catch(() => { /* Almacén 1 por defecto. */ });
    return () => controller.abort();
  }, []);

  useEffect(() => {
    if (!number) return;
    const controller = new AbortController();
    getEditableOpening(number, controller.signal).then((opening) => {
      if (controller.signal.aborted) return;
      setDate(opening.date.slice(0, 10)); setWarehouseId(String(opening.warehouseId)); setReference(opening.reference);
      setStatus({ canEdit: opening.canEdit, canProcess: opening.canProcess, reason: opening.reason });
      setLines(opening.lines.map((line) => ({
        key: `s${line.position}`, productId: line.productId, productName: line.description, unitId: line.unitId, unitName: line.unitName,
        factor: line.factor, quantity: String(line.quantity), cost: String(line.cost), previous: line.previousQuantity,
      })));
    }).catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [number, revision]);

  const allowed = number ? canModify : canCreate;
  const readOnly = saving || !allowed || (status !== null && !status.canEdit);
  const invalidKeys = new Set(lines.filter((line) => parseDecimal(line.quantity, 4) === null || parseDecimal(line.cost, 6) === null).map((line) => line.key));

  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (busy.current || readOnly) return;
    if (!lines.length || invalidKeys.size) { setError("Revisa cantidades (hasta 4 decimales) y costos (hasta 6)."); return; }
    busy.current = true; setSaving(true); setError(""); setNotice("");
    try {
      const command = { date, warehouseId: Number(warehouseId), reference: reference.trim(), lines: lines.map((line) => ({ productId: line.productId, unitId: line.unitId, quantity: parseDecimal(line.quantity, 4)!, cost: parseDecimal(line.cost, 6)! })) };
      const result = number ? await updateOpening(number, command) : await createOpening(command);
      setNotice(`Inventario inicial ${result.number} guardado. Ahora puedes revisar y procesar el conteo.`);
      if (!number) setParams({ numero: result.number }, { replace: true });
      else { setLoading(true); setRevision((value) => value + 1); }
    } catch (failure) {
      setError(errorMessage(failure));
    } finally {
      busy.current = false; setSaving(false);
    }
  };

  const process = async () => {
    if (busy.current || !number) return;
    busy.current = true; setSaving(true); setError("");
    try {
      const result = await processOpening(number);
      setConfirmProcess(false);
      setNotice(`Inventario ${result.number} procesado: ${result.entries} entradas y ${result.exits} salidas de ajuste registradas.`);
      setLoading(true); setRevision((value) => value + 1);
    } catch (failure) {
      setError(errorMessage(failure));
    } finally {
      busy.current = false; setSaving(false);
    }
  };

  return <section className="space-y-4" aria-labelledby="opening-editor-title">
    <PageHeader id="opening-editor-title" context="Inventario · Proceso" title={number ? `Inventario inicial ${number}` : "Nuevo inventario inicial"}
      description="Captura el conteo físico por almacén. Al procesar, el sistema registra la diferencia contra la existencia actual."
      action={<Link to="/inventario/inventario-inicial" className={buttonClass} aria-label="Volver al historial"><FiArrowLeft aria-hidden="true" />Volver</Link>} />
    {!allowed ? <Notice tone="warning">No tienes permiso para {number ? "modificar" : "registrar"} inventarios iniciales.</Notice> : null}
    {loading ? <Notice>Cargando documento…</Notice> : null}
    {status?.reason ? <Notice tone="warning">{status.reason}</Notice> : null}
    {notice ? <Notice tone="success">{notice}</Notice> : null}
    {error ? <Notice tone="error">{error}</Notice> : null}
    <form onSubmit={save} className="space-y-4">
      <fieldset className={`${panelClass} grid gap-3 sm:grid-cols-3`} disabled={readOnly}>
        <Field label="Fecha"><input type="date" className={inputClass} value={date} onChange={(event) => setDate(event.target.value)} /></Field>
        <Field label="Almacén"><SearchableSelect label="Almacén" placeholder="Almacén" value={warehouseId} disabled={readOnly || lines.length > 0} onChange={setWarehouseId}
          options={(warehouses.length ? warehouses : [{ id: 1, name: "Almacén 1" }]).map((item) => ({ value: String(item.id), text: `${item.id} · ${item.name}` }))} /></Field>
        <Field label="Referencia" hint="Máximo 50 caracteres"><input className={inputClass} maxLength={50} value={reference} onChange={(event) => setReference(event.target.value)} /></Field>
      </fieldset>
      <section className={`${panelClass} space-y-4`} aria-label="Conteo">
        <h2 className="text-sm font-semibold">Conteo <span className="font-normal text-muted-foreground">({lines.length} renglones)</span></h2>
        {!readOnly ? <ProductPicker warehouseId={Number(warehouseId)} onAdd={(product, unit) => {
          if (lines.some((line) => line.productId === product.id && line.unitId === unit.unitId)) { setError("Ese producto y unidad ya están en el conteo."); return; }
          seed.current += 1;
          setLines((current) => [...current, { key: `n${seed.current}`, productId: product.id, productName: product.name, unitId: unit.unitId, unitName: unit.unitName, factor: unit.factor, quantity: "0", cost: String(unit.cost), previous: product.stock }]);
        }} /> : null}
        {!lines.length ? <p className="rounded-xl border border-dashed border-border p-6 text-center text-sm text-muted-foreground">Agrega los productos contados.</p> : <ul className="divide-y divide-border rounded-xl border border-border">
          {lines.map((line) => <li key={line.key} className="grid gap-3 p-3 sm:grid-cols-[minmax(0,2fr)_repeat(2,minmax(7rem,1fr))_auto] sm:items-end">
            <div className="min-w-0"><p className="break-words text-sm font-medium">{line.productId} · {line.productName}</p><p className="text-xs text-muted-foreground">{line.unitName}{line.previous !== undefined ? ` · Existencia previa ${formatQuantity(line.previous)}` : ""}</p>{invalidKeys.has(line.key) ? <p className="text-xs text-red-600" role="alert">Cantidad o costo no válido.</p> : null}</div>
            <Field label="Cantidad contada"><input inputMode="decimal" className={inputClass} disabled={readOnly} value={line.quantity} onChange={(event) => setLines((current) => current.map((item) => item.key === line.key ? { ...item, quantity: event.target.value } : item))} /></Field>
            <Field label="Costo unitario"><input inputMode="decimal" className={inputClass} disabled={readOnly} value={line.cost} onChange={(event) => setLines((current) => current.map((item) => item.key === line.key ? { ...item, cost: event.target.value } : item))} /></Field>
            <button type="button" className={buttonClass} disabled={readOnly} aria-label={`Quitar ${line.productName}`} onClick={() => setLines((current) => current.filter((item) => item.key !== line.key))}><FiTrash2 aria-hidden="true" /></button>
          </li>)}
        </ul>}
      </section>
      {/* Guardar fijo al pie en móvil y tablet (QA-UI-010); en escritorio alto, pie normal a la derecha. */}
      <ActionBar desktop="actions-only" label="Conteo" value={`${lines.length} ${lines.length === 1 ? "renglón" : "renglones"}`} aria-label="Guardar conteo">
        {number && status?.canProcess && canModify ? <button type="button" className={buttonClass} disabled={saving} onClick={() => setConfirmProcess(true)} aria-label="Procesar inventario"><FiCheckCircle aria-hidden="true" /><span className="action-bar-secondary-label">Procesar inventario</span></button> : null}
        <button type="submit" className={`${primaryButtonClass} action-bar-primary px-5 text-base desktop-fit:text-sm`} disabled={readOnly || !lines.length}><FiSave aria-hidden="true" />{saving ? "Guardando…" : "Guardar conteo"}</button>
      </ActionBar>
    </form>
    {confirmProcess ? <AppDialog open title="Procesar inventario inicial" description={`Documento ${number}`} tone="warning" size="sm" closeDisabled={saving} onClose={() => setConfirmProcess(false)}
      footer={<div className="flex justify-end gap-2"><button type="button" className={buttonClass} disabled={saving} onClick={() => setConfirmProcess(false)}>Volver</button><button type="button" className={primaryButtonClass} disabled={saving} onClick={() => void process()}>{saving ? "Procesando…" : "Procesar"}</button></div>}>
      <p className="text-sm">Se registrarán movimientos de inventario para que la existencia del almacén iguale el conteo guardado. Después ya no podrás modificar este documento.</p>
    </AppDialog> : null}
  </section>;
}
