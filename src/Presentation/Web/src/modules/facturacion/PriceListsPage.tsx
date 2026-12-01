import { useCallback, useEffect, useRef, useState, type FormEvent } from "react";
import { FiEdit2, FiPlus, FiSave, FiSearch, FiTag, FiTrash2, FiXCircle } from "react-icons/fi";
import { obtenerCustomer } from "@/api/Customer";
import { AppDialog } from "@/components/ui/AppDialog";
import { PageHeader } from "@/components/ui/PageHeader";
import { SearchableSelect, type SearchableSelectOption } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import { Field, Notice, buttonClass, dangerButtonClass, inputClass, panelClass, primaryButtonClass } from "@/modules/inventoryProcesses/ProcessUi";
import { errorMessage, formatDate, formatMoney, todayInSantoDomingo } from "@/modules/inventoryProcesses/processDraft";
import Pagination from "@/Views/clientes/Pagination";
import {
  cancelPriceList, createPriceList, getPriceList, getPriceLists, getUnitPrices, resolvePrice, updatePriceList, updateUnitPrices,
  type PriceListSummary, type PriceResolution, type UnitPrices,
} from "./facturacionApi";
import { hasScale, priceListError, type PriceListDraftLine } from "./facturacionLogic";

type Tab = "lists" | "special" | "resolve";
const unitKey = (item: { productId: number; unitId: number }) => `${item.productId}-${item.unitId}`;
const unitOption = (item: UnitPrices): SearchableSelectOption => ({
  value: unitKey(item), text: `${item.productId} · ${item.productDescription} · ${item.unitDescription || "Unidad"} · Contado ${formatMoney(item.cashPrice)}`,
});

function useAnyAccess(capability: "consult" | "create" | "modify" | "cancel") {
  const product = useAccess(1, capability);
  const priceChange = useAccess(704, capability);
  return product || priceChange;
}

export default function PriceListsPage() {
  const [tab, setTab] = useState<Tab>("lists");
  const tabs: [Tab, string][] = [["lists", "Listas de precios"], ["special", "Precios especiales"], ["resolve", "Consultar precio"]];
  return (
    <section className="space-y-4 pb-4" aria-labelledby="price-lists-title">
      <PageHeader id="price-lists-title" context="Ventas · Precios" title="Listas de precios y precios especiales"
        description="Mantenimiento de listas (Duke_Comun) y de los precios especiales 1-4 por unidad. Ninguna rutina de ventas del sistema anterior los aplica automáticamente." />
      <div role="tablist" aria-label="Secciones" className="flex gap-2 overflow-x-auto pb-1">
        {tabs.map(([value, label]) => (
          <button key={value} role="tab" type="button" aria-selected={tab === value} onClick={() => setTab(value)}
            className={`min-h-11 shrink-0 rounded-xl border px-4 text-sm font-medium ${tab === value ? "border-primary bg-primary/10 text-primary" : "border-border bg-card hover:bg-muted"}`}>
            {label}
          </button>
        ))}
      </div>
      {tab === "lists" ? <ListsTab /> : tab === "special" ? <SpecialPricesTab /> : <ResolveTab />}
    </section>
  );
}

function ListsTab() {
  const canCreate = useAnyAccess("create");
  const canModify = useAnyAccess("modify");
  const canCancel = useAnyAccess("cancel");
  const [search, setSearch] = useState("");
  const [active, setActive] = useState({ search: "", includeCanceled: false });
  const [page, setPage] = useState(1);
  const [data, setData] = useState<{ items: PriceListSummary[]; totalItems: number; totalPages: number }>({ items: [], totalItems: 0, totalPages: 0 });
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [editing, setEditing] = useState<number | "new" | null>(null);
  const [canceling, setCanceling] = useState<PriceListSummary | null>(null);

  const load = useCallback(async (signal?: AbortSignal) => {
    setLoading(true);
    setError(null);
    try {
      const result = await getPriceLists(active.search, active.includeCanceled, page, signal);
      setData(result);
    } catch (cause) {
      if (!signal?.aborted) setError(errorMessage(cause));
    } finally {
      if (!signal?.aborted) setLoading(false);
    }
  }, [active, page]);

  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);
    return () => controller.abort();
  }, [load]);

  return <div className="space-y-3">
    {notice ? <Notice tone="success">{notice}</Notice> : null}
    <form className={`${panelClass} grid gap-3 sm:grid-cols-[1fr_auto_auto] sm:items-end`} onSubmit={(event) => { event.preventDefault(); setActive({ ...active, search: search.trim() }); setPage(1); }}>
      <Field label="Buscar lista"><input className={inputClass} value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Número o descripción" /></Field>
      <label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" className="size-4" checked={active.includeCanceled}
        onChange={(event) => { setActive({ ...active, includeCanceled: event.target.checked }); setPage(1); }} />Incluir anuladas</label>
      <div className="flex gap-2">
        <button type="submit" className={buttonClass}><FiSearch aria-hidden="true" />Buscar</button>
        {canCreate ? <button type="button" className={primaryButtonClass} onClick={() => setEditing("new")}><FiPlus aria-hidden="true" />Nueva lista</button> : null}
      </div>
    </form>
    {error ? <Notice tone="error">{error} <button type="button" className="ml-2 underline" onClick={() => void load()}>Reintentar</button></Notice> : null}
    {loading ? <p className={`${panelClass} text-center text-sm text-muted-foreground`} role="status">Cargando listas…</p> : null}
    {!loading && !error && data.items.length === 0 ? <p className={`${panelClass} text-center text-sm text-muted-foreground`}>No hay listas de precios registradas. Las tablas legacy están vacías: crea la primera con «Nueva lista».</p> : null}
    {!loading && data.items.length > 0 ? <ul className="grid gap-2 md:grid-cols-2">
      {data.items.map((item) => <li key={item.number} className={`${panelClass} flex flex-wrap items-center justify-between gap-3`}>
        <div className="min-w-0">
          <p className="font-semibold">#{item.number} · {item.description}</p>
          <p className="text-xs text-muted-foreground">{formatDate(item.date)} · {item.products} producto(s){item.isCanceled ? " · ANULADA" : ""}</p>
        </div>
        <div className="flex gap-2">
          <button type="button" className={buttonClass} onClick={() => setEditing(item.number)}><FiEdit2 aria-hidden="true" />{canModify && !item.isCanceled ? "Editar" : "Ver"}</button>
          {canCancel && !item.isCanceled ? <button type="button" className={buttonClass} onClick={() => setCanceling(item)}><FiXCircle aria-hidden="true" />Anular</button> : null}
        </div>
      </li>)}
    </ul> : null}
    {data.totalPages > 1 ? <Pagination page={page} totalPages={data.totalPages} totalItems={data.totalItems} currentItems={data.items.length} cargando={loading} onPageChange={setPage} countLabel="listas" /> : null}
    {editing !== null ? <PriceListEditor number={editing === "new" ? null : editing} readOnly={editing === "new" ? !canCreate : !canModify}
      onClose={() => setEditing(null)} onSaved={(number) => { setEditing(null); setNotice(`Lista ${number} guardada.`); void load(); }} /> : null}
    {canceling ? <CancelListDialog list={canceling} onClose={() => setCanceling(null)} onCanceled={() => { setNotice(`Lista ${canceling.number} anulada.`); setCanceling(null); void load(); }} /> : null}
  </div>;
}

function PriceListEditor({ number, readOnly, onClose, onSaved }: { number: number | null; readOnly: boolean; onClose: () => void; onSaved: (number: number) => void }) {
  const [date, setDate] = useState(todayInSantoDomingo);
  const [description, setDescription] = useState("");
  const [lines, setLines] = useState<PriceListDraftLine[]>([]);
  const [canceled, setCanceled] = useState(false);
  const [loading, setLoading] = useState(number !== null);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [options, setOptions] = useState<SearchableSelectOption[]>([]);
  const found = useRef(new Map<string, UnitPrices>());
  const busy = useRef(false);
  const locked = readOnly || canceled || saving;

  useEffect(() => {
    if (number === null) return;
    const controller = new AbortController();
    void getPriceList(number, controller.signal).then((detail) => {
      setDate(detail.date.slice(0, 10));
      setDescription(detail.description);
      setCanceled(detail.isCanceled);
      setLines(detail.lines.map((line) => ({ productId: line.productId, unitId: line.unitId, price: line.price,
        productDescription: line.productDescription, unitDescription: line.unitDescription })));
    }).catch((cause) => { if (!controller.signal.aborted) setError(errorMessage(cause)); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [number]);

  const search = async (text: string, signal?: AbortSignal) => {
    const page = await getUnitPrices(text.trim(), false, 1, signal);
    page.items.forEach((item) => found.current.set(unitKey(item), item));
    const result = page.items.map(unitOption);
    setOptions(result);
    return result;
  };
  const add = (value: string) => {
    const item = found.current.get(value);
    if (!item) return;
    if (lines.some((line) => unitKey(line) === value)) { setError("Ese producto y unidad ya están en la lista."); return; }
    setLines((current) => [...current, { productId: item.productId, unitId: item.unitId, price: item.cashPrice,
      productDescription: item.productDescription, unitDescription: item.unitDescription }]);
    setError(null);
  };
  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (busy.current || locked) return;
    const problem = priceListError(description, lines);
    if (problem) { setError(problem); return; }
    busy.current = true;
    setSaving(true);
    setError(null);
    try {
      const payload = { date, description: description.trim(), lines: lines.map(({ productId, unitId, price }) => ({ productId, unitId, price })) };
      const result = number === null ? await createPriceList(payload) : await updatePriceList(number, payload);
      onSaved(result.number);
    } catch (cause) {
      setError(errorMessage(cause));
    } finally {
      busy.current = false;
      setSaving(false);
    }
  };

  return <AppDialog open size="xl" icon={<FiTag />} title={number === null ? "Nueva lista de precios" : `Lista de precios ${number}`}
    description={canceled ? "Lista anulada: solo consulta." : "Precio por producto y unidad."} onClose={onClose} closeDisabled={saving}
    footer={<div className="flex flex-wrap justify-end gap-2"><button type="button" className={buttonClass} onClick={onClose} disabled={saving}>Cerrar</button>
      {!locked ? <button type="submit" form="price-list-form" className={primaryButtonClass} disabled={saving || loading}><FiSave aria-hidden="true" />{saving ? "Guardando…" : "Guardar lista"}</button> : null}</div>}>
    {loading ? <p role="status" className="text-sm text-muted-foreground">Cargando lista…</p> : <form id="price-list-form" className="space-y-3" onSubmit={save}>
      <fieldset disabled={locked} className="grid min-w-0 gap-3 sm:grid-cols-[180px_1fr]">
        <Field label="Fecha"><input type="date" className={inputClass} value={date} onChange={(event) => setDate(event.target.value)} required /></Field>
        <Field label="Descripción" hint={`${description.length}/150`}><input className={inputClass} maxLength={150} value={description} onChange={(event) => setDescription(event.target.value)} /></Field>
      </fieldset>
      {!locked ? <Field label="Agregar producto"><SearchableSelect label="Producto y unidad" value="" options={options} placeholder="Buscar por código o descripción" searchOptions={search} onChange={add} /></Field> : null}
      <div className="max-h-[50vh] overflow-auto rounded-xl border border-border">
        <table className="w-full min-w-[520px] text-sm">
          <thead className="sticky top-0 bg-muted text-left text-xs"><tr><th className="p-2">Producto</th><th className="p-2">Unidad</th><th className="p-2 text-right">Precio</th><th className="p-2" /></tr></thead>
          <tbody>
            {lines.map((line, index) => <tr key={unitKey(line)} className="border-t border-border">
              <td className="p-2">{line.productId} · {line.productDescription}</td>
              <td className="p-2">{line.unitDescription}</td>
              <td className="p-2 text-right"><input aria-label={`Precio de ${line.productDescription}`} type="number" inputMode="decimal" step="0.01" min="0" disabled={locked}
                className={`${inputClass} w-32 text-right`} value={line.price}
                onChange={(event) => setLines((current) => current.map((item, position) => position === index ? { ...item, price: Number(event.target.value) } : item))} /></td>
              <td className="p-2 text-right">{!locked ? <button type="button" aria-label={`Quitar ${line.productDescription}`} className={buttonClass}
                onClick={() => setLines((current) => current.filter((_, position) => position !== index))}><FiTrash2 aria-hidden="true" /></button> : null}</td>
            </tr>)}
            {lines.length === 0 ? <tr><td colSpan={4} className="p-4 text-center text-muted-foreground">Agrega productos a la lista.</td></tr> : null}
          </tbody>
        </table>
      </div>
      {error ? <Notice tone="error">{error}</Notice> : null}
    </form>}
  </AppDialog>;
}

function CancelListDialog({ list, onClose, onCanceled }: { list: PriceListSummary; onClose: () => void; onCanceled: () => void }) {
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const busy = useRef(false);
  const confirm = async () => {
    if (busy.current) return;
    busy.current = true;
    setSaving(true);
    try {
      await cancelPriceList(list.number);
      onCanceled();
    } catch (cause) {
      setError(errorMessage(cause));
    } finally {
      busy.current = false;
      setSaving(false);
    }
  };
  return <AppDialog open size="sm" tone="danger" icon={<FiXCircle />} title={`Anular lista ${list.number}`} description={list.description} onClose={onClose} closeDisabled={saving}
    footer={<div className="flex justify-end gap-2"><button type="button" className={buttonClass} onClick={onClose} disabled={saving}>Volver</button>
      <button type="button" className={dangerButtonClass} onClick={() => void confirm()} disabled={saving}>{saving ? "Anulando…" : "Confirmar anulación"}</button></div>}>
    <p className="text-sm">La lista quedará marcada como anulada y no se ofrecerá para consultar precios.</p>
    {error ? <Notice tone="error">{error}</Notice> : null}
  </AppDialog>;
}

type SpecialKey = "special1" | "special2" | "special3" | "special4";
const SPECIAL_KEYS: [SpecialKey, string][] = [["special1", "Especial"], ["special2", "Especial 2"], ["special3", "Especial 3"], ["special4", "Especial 4"]];

function SpecialPricesTab() {
  const canModify = useAnyAccess("modify");
  const [search, setSearch] = useState("");
  const [active, setActive] = useState({ search: "", onlySpecial: false });
  const [page, setPage] = useState(1);
  const [data, setData] = useState<{ items: UnitPrices[]; totalItems: number; totalPages: number }>({ items: [], totalItems: 0, totalPages: 0 });
  const [edits, setEdits] = useState<Record<string, Partial<Record<SpecialKey, string>>>>({});
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const busy = useRef(false);

  const load = useCallback(async (signal?: AbortSignal) => {
    setLoading(true);
    setError(null);
    try {
      setData(await getUnitPrices(active.search, active.onlySpecial, page, signal));
      setEdits({});
    } catch (cause) {
      if (!signal?.aborted) setError(errorMessage(cause));
    } finally {
      if (!signal?.aborted) setLoading(false);
    }
  }, [active, page]);

  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);
    return () => controller.abort();
  }, [load]);

  const changed = data.items.filter((item) => edits[unitKey(item)]);
  const save = async () => {
    if (busy.current || changed.length === 0) return;
    const payload = changed.map((item) => {
      const edit = edits[unitKey(item)] ?? {};
      const value = (key: SpecialKey) => edit[key] === undefined ? item[key] : Number(edit[key]);
      return { productId: item.productId, unitId: item.unitId, special1: value("special1"), special2: value("special2"), special3: value("special3"),
        special4: value("special4"), previousSpecial1: item.special1, previousSpecial2: item.special2, previousSpecial3: item.special3, previousSpecial4: item.special4 };
    });
    if (payload.some((row) => [row.special1, row.special2, row.special3, row.special4].some((value) => !(value >= 0) || !hasScale(value)))) {
      setError("Los precios deben ser montos positivos con dos decimales.");
      return;
    }
    busy.current = true;
    setSaving(true);
    setError(null);
    try {
      const result = await updateUnitPrices(payload);
      setNotice(`Se actualizaron ${result.updated} precio(s) especial(es).`);
      await load();
    } catch (cause) {
      setError(errorMessage(cause));
    } finally {
      busy.current = false;
      setSaving(false);
    }
  };

  return <div className="space-y-3">
    {notice ? <Notice tone="success">{notice}</Notice> : null}
    <form className={`${panelClass} grid gap-3 sm:grid-cols-[1fr_auto_auto] sm:items-end`} onSubmit={(event) => { event.preventDefault(); setActive({ ...active, search: search.trim() }); setPage(1); }}>
      <Field label="Producto"><input className={inputClass} value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Código, descripción o referencia" /></Field>
      <label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" className="size-4" checked={active.onlySpecial}
        onChange={(event) => { setActive({ ...active, onlySpecial: event.target.checked }); setPage(1); }} />Solo con precio especial distinto</label>
      <button type="submit" className={buttonClass}><FiSearch aria-hidden="true" />Buscar</button>
    </form>
    {error ? <Notice tone="error">{error}</Notice> : null}
    {loading ? <p className={`${panelClass} text-center text-sm text-muted-foreground`} role="status">Cargando precios…</p> : null}
    {!loading && data.items.length === 0 && !error ? <p className={`${panelClass} text-center text-sm text-muted-foreground`}>No hay productos con ese criterio.</p> : null}
    {!loading && data.items.length > 0 ? <div className="overflow-x-auto rounded-2xl border border-border bg-card">
      <table className="w-full min-w-[860px] text-sm">
        <thead className="bg-muted text-left text-xs"><tr><th className="p-2">Producto</th><th className="p-2">Unidad</th><th className="p-2 text-right">Contado</th><th className="p-2 text-right">Crédito</th>
          {SPECIAL_KEYS.map(([, label]) => <th key={label} className="p-2 text-right">{label}</th>)}</tr></thead>
        <tbody>{data.items.map((item) => <tr key={unitKey(item)} className="border-t border-border">
          <td className="p-2">{item.productId} · {item.productDescription}</td>
          <td className="p-2">{item.unitDescription}{item.isBaseUnit ? " (base)" : ""}</td>
          <td className="p-2 text-right tabular-nums">{formatMoney(item.cashPrice)}</td>
          <td className="p-2 text-right tabular-nums">{formatMoney(item.creditPrice)}</td>
          {SPECIAL_KEYS.map(([key, label]) => <td key={key} className="p-2 text-right">
            {canModify ? <input aria-label={`${label} de ${item.productDescription}`} type="number" inputMode="decimal" step="0.01" min="0" disabled={saving}
              className={`${inputClass} w-28 text-right`} value={edits[unitKey(item)]?.[key] ?? String(item[key])}
              onChange={(event) => setEdits((current) => ({ ...current, [unitKey(item)]: { ...current[unitKey(item)], [key]: event.target.value } }))} />
              : <span className="tabular-nums">{formatMoney(item[key])}</span>}
          </td>)}
        </tr>)}</tbody>
      </table>
    </div> : null}
    <div className="flex flex-wrap items-center justify-between gap-2">
      {data.totalPages > 1 ? <Pagination page={page} totalPages={data.totalPages} totalItems={data.totalItems} currentItems={data.items.length} cargando={loading} onPageChange={setPage} countLabel="unidades" /> : <span />}
      {canModify ? <button type="button" className={primaryButtonClass} disabled={saving || changed.length === 0} onClick={() => void save()}>
        <FiSave aria-hidden="true" />{saving ? "Guardando…" : `Guardar cambios (${changed.length})`}</button> : null}
    </div>
  </div>;
}

function ResolveTab() {
  const [customers, setCustomers] = useState<SearchableSelectOption[]>([]);
  const [units, setUnits] = useState<SearchableSelectOption[]>([]);
  const [lists, setLists] = useState<SearchableSelectOption[]>([]);
  const [customerId, setCustomerId] = useState("");
  const [unit, setUnit] = useState("");
  const [kind, setKind] = useState("0");
  const [listNumber, setListNumber] = useState("");
  const [result, setResult] = useState<PriceResolution | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    void getPriceLists("", false, 1, controller.signal)
      .then((page) => setLists([{ value: "", text: "Sin lista" }, ...page.items.map((item) => ({ value: String(item.number), text: `#${item.number} · ${item.description}` }))]))
      .catch(() => setLists([{ value: "", text: "Sin lista" }]));
    return () => controller.abort();
  }, []);

  const searchCustomers = async (text: string, signal?: AbortSignal) => {
    const page = await obtenerCustomer(text.trim(), 1, 30, signal);
    const options = page.items.filter((item) => item.nulo === 0).map((item) => ({ value: String(item.codcli), text: `${item.codcli} · ${item.nomcli.trim()}` }));
    setCustomers(options);
    return options;
  };
  const searchUnits = async (text: string, signal?: AbortSignal) => {
    const page = await getUnitPrices(text.trim(), false, 1, signal);
    const options = page.items.map(unitOption);
    setUnits(options);
    return options;
  };
  const consult = async (event: FormEvent) => {
    event.preventDefault();
    if (!customerId || !unit) { setError("Selecciona cliente y producto."); return; }
    const [productId, unitId] = unit.split("-").map(Number);
    setLoading(true);
    setError(null);
    try {
      setResult(await resolvePrice({ customerId: Number(customerId), productId, unitId, invoiceKind: Number(kind), listNumber: listNumber ? Number(listNumber) : undefined }));
    } catch (cause) {
      setResult(null);
      setError(errorMessage(cause));
    } finally {
      setLoading(false);
    }
  };

  return <div className="space-y-3">
    <form className={`${panelClass} grid gap-3 md:grid-cols-2 md:items-end`} onSubmit={consult}>
      <Field label="Cliente"><SearchableSelect label="Cliente" value={customerId} options={customers} placeholder="Buscar cliente" searchOptions={searchCustomers} onChange={setCustomerId} /></Field>
      <Field label="Producto y unidad"><SearchableSelect label="Producto y unidad" value={unit} options={units} placeholder="Buscar producto" searchOptions={searchUnits} onChange={setUnit} /></Field>
      <Field label="Condición"><SearchableSelect label="Condición" value={kind} options={[{ value: "0", text: "Contado" }, { value: "1", text: "Crédito" }]} placeholder="Condición" onChange={setKind} /></Field>
      <Field label="Lista de precios"><SearchableSelect label="Lista de precios" value={listNumber} options={lists} placeholder="Sin lista" onChange={setListNumber} /></Field>
      <div className="md:col-span-2 flex justify-end"><button type="submit" className={primaryButtonClass} disabled={loading}><FiSearch aria-hidden="true" />{loading ? "Consultando…" : "Consultar precio"}</button></div>
    </form>
    {error ? <Notice tone="error">{error}</Notice> : null}
    {result ? <section className={`${panelClass} space-y-2`} aria-label="Precio sugerido">
      <p className="text-lg font-semibold">Precio sugerido: <span className="tabular-nums text-primary">{formatMoney(result.suggestedPrice)}</span></p>
      <p className="text-sm text-muted-foreground">Regla: {result.rule} · Nivel de precio del cliente: {result.customerPriceLevel}</p>
      <dl className="grid grid-cols-2 gap-x-4 gap-y-1 text-sm sm:grid-cols-4">
        {([["Contado", result.cashPrice], ["Crédito", result.creditPrice], ["Especial", result.special1], ["Especial 2", result.special2],
          ["Especial 3", result.special3], ["Especial 4", result.special4], ["Lista", result.listPrice]] as const).map(([label, value]) =>
          <div key={label}><dt className="text-xs text-muted-foreground">{label}</dt><dd className="tabular-nums">{value === null ? "—" : formatMoney(value)}</dd></div>)}
      </dl>
      <Notice tone="info">Regla inferida: el sistema anterior no aplica listas ni niveles en sus procedimientos de venta; cotización, pedido y factura siguen usando el precio que se digita.</Notice>
    </section> : null}
  </div>;
}
