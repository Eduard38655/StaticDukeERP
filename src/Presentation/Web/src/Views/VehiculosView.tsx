import { Access } from "@/modules/security/PermissionAccess";
import { hasAccess } from "@/modules/security/access";
import { useAppStore } from "@/store/useAppStore";
import { useEffect, useRef, useState, type Dispatch, type FormEvent, type KeyboardEvent, type MouseEvent, type ReactNode, type SetStateAction } from "react";
import { FiEdit2, FiFilter, FiPlus, FiSearch, FiTrash2, FiTruck, FiX } from "react-icons/fi";
import SlimSelect from "slim-select/react";
import { GetAllColores } from "@/api/Color";
import { GetAllMarcasVehiculo } from "@/api/MarcaVehiculo";
import { GetAllModelos } from "@/api/Modelo";
import { InsertarCliente, obtenerCustomer, type CreateCustomer } from "@/api/Customer";
import CustomerCreationDialog from "./clientes/CustomerCreationDialog";
import { SearchableSelect as EntitySearchableSelect } from "@/components/ui/SearchableSelect";
import { codigoMantenimiento, getProductosMantenimiento, type MantenimientoInput, type MantenimientoKey, type ProductoVehiculo } from "@/api/MantenimientoVehiculo";
import type { CicloCambio } from "@/Types/cicloCambio";
import type { MantenimientoVehiculo } from "@/Types/mantenimientoVehiculo";
import type { Vehiculo } from "@/Types/vehiculo";
import Pagination from "@/Views/clientes/Pagination";
import { useCicloCambioStore } from "@/store/useCicloCambioStore";
import { useMantenimientoVehiculoStore } from "@/store/useMantenimientoVehiculoStore";
import { useVehiculoStore } from "@/store/useVehiculoStore";
import type { VehiculoInput } from "@/api/Vehiculos";
import { CHANGE_INTERVAL_OPTIONS, CHANGE_TIME_OPTIONS, DEFAULT_CHANGE_CODE, intervalCodeFromVehicle, timeCodeFromVehicle } from "@/modules/vehicles/oilChangeSchedule";
import { PageHeader } from "@/components/ui/PageHeader";
import { MaintenanceAlertsTab, VehicleHistoryTab } from "@/modules/contabilidadVehiculos/VehicleServiceTabs";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { useCardsLayout } from "@/components/ui/useCardsLayout";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";
import { errorParaAviso } from "@/store/errorCarga";

type Tab = "vehiculos" | "aceite" | "filtros" | "filtro-aceite" | "ciclos" | "historial" | "alertas";
type Option = { id: number; label: string; marcaId?: number };
const PAGE_SIZE = 10;
// Cada pestaña corresponde a un programa legacy: 120 vehículos, 121 aceites, 122 filtros de aire, 123 filtros de aceite, 125 ciclos.
// Historial (120, o 121–123 para el uso por modelo) y alertas (120 o 125) no tienen programa propio en invdbfprogramas.
const tabs: Array<{ id: Tab; label: string; code: number; alt?: number[] }> = [
  { id: "vehiculos", label: "Vehículos", code: 120 },
  { id: "aceite", label: "Aceites por modelo/año", code: 121 },
  { id: "filtros", label: "Filtros de aire por modelo/año", code: 122 },
  { id: "filtro-aceite", label: "Filtros de aceite", code: 123 },
  { id: "ciclos", label: "Ciclos de cambio", code: 125 },
  { id: "historial", label: "Historial de uso", code: 120, alt: [121, 122, 123] },
  { id: "alertas", label: "Alertas de cambio", code: 120, alt: [125] },
];

const errorMessage = (error: unknown) => error instanceof Error ? error.message : "No se pudieron cargar los catálogos.";

async function getAllModelOptions(): Promise<Option[]> {
  const firstPage = await GetAllModelos("", 1, 100);
  const remainingPages = firstPage.totalPages > 1
    ? await Promise.all(Array.from({ length: firstPage.totalPages - 1 }, (_, index) => GetAllModelos("", index + 2, 100)))
    : [];
  return [firstPage, ...remainingPages].flatMap((page) => page.items.map((item) => ({ id: item.codMod, label: item.desMod, marcaId: item.codMar })));
}

interface VehicleCatalogs { marcas: Option[]; modelos: Option[]; colores: Option[]; clientes: Option[] }

function fetchVehicleCatalogs(): Promise<VehicleCatalogs> {
  return Promise.all([
    GetAllMarcasVehiculo("", 1, 100),
    getAllModelOptions(),
    GetAllColores("", 1, 100),
    obtenerCustomer("", 1, 100),
  ]).then(([marcaPage, modelOptions, colorPage, customerPage]) => ({
    marcas: marcaPage.items.map((item) => ({ id: item.codMar, label: item.desMar })),
    modelos: modelOptions,
    colores: colorPage.items.map((item) => ({ id: item.codCol, label: item.desCol })),
    clientes: customerPage.items.map((item) => ({ id: item.codcli, label: item.nomcli })),
  }));
}

export default function VehiculosView() {
  const session = useAppStore((state) => state.sesion);
  const allowedTabs = tabs.filter((item) => [item.code, ...(item.alt ?? [])].some((code) => hasAccess(session, code)));
  const [selectedTab, setTab] = useState<Tab>("vehiculos");
  const tab = allowedTabs.some((item) => item.id === selectedTab) ? selectedTab : allowedTabs[0]?.id;
  const [marcas, setMarcas] = useState<Option[]>([]);
  const [modelos, setModelos] = useState<Option[]>([]);
  const [colores, setColores] = useState<Option[]>([]);
  const [clientes, setClientes] = useState<Option[]>([]);
  // QA-UI-041: los catálogos de apoyo (marcas, modelos, colores, clientes) se pueden reintentar y su
  // aviso se limpia al recuperarse: con Reintentar, al volver la red o cuando la tabla vuelve a cargar.
  const [catalogError, setCatalogError] = useState<unknown>(null);
  const [catalogLoading, setCatalogLoading] = useState(false);
  const tableError = useVehiculoStore((state) => state.error);

  // Una sola carga en curso: el evento online, la recuperación de la tabla y Reintentar pueden llegar
  // juntos; sin esto se pedía dos veces el catálogo de modelos (15 páginas). Ronda 5.
  const catalogRequest = useRef<Promise<void> | null>(null);
  const applyCatalogs = (factory: () => Promise<VehicleCatalogs>) => {
    if (catalogRequest.current) return catalogRequest.current;
    const request = factory()
    .then((catalogs) => {
      setMarcas(catalogs.marcas);
      setModelos(catalogs.modelos);
      setColores(catalogs.colores);
      setClientes(catalogs.clientes);
      setCatalogError(null);
    })
    .catch((error: unknown) => setCatalogError(error))
    .finally(() => {
      setCatalogLoading(false);
      catalogRequest.current = null;
    });
    catalogRequest.current = request;
    return request;
  };

  const retryCatalogs = () => {
    setCatalogLoading(true);
    void applyCatalogs(fetchVehicleCatalogs);
  };

  useEffect(() => {
    void applyCatalogs(fetchVehicleCatalogs);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- carga inicial única; los setters son estables
  }, []);

  // Si fallaron los catálogos, se reintentan solos cuando la tabla se recupera y al volver la red.
  const hasCatalogError = catalogError !== null;
  const previousTableError = useRef(tableError);
  useEffect(() => {
    const recovered = previousTableError.current !== null && tableError === null;
    previousTableError.current = tableError;
    if (hasCatalogError && recovered) void applyCatalogs(fetchVehicleCatalogs);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- applyCatalogs solo usa setters estables
  }, [tableError, hasCatalogError]);

  useEffect(() => {
    if (!hasCatalogError) return;
    const retry = () => void applyCatalogs(fetchVehicleCatalogs);
    window.addEventListener("online", retry);
    return () => window.removeEventListener("online", retry);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- applyCatalogs solo usa setters estables
  }, [hasCatalogError]);

  return (
    <section className="h-full min-h-0 space-y-4 overflow-y-auto pb-4 pr-1 [&_button:not(:disabled)]:cursor-pointer" aria-labelledby="vehiculos-title">
      <PageHeader
        id="vehiculos-title"
        context="Inventario · Vehículos"
        title="Vehículos y mantenimiento"
        description="Administra unidades, consumibles compatibles por modelo y año, y sus ciclos de cambio."
      />

      <nav className="flex gap-1 overflow-x-auto rounded-2xl border border-border bg-card p-1.5 shadow-sm" aria-label="Secciones de vehículos">
        {allowedTabs.map((item) => <button key={item.id} type="button" onClick={() => setTab(item.id)} aria-current={tab === item.id ? "page" : undefined} className={`whitespace-nowrap rounded-xl px-3.5 py-2.5 text-sm font-medium transition pointer-coarse:min-h-11 active:bg-muted ${tab === item.id ? "bg-primary text-primary-foreground shadow-sm" : "text-muted-foreground hover:bg-muted hover:text-foreground"}`}>{item.label}</button>)}
      </nav>

      {/* Un solo aviso: si la tabla de vehículos también falló, se ve el suyo y, al recuperarse, los catálogos se recargan solos. */}
      {catalogError && !(tab === "vehiculos" && tableError) ? <ErrorNotice error={catalogError} fallback={errorMessage(catalogError)} onRetry={retryCatalogs} retrying={catalogLoading} /> : null}
      {tab === "vehiculos" ? <VehiculosTab marcas={marcas} modelos={modelos} colores={colores} clientes={clientes} setClientes={setClientes} /> : null}
      {tab === "ciclos" ? <CiclosTab /> : null}
      {tab === "historial" ? <VehicleHistoryTab modelos={modelos} /> : null}
      {tab === "alertas" ? <MaintenanceAlertsTab /> : null}
      {tab === "aceite" || tab === "filtros" || tab === "filtro-aceite" ? <MantenimientoTab key={tab} categoria={tab} modelos={modelos} /> : null}
    </section>
  );
}

function VehiculosTab({ marcas, modelos, colores, clientes, setClientes }: { marcas: Option[]; modelos: Option[]; colores: Option[]; clientes: Option[]; setClientes: Dispatch<SetStateAction<Option[]>> }) {
  const items = useVehiculoStore((state) => state.vehiculos);
  const totalItems = useVehiculoStore((state) => state.totalItems);
  const totalPages = useVehiculoStore((state) => state.totalPages);
  const loading = useVehiculoStore((state) => state.loading);
  const saving = useVehiculoStore((state) => state.saving);
  const error = useVehiculoStore((state) => state.error); const errorDetalle = useVehiculoStore((state) => state.errorDetalle);
  const cargar = useVehiculoStore((state) => state.cargar);
  const crear = useVehiculoStore((state) => state.crear);
  const actualizar = useVehiculoStore((state) => state.actualizar);
  const eliminar = useVehiculoStore((state) => state.eliminar);
  const limpiarError = useVehiculoStore((state) => state.limpiarError);
  const [search, setSearch] = useState("");
  const [activeSearch, setActiveSearch] = useState("");
  const [page, setPage] = useState(1);
  const [editing, setEditing] = useState<Vehiculo | null>(null);
  const [formOpen, setFormOpen] = useState(false);
  const [deleteTarget, setDeleteTarget] = useState<Vehiculo | null>(null);
  const [form, setForm] = useState<VehiculoInput>(emptyVehicle());
  const [customerCreation, setCustomerCreation] = useState<{ suggestion: string; initialRnc: string } | null>(null);

  useEffect(() => { void cargar(activeSearch, page, PAGE_SIZE); }, [activeSearch, cargar, page]);
  const setField = <K extends keyof VehiculoInput>(key: K, value: VehiculoInput[K]) => setForm((current) => ({ ...current, [key]: value }));
  const requestCustomerCreation = (search: string) => {
    const isRnc = /^[\d\s-]+$/.test(search) && search.replace(/\D/g, "").length >= 9;
    setCustomerCreation({ suggestion: isRnc ? "" : search, initialRnc: isRnc ? search : "" });
  };
  const createCustomer = async (customer: CreateCustomer) => {
    const created = await InsertarCliente(customer);
    setClientes((current) => [{ id: created.codcli, label: created.nomcli.trim() }, ...current.filter((item) => item.id !== created.codcli)]);
    setField("codCli", created.codcli);
    setCustomerCreation(null);
  };
  const closeForm = () => { if (!saving) { setEditing(null); setFormOpen(false); limpiarError(); } };
  // Ronda 5: el alta abre vacía («Selecciona…»); antes traía la primera marca, modelo, color y cliente
  // y era fácil guardar un vehículo con datos equivocados. Se exige elegir cada uno antes de enviar.
  const [formError, setFormError] = useState<string | null>(null);
  const openCreate = () => { limpiarError(); setFormError(null); setEditing(null); setForm(emptyVehicle()); setFormOpen(true); };
  const openEdit = (item: Vehiculo) => { limpiarError(); setFormError(null); setEditing(item); setForm({ plaVeh: item.plaVeh.trim(), codMar: item.codMar, codMod: item.codMod, codCol: item.codCol, anoVeh: item.anoVeh, codCli: item.codCli, nulo: item.nulo, desVeh: item.desVeh, kmsCam: intervalCodeFromVehicle(item.kmsCam) || DEFAULT_CHANGE_CODE, tieCam: timeCodeFromVehicle(item.tieCam) || DEFAULT_CHANGE_CODE, tipCam: item.tipCam, alerta: item.alerta }); setFormOpen(true); };
  const submitSearch = (event: FormEvent) => { event.preventDefault(); setActiveSearch(search.trim()); setPage(1); };
  const submit = async (event: FormEvent) => { event.preventDefault(); const missing = [!form.codMar && "la marca", !form.codMod && "el modelo", !form.codCol && "el color", !form.codCli && "el cliente"].filter(Boolean); if (missing.length > 0) { setFormError(`Selecciona ${missing.join(", ").replace(/, ([^,]*)$/, " y $1")}.`); return; } setFormError(null); const success = editing ? await actualizar(editing.codVeh, form) : await crear(form); if (success) { setEditing(null); setFormOpen(false); void cargar(activeSearch, page, PAGE_SIZE); } };
  const confirmDelete = async () => { if (deleteTarget && await eliminar(deleteTarget.codVeh)) { setDeleteTarget(null); void cargar(activeSearch, page, PAGE_SIZE); } };

  return <CatalogCard code={120} title="Unidades registradas" errorAviso={errorParaAviso(error, errorDetalle)} onRetry={() => void cargar(activeSearch, page, PAGE_SIZE)} retrying={loading} count={totalItems} search={search} setSearch={setSearch} activeSearch={activeSearch} submitSearch={submitSearch} clearSearch={() => { setSearch(""); setActiveSearch(""); setPage(1); }} onNew={openCreate} error={error}>
    {formOpen ? <VehicleForm form={form} setField={setField} marcas={marcas} modelos={modelos} colores={colores} clientes={clientes} saving={saving} editing={editing !== null} error={formError ?? error} onSubmit={submit} onCancel={closeForm} onRequestCreateCustomer={requestCustomerCreation} /> : null}
    {loading ? <Loading /> : items.length === 0 ? <Empty text={activeSearch ? "No encontramos vehículos" : "No hay vehículos registrados"} /> : <ResponsiveTable cardsBelow="md" wrapperClassName="overflow-x-auto" className="w-full text-left text-[13px]"><thead className="border-b border-border bg-muted/50 text-xs uppercase tracking-wider text-muted-foreground"><tr><th className="px-4 py-3">Placa</th><th className="px-4 py-3">Marca / modelo</th><th className="px-4 py-3">Año</th><th className="px-4 py-3">Color</th><th className="px-4 py-3">Cliente</th><th className="px-4 py-3 text-right">Acciones</th></tr></thead><tbody className="divide-y divide-border">{items.map((item) => <tr key={item.codVeh} className="hover:bg-muted/30"><td className="px-4 py-3 font-mono font-semibold text-foreground">{item.plaVeh.trim()}</td><td className="px-4 py-3"><span className="font-medium text-foreground">{item.desMar || `Marca ${item.codMar}`}</span><span className="block text-xs text-muted-foreground">{item.desMod || `Modelo ${item.codMod}`}</span></td><td className="px-4 py-3 text-muted-foreground">{item.anoVeh}</td><td className="px-4 py-3 text-muted-foreground">{item.desCol || `Color ${item.codCol}`}</td><td className="px-4 py-3 text-muted-foreground">{item.nomCli || `Cliente ${item.codCli}`}</td><td className="px-4 py-3"><div className="flex justify-end gap-2"><Access code={120} capability="modify"><button type="button" onClick={() => openEdit(item)} className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg border border-border text-muted-foreground hover:border-primary/30 hover:bg-primary/5 hover:text-primary" aria-label={`Editar ${item.plaVeh}`}><FiEdit2 /></button></Access><Access code={120} capability="cancel"><button type="button" onClick={() => { limpiarError(); setDeleteTarget(item); }} className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg border border-border text-muted-foreground hover:border-red-200 hover:bg-red-50 hover:text-destructive" aria-label={`Eliminar ${item.plaVeh}`}><FiTrash2 /></button></Access></div></td></tr>)}</tbody></ResponsiveTable>}
    <Pagination page={page} totalPages={totalPages || 1} totalItems={totalItems} currentItems={items.length} cargando={loading} onPageChange={setPage} countLabel="vehículos" />
    {deleteTarget ? <ConfirmModal code={120} title="Eliminar vehículo" description={<>El vehículo <strong>{deleteTarget.plaVeh.trim()}</strong> se marcará como inactivo.</>} saving={saving} error={error} onCancel={() => { if (!saving) { setDeleteTarget(null); limpiarError(); } }} onConfirm={() => void confirmDelete()} /> : null}
    {customerCreation ? <CustomerCreationDialog suggestion={customerCreation.suggestion} initialRnc={customerCreation.initialRnc} onCancel={() => setCustomerCreation(null)} onCreate={createCustomer} /> : null}
  </CatalogCard>;
}

function VehicleForm({ form, setField, marcas, modelos, colores, clientes, saving, editing, error, onSubmit, onCancel, onRequestCreateCustomer }: { form: VehiculoInput; setField: <K extends keyof VehiculoInput>(key: K, value: VehiculoInput[K]) => void; marcas: Option[]; modelos: Option[]; colores: Option[]; clientes: Option[]; saving: boolean; editing: boolean; error: string | null; onSubmit: (event: FormEvent) => void; onCancel: () => void; onRequestCreateCustomer: (search: string) => void }) {
  const availableModels = form.codMar ? modelos.filter((item) => item.marcaId === form.codMar) : modelos;
  return <FormModal id="vehicle-form-title" eyebrow="Vehículos" title={editing ? "Editar vehículo" : "Nuevo vehículo"} description="Completa la identificación de la unidad y sus parámetros de mantenimiento." saving={saving} submitLabel={editing ? "Guardar cambios" : "Crear vehículo"} error={error} onSubmit={onSubmit} onCancel={onCancel} maxWidth="max-w-5xl"><div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3"><Field label="Placa"><input autoFocus required maxLength={10} value={form.plaVeh} onChange={(event) => setField("plaVeh", event.target.value)} /></Field><Field label="Marca"><SearchableSelect label="Marca" value={form.codMar} options={marcas} placeholder="Selecciona una marca" onChange={(value) => { setField("codMar", value); setField("codMod", modelos.find((item) => item.marcaId === value)?.id ?? 0); }} /></Field><Field label="Modelo"><SearchableSelect label="Modelo" value={form.codMod} options={availableModels} placeholder={form.codMar ? "Selecciona un modelo" : "Selecciona primero una marca"} onChange={(value) => setField("codMod", value)} /></Field><Field label="Año"><input required type="number" min={1900} max={2100} value={form.anoVeh} onChange={(event) => setField("anoVeh", Number(event.target.value))} /></Field><Field label="Color"><SearchableSelect label="Color" value={form.codCol} options={colores} placeholder="Selecciona un color" onChange={(value) => setField("codCol", value)} /></Field><Field label="Cliente"><EntitySearchableSelect label="Cliente" value={form.codCli ? String(form.codCli) : ""} options={clientes.map((item) => ({ value: String(item.id), text: item.label }))} placeholder="Selecciona un cliente" searchOptions={async (search) => { const page = await obtenerCustomer(search, 1, 100); return page.items.map((item) => ({ value: String(item.codcli), text: item.nomcli.trim() })); }} createActionLabel="Crear cliente nuevo" onCreateAction={onRequestCreateCustomer} onChange={(value) => setField("codCli", Number(value))} /></Field><Field label="Descripción"><input maxLength={140} value={form.desVeh} onChange={(event) => setField("desVeh", event.target.value)} placeholder="Ej. Corolla de operaciones" /></Field><Field label="Cambios cada"><select className="w-full" value={form.kmsCam} onChange={(event) => setField("kmsCam", Number(event.target.value))}>{CHANGE_INTERVAL_OPTIONS.map((option) => <option key={option.code} value={option.code}>{option.label}</option>)}</select></Field><Field label="Tiempo"><select className="w-full" value={form.tieCam} onChange={(event) => setField("tieCam", Number(event.target.value))}>{CHANGE_TIME_OPTIONS.map((option) => <option key={option.code} value={option.code}>{option.label}</option>)}</select></Field><Field label="Tipo de cambio"><input type="number" min={0} value={form.tipCam ?? ""} onChange={(event) => setField("tipCam", event.target.value === "" ? null : Number(event.target.value))} /></Field><Field label="Alerta"><input type="number" min={0} value={form.alerta ?? ""} onChange={(event) => setField("alerta", event.target.value === "" ? null : Number(event.target.value))} /></Field>{editing ? <Field label="Estado"><select value={form.nulo} onChange={(event) => setField("nulo", Number(event.target.value))}><option value={0}>Activo</option><option value={1}>Inactivo</option></select></Field> : null}</div></FormModal>;
}

function MantenimientoTab({ categoria, modelos }: { categoria: Exclude<Tab, "vehiculos" | "ciclos" | "historial" | "alertas">; modelos: Option[] }) {
  const items = useMantenimientoVehiculoStore((state) => state.items); const totalItems = useMantenimientoVehiculoStore((state) => state.totalItems); const totalPages = useMantenimientoVehiculoStore((state) => state.totalPages); const loading = useMantenimientoVehiculoStore((state) => state.loading); const saving = useMantenimientoVehiculoStore((state) => state.saving); const error = useMantenimientoVehiculoStore((state) => state.error); const errorDetalle = useMantenimientoVehiculoStore((state) => state.errorDetalle); const cargar = useMantenimientoVehiculoStore((state) => state.cargar); const crear = useMantenimientoVehiculoStore((state) => state.crear); const actualizar = useMantenimientoVehiculoStore((state) => state.actualizar); const eliminar = useMantenimientoVehiculoStore((state) => state.eliminar); const limpiarError = useMantenimientoVehiculoStore((state) => state.limpiarError);
  const [products, setProducts] = useState<ProductoVehiculo[]>([]); const [search, setSearch] = useState(""); const [activeSearch, setActiveSearch] = useState(""); const [modelId, setModelId] = useState(0); const [year, setYear] = useState(""); const [page, setPage] = useState(1); const [editing, setEditing] = useState<MantenimientoVehiculo | null>(null); const [formOpen, setFormOpen] = useState(false); const [deleteTarget, setDeleteTarget] = useState<MantenimientoVehiculo | null>(null); const [form, setForm] = useState<MantenimientoInput>({ codMod: modelos[0]?.id ?? 0, anoVeh: new Date().getFullYear(), anoFin: new Date().getFullYear(), codPro: 0, canPro: 1, codDep: categoria === "aceite" ? 1 : categoria === "filtro-aceite" ? 2 : 3 });
  useEffect(() => { void getProductosMantenimiento(categoria).then(setProducts).catch(() => setProducts([])); }, [categoria]);
  useEffect(() => { void cargar(categoria, activeSearch, page, PAGE_SIZE, modelId || undefined, year ? Number(year) : undefined); }, [activeSearch, cargar, categoria, modelId, page, year]);
  const codigo = codigoMantenimiento[categoria];
  const title = categoria === "aceite" ? "Aceites compatibles" : categoria === "filtro-aceite" ? "Filtros de aceite compatibles" : "Filtros compatibles";
  const setField = <K extends keyof MantenimientoInput>(key: K, value: MantenimientoInput[K]) => setForm((current) => ({ ...current, [key]: value }));
  const closeForm = () => { if (!saving) { setEditing(null); setFormOpen(false); limpiarError(); } };
  const openCreate = () => { limpiarError(); setEditing(null); setForm({ codMod: modelos[0]?.id ?? 0, anoVeh: new Date().getFullYear(), anoFin: new Date().getFullYear(), codPro: products[0]?.codPro ?? 0, canPro: 1, codDep: products[0]?.codDep ?? (categoria === "aceite" ? 1 : categoria === "filtro-aceite" ? 2 : 3) }); setFormOpen(true); };
  const openEdit = (item: MantenimientoVehiculo) => { limpiarError(); setEditing(item); setForm({ codMod: item.codMod, anoVeh: item.anoVeh, anoFin: item.anoFin, codPro: item.codPro, canPro: item.canPro, codDep: item.codDep }); setFormOpen(true); };
  const submitSearch = (event: FormEvent) => { event.preventDefault(); setActiveSearch(search.trim()); setPage(1); };
  const submit = async (event: FormEvent) => { event.preventDefault(); const success = editing ? await actualizar(categoria, { codMod: editing.codMod, anoVeh: editing.anoVeh, anoFin: editing.anoFin, codPro: editing.codPro, codDep: editing.codDep }, form) : await crear(categoria, form); if (success) { setEditing(null); setFormOpen(false); void cargar(categoria, activeSearch, page, PAGE_SIZE, modelId || undefined, year ? Number(year) : undefined); } };
  const confirmDelete = async () => { if (!deleteTarget) return; const key: MantenimientoKey = { codMod: deleteTarget.codMod, anoVeh: deleteTarget.anoVeh, anoFin: deleteTarget.anoFin, codPro: deleteTarget.codPro, codDep: deleteTarget.codDep }; if (await eliminar(categoria, key)) { setDeleteTarget(null); void cargar(categoria, activeSearch, page, PAGE_SIZE, modelId || undefined, year ? Number(year) : undefined); } };
  return <CatalogCard code={codigo} title={title} errorAviso={errorParaAviso(error, errorDetalle)} onRetry={() => void cargar(categoria, activeSearch, page, PAGE_SIZE, modelId || undefined, year ? Number(year) : undefined)} retrying={loading} count={totalItems} search={search} setSearch={setSearch} activeSearch={activeSearch} submitSearch={submitSearch} clearSearch={() => { setSearch(""); setActiveSearch(""); setPage(1); }} onNew={openCreate} error={error} extra={<><div className="w-52"><SearchableSelect label="Filtrar por modelo" value={modelId} options={[{ id: 0, label: "Todos los modelos" }, ...modelos]} placeholder="Todos los modelos" allowZero onChange={(value) => { setModelId(value); setPage(1); }} /></div><input type="number" min={1900} max={2100} placeholder="Año" aria-label="Filtrar por año" value={year} onChange={(event) => { setYear(event.target.value); setPage(1); }} className="h-10 w-24 rounded-xl border border-border bg-background px-3 text-sm" /></>}>
    {formOpen ? <MantenimientoForm title={title} form={form} setField={setField} modelos={modelos} products={products} saving={saving} editing={editing !== null} error={error} onSubmit={submit} onCancel={closeForm} /> : null}
    {loading ? <Loading /> : items.length === 0 ? <Empty text="No hay compatibilidades para estos filtros" /> : <ResponsiveTable cardsBelow="md" wrapperClassName="overflow-x-auto" className="w-full text-left text-[13px]"><thead className="border-b border-border bg-muted/50 text-xs uppercase tracking-wider text-muted-foreground"><tr><th className="px-4 py-3">Modelo</th><th className="px-4 py-3">Años</th><th className="px-4 py-3">Producto</th><th className="px-4 py-3">Departamento</th><th className="px-4 py-3">Cantidad</th><th className="px-4 py-3 text-right">Acciones</th></tr></thead><tbody className="divide-y divide-border">{items.map((item) => <tr key={`${item.codMod}-${item.anoVeh}-${item.anoFin}-${item.codPro}-${item.codDep}`} className="hover:bg-muted/30"><td className="px-4 py-3 font-medium text-foreground">{item.desMod || `Modelo ${item.codMod}`}</td><td className="px-4 py-3 text-muted-foreground">{item.anoVeh} – {item.anoFin}</td><td className="px-4 py-3 text-foreground">{item.desPro || `Producto ${item.codPro}`}</td><td className="px-4 py-3 text-muted-foreground">{item.desDep}</td><td className="px-4 py-3 text-muted-foreground">{item.canPro}</td><td className="px-4 py-3"><div className="flex justify-end gap-2"><Access code={codigo} capability="modify"><button type="button" onClick={() => openEdit(item)} className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg border border-border text-muted-foreground hover:text-primary" aria-label="Editar compatibilidad"><FiEdit2 /></button></Access><Access code={codigo} capability="cancel"><button type="button" onClick={() => { limpiarError(); setDeleteTarget(item); }} className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg border border-border text-muted-foreground hover:text-destructive" aria-label="Eliminar compatibilidad"><FiTrash2 /></button></Access></div></td></tr>)}</tbody></ResponsiveTable>}
    <Pagination page={page} totalPages={totalPages || 1} totalItems={totalItems} currentItems={items.length} cargando={loading} onPageChange={setPage} countLabel="compatibilidades" />
    {deleteTarget ? <ConfirmModal code={codigo} title="Eliminar compatibilidad" description={<>La compatibilidad entre <strong>{deleteTarget.desMod || `Modelo ${deleteTarget.codMod}`}</strong> y <strong>{deleteTarget.desPro || `Producto ${deleteTarget.codPro}`}</strong> será eliminada.</>} saving={saving} error={error} onCancel={() => { if (!saving) { setDeleteTarget(null); limpiarError(); } }} onConfirm={() => void confirmDelete()} /> : null}
  </CatalogCard>;
}

function MantenimientoForm({ title, form, setField, modelos, products, saving, editing, error, onSubmit, onCancel }: { title: string; form: MantenimientoInput; setField: <K extends keyof MantenimientoInput>(key: K, value: MantenimientoInput[K]) => void; modelos: Option[]; products: ProductoVehiculo[]; saving: boolean; editing: boolean; error: string | null; onSubmit: (event: FormEvent) => void; onCancel: () => void }) { const productOptions = products.map((item) => ({ id: item.codPro, label: item.desPro })); return <FormModal id="maintenance-form-title" eyebrow="Mantenimiento" title={editing ? "Editar compatibilidad" : "Nueva compatibilidad"} description={title} saving={saving} submitLabel={editing ? "Guardar cambios" : "Crear compatibilidad"} submitDisabled={products.length === 0} error={error} onSubmit={onSubmit} onCancel={onCancel} maxWidth="max-w-3xl"><div className="grid gap-4 sm:grid-cols-2"><Field label="Modelo"><SearchableSelect autoFocus label="Modelo" value={form.codMod} options={modelos} placeholder="Selecciona un modelo" onChange={(value) => setField("codMod", value)} /></Field><Field label="Producto"><SearchableSelect label="Producto" value={form.codPro} options={productOptions} placeholder="Selecciona un producto" onChange={(value) => { const product = products.find((item) => item.codPro === value); setField("codPro", value); if (product) setField("codDep", product.codDep); }} /></Field><Field label="Año inicial"><input required type="number" min={1900} max={2100} value={form.anoVeh} onChange={(event) => setField("anoVeh", Number(event.target.value))} /></Field><Field label="Año final"><input required type="number" min={1900} max={2100} value={form.anoFin} onChange={(event) => setField("anoFin", Number(event.target.value))} /></Field><Field label="Cantidad"><input required type="number" min={1} step="1" value={form.canPro} onChange={(event) => setField("canPro", Number(event.target.value))} /></Field></div></FormModal>; }

function CiclosTab() {
  const cards = useCardsLayout("md"); const items = useCicloCambioStore((state) => state.ciclos); const totalItems = useCicloCambioStore((state) => state.totalItems); const totalPages = useCicloCambioStore((state) => state.totalPages); const loading = useCicloCambioStore((state) => state.loading); const saving = useCicloCambioStore((state) => state.saving); const error = useCicloCambioStore((state) => state.error); const errorDetalle = useCicloCambioStore((state) => state.errorDetalle); const cargar = useCicloCambioStore((state) => state.cargar); const crear = useCicloCambioStore((state) => state.crear); const actualizar = useCicloCambioStore((state) => state.actualizar); const eliminar = useCicloCambioStore((state) => state.eliminar); const limpiarError = useCicloCambioStore((state) => state.limpiarError);
  const [search, setSearch] = useState(""); const [activeSearch, setActiveSearch] = useState(""); const [page, setPage] = useState(1); const [editing, setEditing] = useState<CicloCambio | null>(null); const [formOpen, setFormOpen] = useState(false); const [deleteTarget, setDeleteTarget] = useState<CicloCambio | null>(null); const [form, setForm] = useState({ desCam: "", kmsCam: 0, milCam: 0, tieCam: 0, nulo: 0 });
  useEffect(() => { void cargar(activeSearch, page, PAGE_SIZE); }, [activeSearch, cargar, page]);
  const closeForm = () => { if (!saving) { setEditing(null); setFormOpen(false); limpiarError(); } }; const submitSearch = (event: FormEvent) => { event.preventDefault(); setActiveSearch(search.trim()); setPage(1); }; const submit = async (event: FormEvent) => { event.preventDefault(); const success = editing ? await actualizar(editing.codCam, form) : await crear(form); if (success) { setEditing(null); setFormOpen(false); setForm({ desCam: "", kmsCam: 0, milCam: 0, tieCam: 0, nulo: 0 }); void cargar(activeSearch, page, PAGE_SIZE); } }; const confirmDelete = async () => { if (deleteTarget && await eliminar(deleteTarget.codCam)) { setDeleteTarget(null); void cargar(activeSearch, page, PAGE_SIZE); } };
  return <CatalogCard code={125} title="Ciclos de cambio" errorAviso={errorParaAviso(error, errorDetalle)} onRetry={() => void cargar(activeSearch, page, PAGE_SIZE)} retrying={loading} count={totalItems} search={search} setSearch={setSearch} activeSearch={activeSearch} submitSearch={submitSearch} clearSearch={() => { setSearch(""); setActiveSearch(""); setPage(1); }} onNew={() => { limpiarError(); setEditing(null); setFormOpen(true); setForm({ desCam: "", kmsCam: 0, milCam: 0, tieCam: 0, nulo: 0 }); }} error={error}>
    {formOpen ? <FormModal id="cycle-form-title" eyebrow="Mantenimiento" title={editing ? "Editar ciclo" : "Nuevo ciclo de cambio"} description="Define el intervalo por kilometraje, millas o tiempo." saving={saving} submitLabel={editing ? "Guardar cambios" : "Crear ciclo"} error={error} onSubmit={submit} onCancel={closeForm} maxWidth="max-w-3xl"><div className="grid gap-4 sm:grid-cols-2"><Field label="Descripción"><input autoFocus required maxLength={140} value={form.desCam} onChange={(event) => setForm({ ...form, desCam: event.target.value })} placeholder="Ej. 8,000 km o 5 meses" /></Field><Field label="Kilómetros"><input required type="number" min={0} value={form.kmsCam} onChange={(event) => setForm({ ...form, kmsCam: Number(event.target.value) })} /></Field><Field label="Millas"><input required type="number" min={0} value={form.milCam} onChange={(event) => setForm({ ...form, milCam: Number(event.target.value) })} /></Field><Field label="Meses"><input required type="number" min={0} value={form.tieCam} onChange={(event) => setForm({ ...form, tieCam: Number(event.target.value) })} /></Field>{editing ? <Field label="Estado"><select value={form.nulo} onChange={(event) => setForm({ ...form, nulo: Number(event.target.value) })}><option value={0}>Activo</option><option value={1}>Inactivo</option></select></Field> : null}</div></FormModal> : null}
    {loading ? <Loading /> : items.length === 0 ? <Empty text="No hay ciclos registrados" /> : <ResponsiveTable cardsBelow="md" wrapperClassName="overflow-x-auto" className="w-full text-left text-[13px]"><thead className="border-b border-border bg-muted/50 text-xs uppercase tracking-wider text-muted-foreground"><tr><th className="px-4 py-3">Código</th><th className="px-4 py-3">Descripción</th><th className="px-4 py-3">Kilómetros</th><th className="px-4 py-3">Millas</th><th className="px-4 py-3">Meses</th><th className="px-4 py-3 text-right">Acciones</th></tr></thead><tbody className="divide-y divide-border">{items.map((item) => <tr key={item.codCam} className="hover:bg-muted/30"><td data-card="hide" className="px-4 py-3 font-mono text-xs text-muted-foreground">{item.codCam}</td><td data-card="title" className="px-4 py-3 font-medium text-foreground">{cards ? <span className="mr-1.5 font-mono text-xs font-normal text-muted-foreground">{item.codCam}</span> : null}{item.desCam}</td><td className="px-4 py-3 text-muted-foreground">{item.kmsCam.toLocaleString()}</td><td className="px-4 py-3 text-muted-foreground">{item.milCam.toLocaleString()}</td><td className="px-4 py-3 text-muted-foreground">{item.tieCam}</td><td className="px-4 py-3"><div className="flex justify-end gap-2"><Access code={125} capability="modify"><button type="button" onClick={() => { limpiarError(); setEditing(item); setFormOpen(true); setForm({ desCam: item.desCam, kmsCam: item.kmsCam, milCam: item.milCam, tieCam: item.tieCam, nulo: item.nulo }); }} className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg border border-border text-muted-foreground hover:text-primary" aria-label="Editar ciclo"><FiEdit2 /></button></Access><Access code={125} capability="cancel"><button type="button" onClick={() => { limpiarError(); setDeleteTarget(item); }} className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg border border-border text-muted-foreground hover:text-destructive" aria-label="Eliminar ciclo"><FiTrash2 /></button></Access></div></td></tr>)}</tbody></ResponsiveTable>}
    <Pagination page={page} totalPages={totalPages || 1} totalItems={totalItems} currentItems={items.length} cargando={loading} onPageChange={setPage} countLabel="ciclos" />
    {deleteTarget ? <ConfirmModal code={125} title="Eliminar ciclo" description={<>El ciclo <strong>{deleteTarget.desCam}</strong> se marcará como inactivo.</>} saving={saving} error={error} onCancel={() => { if (!saving) { setDeleteTarget(null); limpiarError(); } }} onConfirm={() => void confirmDelete()} /> : null}
  </CatalogCard>;
}

function focusNextField(origin: HTMLElement) {
  const form = origin.closest("form");
  if (!form) return;
  const fields = Array.from(form.querySelectorAll<HTMLElement>("input, textarea, select, .ss-main")).filter((element) => {
    if (element.closest(".ss-content") || element.getAttribute("aria-hidden") === "true" || element.tabIndex < 0) return false;
    if (element instanceof HTMLInputElement || element instanceof HTMLSelectElement || element instanceof HTMLTextAreaElement) return !element.disabled && element.type !== "hidden";
    return element.getAttribute("aria-disabled") !== "true";
  });
  const currentIndex = fields.indexOf(origin);
  fields[currentIndex + 1]?.focus();
}

function SearchableSelect({ label, value, options, placeholder, allowZero = false, autoFocus = false, searchOptions, onChange }: { label: string; value: number; options: Option[]; placeholder: string; allowZero?: boolean; autoFocus?: boolean; searchOptions?: (search: string) => Promise<Option[]>; onChange: (value: number) => void }) {
  const wrapperRef = useRef<HTMLDivElement>(null);
  const selectedWithEnter = useRef(false);
  const data = [
    ...(allowZero ? [] : [{ text: placeholder, value: "", placeholder: true }]),
    ...options.map((item) => ({ text: item.label, value: String(item.id) })),
  ];

  useEffect(() => {
    if (!autoFocus) return;
    const timeout = window.setTimeout(() => wrapperRef.current?.querySelector<HTMLElement>(".ss-main")?.focus(), 0);
    return () => window.clearTimeout(timeout);
  }, [autoFocus]);

  useEffect(() => {
    const markKeyboardSelection = (event: globalThis.KeyboardEvent) => {
      if (event.key !== "Enter" || !(document.activeElement instanceof HTMLElement)) return;
      const activeContent = document.activeElement.closest(".ss-content");
      const activeListId = activeContent?.querySelector<HTMLElement>("[role='listbox']")?.id;
      const ownListId = wrapperRef.current?.querySelector<HTMLElement>(".ss-main")?.getAttribute("aria-controls");
      selectedWithEnter.current = Boolean(activeListId && activeListId === ownListId);
    };
    document.addEventListener("keydown", markKeyboardSelection, true);
    return () => document.removeEventListener("keydown", markKeyboardSelection, true);
  }, []);

  return <div ref={wrapperRef} className="vehicle-search-select"><SlimSelect data={data} value={allowZero || value > 0 ? String(value) : ""} settings={{ ariaLabel: label, searchPlaceholder: `Buscar ${label.toLocaleLowerCase()}...`, searchText: "No hay resultados", searchingText: "Buscando...", resultsText: "{count} resultados disponibles", placeholderText: placeholder, searchHighlight: true, modal: "mobile", modalTitle: label }} events={searchOptions ? { search: async (search) => (await searchOptions(search)).map((item) => ({ text: item.label, value: String(item.id) })) } : undefined} onChange={(nextValue) => { const normalizedValue = Array.isArray(nextValue) ? nextValue[0] : nextValue; onChange(Number(normalizedValue)); if (selectedWithEnter.current) { selectedWithEnter.current = false; const main = wrapperRef.current?.querySelector<HTMLElement>(".ss-main"); if (main) window.setTimeout(() => focusNextField(main), 0); } }} /></div>;
}

function FormModal({ id, eyebrow, title, description, saving, submitLabel, submitDisabled = false, error, onSubmit, onCancel, maxWidth = "max-w-lg", children }: { id: string; eyebrow: string; title: string; description: string; saving: boolean; submitLabel: string; submitDisabled?: boolean; error: string | null; onSubmit: (event: FormEvent) => void; onCancel: () => void; maxWidth?: string; children: ReactNode }) {
  const closeFromBackdrop = (event: MouseEvent<HTMLDivElement>) => { if (event.target === event.currentTarget && !saving) onCancel(); };
  const moveOnEnter = (event: KeyboardEvent<HTMLFormElement>) => { if (event.key !== "Enter" || event.shiftKey || event.ctrlKey || event.altKey || event.metaKey) return; const target = event.target as HTMLElement; if (target instanceof HTMLTextAreaElement || target instanceof HTMLButtonElement || target.classList.contains("ss-main") || target.closest(".ss-content")) return; event.preventDefault(); focusNextField(target); };
  return <div className="fixed inset-0 z-50 grid place-items-center overflow-y-auto bg-slate-950/45 p-4 backdrop-blur-[2px]" onMouseDown={closeFromBackdrop}><form onSubmit={onSubmit} onKeyDown={moveOnEnter} className={`my-auto w-full ${maxWidth} overflow-hidden rounded-2xl border border-border bg-card shadow-2xl`} role="dialog" aria-modal="true" aria-labelledby={id}><div className="flex items-start justify-between gap-4 border-b border-border px-5 py-4 sm:px-6"><div><p className="text-xs font-semibold uppercase tracking-wider text-primary">{eyebrow}</p><h2 id={id} className="mt-1 text-xl font-bold text-foreground">{title}</h2><p className="mt-1 text-sm text-muted-foreground">{description}</p></div><button type="button" onClick={onCancel} disabled={saving} className="grid size-9 shrink-0 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg text-muted-foreground transition hover:bg-muted disabled:opacity-50" aria-label="Cerrar formulario"><FiX aria-hidden="true" /></button></div><div className="max-h-[65vh] overflow-y-auto px-5 py-5 sm:px-6">{children}{error ? <p className="mt-4 rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}</div><div className="flex justify-end gap-3 border-t border-border bg-muted/30 px-5 py-4 sm:px-6"><button type="button" onClick={onCancel} disabled={saving} className="rounded-xl border border-border bg-card px-4 py-2.5 text-sm font-medium text-foreground transition hover:bg-muted disabled:opacity-50">Cancelar</button><button type="submit" disabled={saving || submitDisabled} className="rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground transition hover:opacity-90 disabled:opacity-60">{saving ? "Guardando..." : submitLabel}</button></div></form></div>;
}

function ConfirmModal({ code, title, description, saving, error, onCancel, onConfirm }: { code: number; title: string; description: ReactNode; saving: boolean; error: string | null; onCancel: () => void; onConfirm: () => void }) {
  const closeFromBackdrop = (event: MouseEvent<HTMLDivElement>) => { if (event.target === event.currentTarget && !saving) onCancel(); };
  return <div className="fixed inset-0 z-50 grid place-items-center bg-slate-950/45 p-4 backdrop-blur-[2px]" onMouseDown={closeFromBackdrop}><div className="w-full max-w-md rounded-2xl border border-border bg-card p-6 shadow-2xl" role="alertdialog" aria-modal="true" aria-labelledby="vehicle-delete-title"><div className="grid size-11 place-items-center rounded-xl bg-red-50 text-destructive"><FiTrash2 className="size-5" aria-hidden="true" /></div><h2 id="vehicle-delete-title" className="mt-4 text-xl font-bold text-foreground">{title}</h2><p className="mt-2 text-sm leading-6 text-muted-foreground">{description}</p>{error ? <p className="mt-4 rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}<div className="mt-6 flex justify-end gap-3"><button type="button" onClick={onCancel} disabled={saving} className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium text-foreground hover:bg-muted disabled:opacity-50">Cancelar</button><Access code={code} capability="cancel"><button type="button" onClick={onConfirm} disabled={saving} className="inline-flex items-center gap-2 rounded-xl bg-destructive px-4 py-2.5 text-sm font-semibold text-white disabled:opacity-60"><FiTrash2 aria-hidden="true" />{saving ? "Eliminando..." : "Eliminar"}</button></Access></div></div></div>;
}

function CatalogCard({ code, title, count, search, setSearch, activeSearch, submitSearch, clearSearch, onNew, error, errorAviso, onRetry, retrying = false, extra, children }: { code: number; title: string; count: number; search: string; setSearch: (value: string) => void; activeSearch: string; submitSearch: (event: FormEvent) => void; clearSearch: () => void; onNew: () => void; error: string | null; errorAviso?: unknown; onRetry?: () => void; retrying?: boolean; extra?: ReactNode; children: ReactNode }) { return <div className="overflow-hidden rounded-2xl border border-border bg-card shadow-sm"><div className="flex flex-col gap-3 border-b border-border p-4 lg:flex-row lg:items-center lg:justify-between"><div className="flex items-center gap-3"><div className="grid size-10 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-xl bg-primary/[.08] text-primary"><FiTruck /></div><div><h2 className="font-semibold text-foreground">{title}</h2><p className="text-xs text-muted-foreground"><span className="font-semibold text-foreground">{count}</span> {activeSearch ? "resultados" : "registros activos"}</p></div></div><div className="flex flex-wrap items-center gap-2"><form className="flex min-w-0 items-center gap-2" onSubmit={submitSearch} role="search"><label className="relative min-w-0"><span className="sr-only">Buscar</span><FiSearch className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" /><input value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Buscar" className="h-10 w-full min-w-36 rounded-xl border border-border bg-background pl-9 pr-3 text-sm outline-none focus:border-primary focus:ring-2 focus:ring-primary/15 sm:w-48" /></label>{search || activeSearch ? <button type="button" onClick={clearSearch} className="grid size-10 shrink-0 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-xl border border-border text-muted-foreground hover:bg-muted" aria-label="Limpiar búsqueda"><FiX /></button> : null}<button type="submit" className="grid size-10 shrink-0 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-xl bg-primary text-primary-foreground hover:opacity-90" aria-label="Buscar"><FiSearch /></button></form>{extra}<Access code={code} capability="create"><button type="button" onClick={onNew} className="inline-flex h-10 items-center gap-2 rounded-xl bg-primary px-3 text-sm font-semibold text-primary-foreground hover:opacity-90 pointer-coarse:h-11"><FiPlus /> Nuevo</button></Access></div></div>{error ? <ErrorNotice className="m-4" error={errorAviso ?? error} onRetry={onRetry} retrying={retrying} /> : null}{children}</div>; }
function Field({ label, children }: { label: string; children: ReactNode }) { return <label className="block [&_input]:h-11 [&_input]:w-full [&_input]:rounded-xl [&_input]:border [&_input]:border-border [&_input]:bg-background [&_input]:px-3 [&_input]:text-sm [&_input]:outline-none [&_input]:transition [&_input]:focus:border-primary [&_input]:focus:ring-2 [&_input]:focus:ring-primary/15 [&_select]:h-11 [&_select]:w-full [&_select]:rounded-xl [&_select]:border [&_select]:border-border [&_select]:bg-background [&_select]:px-3 [&_select]:text-sm [&_select]:outline-none [&_select]:transition [&_select]:focus:border-primary [&_select]:focus:ring-2 [&_select]:focus:ring-primary/15"><span className="mb-2 block text-sm font-medium text-foreground">{label}</span>{children}</label>; }
function Loading() { return <ListSkeleton rows={5} label="Cargando información..." />; }
function Empty({ text }: { text: string }) { return <div className="flex min-h-52 items-center justify-center px-6 text-center text-sm text-muted-foreground"><div><FiFilter className="mx-auto mb-3 size-6 text-primary/50" /><p>{text}</p></div></div>; }
function emptyVehicle(codMar = 0, codMod = 0, codCol = 0, codCli = 0): VehiculoInput { return { plaVeh: "", codMar, codMod, codCol, anoVeh: new Date().getFullYear(), codCli, nulo: 0, desVeh: "", kmsCam: DEFAULT_CHANGE_CODE, tieCam: DEFAULT_CHANGE_CODE, tipCam: null, alerta: null }; }
