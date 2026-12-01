import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useState, type FormEvent, type ReactNode } from "react";
import {
  FiCreditCard,
  FiEdit2,
  FiMail,
  FiMapPin,
  FiPhone,
  FiPlus,
  FiSearch,
  FiTrash2,
  FiUser,
  FiX,
} from "react-icons/fi";
import type { SuplidorInput } from "@/api/Suplidores";
import { PageHeader } from "@/components/ui/PageHeader";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { useCardsLayout } from "@/components/ui/useCardsLayout";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";
import { errorParaAviso } from "@/store/errorCarga";
import Pagination from "@/Views/clientes/Pagination";
import { useSuplidorStore } from "@/store/useSuplidorStore";
import type { CatalogoSuplidor, CatalogosSuplidor, Suplidor } from "@/Types/suplidor";

const PAGE_SIZE = 12;

export default function SuplidoresView() {
  const suplidores = useSuplidorStore((state) => state.suplidores);
  const catalogos = useSuplidorStore((state) => state.catalogos);
  const totalItems = useSuplidorStore((state) => state.totalItems);
  const totalPages = useSuplidorStore((state) => state.totalPages);
  const loading = useSuplidorStore((state) => state.loading);
  const saving = useSuplidorStore((state) => state.saving);
  const error = useSuplidorStore((state) => state.error);
  const errorDetalle = useSuplidorStore((state) => state.errorDetalle);
  const cards = useCardsLayout("lg");
  const cargar = useSuplidorStore((state) => state.cargar);
  const cargarCatalogos = useSuplidorStore((state) => state.cargarCatalogos);
  const crear = useSuplidorStore((state) => state.crear);
  const actualizar = useSuplidorStore((state) => state.actualizar);
  const eliminar = useSuplidorStore((state) => state.eliminar);
  const limpiarError = useSuplidorStore((state) => state.limpiarError);

  const [search, setSearch] = useState("");
  const [activeSearch, setActiveSearch] = useState("");
  const [includeInactive, setIncludeInactive] = useState(false);
  const [page, setPage] = useState(1);
  const [editing, setEditing] = useState<Suplidor | null>(null);
  const [formOpen, setFormOpen] = useState(false);
  const [deleteTarget, setDeleteTarget] = useState<Suplidor | null>(null);
  const [form, setForm] = useState<SuplidorInput>(() => emptyForm(null));

  useEffect(() => {
    void cargar(activeSearch, includeInactive, page, PAGE_SIZE);
  }, [activeSearch, cargar, includeInactive, page]);

  useEffect(() => {
    void cargarCatalogos();
  }, [cargarCatalogos]);

  const refresh = () => void cargar(activeSearch, includeInactive, page, PAGE_SIZE);
  const closeForm = () => {
    if (!saving) {
      setFormOpen(false);
      setEditing(null);
      limpiarError();
    }
  };

  const openCreate = () => {
    limpiarError();
    setEditing(null);
    setForm(emptyForm(catalogos));
    setFormOpen(true);
  };

  const openEdit = (supplier: Suplidor) => {
    limpiarError();
    setEditing(supplier);
    setForm(toInput(supplier));
    setFormOpen(true);
  };

  const submitSearch = (event: FormEvent) => {
    event.preventDefault();
    setActiveSearch(search.trim());
    setPage(1);
  };

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    const success = editing ? await actualizar(editing.codSup, form) : await crear(form);
    if (success) {
      setFormOpen(false);
      setEditing(null);
      refresh();
    }
  };

  const confirmDelete = async () => {
    if (deleteTarget && await eliminar(deleteTarget.codSup)) {
      setDeleteTarget(null);
      refresh();
    }
  };

  return (
    <section className="h-full min-h-0 space-y-4 overflow-y-auto pb-4 pr-1 [&_button:not(:disabled)]:cursor-pointer" aria-labelledby="suplidores-title">
      <PageHeader
        id="suplidores-title"
        context="Financiero · Cuentas por pagar"
        title="Suplidores"
        description="Administra los datos comerciales, fiscales y contables de cada suplidor."
        action={(
          <Access capability="create"><button type="button" onClick={openCreate} disabled={!catalogos} className="inline-flex h-10 items-center justify-center gap-2 rounded-xl bg-primary px-4 text-sm font-semibold text-primary-foreground shadow-sm transition hover:opacity-90 disabled:opacity-50 pointer-coarse:h-11">
            <FiPlus aria-hidden="true" /> Nuevo suplidor
          </button></Access>
        )}
      />

      <div className="overflow-hidden rounded-2xl border border-border bg-card shadow-sm">
        <div className="flex flex-col gap-3 border-b border-border p-4 lg:flex-row lg:items-center lg:justify-between">
          <div className="flex items-center gap-3">
            <div className="grid size-10 place-items-center rounded-xl bg-primary/[.08] text-primary"><FiCreditCard /></div>
            <div>
              <h2 className="font-semibold text-foreground">Directorio de suplidores</h2>
              <p className="text-xs text-muted-foreground"><strong className="font-semibold text-foreground">{totalItems}</strong> registros encontrados</p>
            </div>
          </div>

          <div className="flex flex-col gap-2 sm:flex-row sm:items-center">
            <label className="inline-flex h-10 cursor-pointer items-center gap-2 rounded-xl border border-border bg-background px-3 text-sm text-muted-foreground pointer-coarse:h-11 active:bg-muted">
              <input
                type="checkbox"
                checked={includeInactive}
                onChange={(event) => { setIncludeInactive(event.target.checked); setPage(1); }}
                className="size-4 accent-primary"
              />
              Incluir inactivos
            </label>
            <form className="flex min-w-0 items-center gap-2" onSubmit={submitSearch} role="search">
              <label className="relative min-w-0 flex-1">
                <span className="sr-only">Buscar suplidores</span>
                <FiSearch className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
                <input value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Nombre, RNC o teléfono" className="h-10 w-full min-w-0 rounded-xl border border-border bg-background pl-9 pr-3 text-sm outline-none transition focus:border-primary focus:ring-2 focus:ring-primary/15 sm:w-72" />
              </label>
              {search || activeSearch ? (
                <button type="button" onClick={() => { setSearch(""); setActiveSearch(""); setPage(1); }} className="grid size-10 shrink-0 place-items-center rounded-xl border border-border text-muted-foreground hover:bg-muted active:bg-muted pointer-coarse:size-11" aria-label="Limpiar búsqueda"><FiX /></button>
              ) : null}
              <button type="submit" className="grid size-10 shrink-0 place-items-center rounded-xl bg-primary text-primary-foreground hover:opacity-90 pointer-coarse:size-11" aria-label="Buscar"><FiSearch /></button>
            </form>
          </div>
        </div>

        {error && !formOpen && !deleteTarget ? <ErrorNotice className="m-4" error={errorParaAviso(error, errorDetalle)} onRetry={refresh} retrying={loading} /> : null}
        {loading ? <Loading /> : suplidores.length === 0 ? <Empty onCreate={openCreate} /> : (
          <ResponsiveTable cardsBelow="lg" wrapperClassName="overflow-x-auto" className="w-full text-left text-[13px]">
              <thead className="border-b border-border bg-muted/50 text-xs uppercase tracking-wider text-muted-foreground">
                <tr>
                  <th className="px-4 py-3">Código</th>
                  <th className="px-4 py-3">Suplidor</th>
                  <th className="px-4 py-3">RNC / Cédula</th>
                  <th className="px-4 py-3">Clasificación</th>
                  <th className="px-4 py-3">Ciudad</th>
                  <th className="px-4 py-3 text-right">Balance</th>
                  <th className="px-4 py-3">Estado</th>
                  <th className="px-4 py-3 text-right">Acciones</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {suplidores.map((supplier) => (
                  <tr key={supplier.codSup} className="hover:bg-muted/30">
                    <td data-card="hide" className="px-4 py-3 font-mono text-xs text-muted-foreground">{supplier.codSup}</td>
                    <td data-card="title" className="min-w-64 px-4 py-3">
                      <p className="font-semibold text-foreground">{cards ? <span className="mr-1.5 font-mono text-xs font-normal text-muted-foreground">{supplier.codSup}</span> : null}{supplier.nomSup.trim()}</p>
                      <p className="mt-0.5 flex items-center gap-1.5 text-xs text-muted-foreground"><FiPhone className="shrink-0" />{supplier.telSup.trim() || supplier.celSup.trim() || "Sin teléfono"}</p>
                    </td>
                    <td className="whitespace-nowrap px-4 py-3 text-muted-foreground">{supplier.rncSup.trim() || "—"}</td>
                    <td className="px-4 py-3 text-muted-foreground">{supplier.desTip.trim() || "—"}</td>
                    <td className="px-4 py-3 text-muted-foreground">{supplier.desCiu.trim() || "—"}</td>
                    <td className="whitespace-nowrap px-4 py-3 text-right font-semibold text-foreground">{money(supplier.balSup)}</td>
                    <td className="px-4 py-3"><StatusBadge inactive={supplier.nulo !== 0} /></td>
                    <td className="px-4 py-3">
                      <div className="flex justify-end gap-2">
                        <Access capability="modify"><button type="button" onClick={() => openEdit(supplier)} className="grid size-9 place-items-center rounded-lg border border-border text-muted-foreground transition hover:border-primary/40 hover:text-primary active:bg-primary/10 pointer-coarse:size-11" aria-label={`Editar ${supplier.nomSup.trim()}`}><FiEdit2 /></button></Access>
                        {supplier.nulo === 0 ? <Access capability="cancel"><button type="button" onClick={() => { limpiarError(); setDeleteTarget(supplier); }} className="grid size-9 place-items-center rounded-lg border border-border text-muted-foreground transition hover:border-destructive/40 hover:text-destructive active:bg-red-50 pointer-coarse:size-11" aria-label={`Desactivar ${supplier.nomSup.trim()}`}><FiTrash2 /></button></Access> : null}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
          </ResponsiveTable>
        )}

        <Pagination page={page} totalPages={totalPages || 1} totalItems={totalItems} currentItems={suplidores.length} cargando={loading} onPageChange={setPage} countLabel="suplidores" />
      </div>

      {formOpen && catalogos ? (
        <SupplierForm supplier={editing} form={form} setForm={setForm} catalogos={catalogos} saving={saving} error={error} onSubmit={submit} onCancel={closeForm} />
      ) : null}
      {deleteTarget ? (
        <ConfirmModal supplier={deleteTarget} saving={saving} error={error} onCancel={() => { if (!saving) { setDeleteTarget(null); limpiarError(); } }} onConfirm={() => void confirmDelete()} />
      ) : null}
    </section>
  );
}

function SupplierForm({ supplier, form, setForm, catalogos, saving, error, onSubmit, onCancel }: {
  supplier: Suplidor | null;
  form: SuplidorInput;
  setForm: (form: SuplidorInput) => void;
  catalogos: CatalogosSuplidor;
  saving: boolean;
  error: string | null;
  onSubmit: (event: FormEvent) => void;
  onCancel: () => void;
}) {
  const setField = <K extends keyof SuplidorInput>(key: K, value: SuplidorInput[K]) => setForm({ ...form, [key]: value });
  const closeFromBackdrop = (event: React.MouseEvent<HTMLDivElement>) => { if (event.target === event.currentTarget && !saving) onCancel(); };

  return (
    <div className="fixed inset-0 z-50 grid place-items-center overflow-y-auto bg-slate-950/50 p-3 backdrop-blur-[2px] sm:p-5" onMouseDown={closeFromBackdrop}>
      <form onSubmit={onSubmit} className="my-auto w-full max-w-6xl overflow-hidden rounded-2xl border border-border bg-card shadow-2xl" role="dialog" aria-modal="true" aria-labelledby="supplier-form-title">
        <div className="flex items-start justify-between gap-4 border-b border-border px-5 py-4 sm:px-7">
          <div>
            <p className="text-xs font-semibold uppercase tracking-[0.16em] text-primary">Cuentas por pagar · Maestro</p>
            <h2 id="supplier-form-title" className="mt-1 text-2xl font-bold tracking-[-0.03em] text-foreground">{supplier ? "Editar suplidor" : "Nuevo suplidor"}</h2>
            <p className="mt-1 text-sm text-muted-foreground">Datos comerciales, fiscales y cuentas predeterminadas para las operaciones de compra.</p>
          </div>
          <button type="button" onClick={onCancel} disabled={saving} className="grid size-9 shrink-0 place-items-center rounded-lg text-muted-foreground transition hover:bg-muted disabled:opacity-50" aria-label="Cerrar formulario"><FiX /></button>
        </div>

        {supplier ? (
          <div className="grid grid-cols-3 border-b border-border bg-muted/30 px-5 py-3 text-xs sm:px-7">
            <Summary label="Código" value={String(supplier.codSup)} />
            <Summary label="Balance actual" value={money(supplier.balSup)} />
            <Summary label="Registrado" value={new Date(supplier.fecIng).toLocaleDateString("es-DO")} />
          </div>
        ) : null}

        <div className="max-h-[68vh] space-y-7 overflow-y-auto px-5 py-6 sm:px-7">
          <FormSection icon={<FiUser />} title="Identidad comercial" description="Información que identifica y clasifica al suplidor.">
            <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-3">
              <Field label="Nombre o razón social" className="lg:col-span-2"><input autoFocus required maxLength={100} value={form.nomSup} onChange={(event) => setField("nomSup", event.target.value)} placeholder="Nombre legal del suplidor" /></Field>
              <Field label="RNC o cédula"><input maxLength={15} value={form.rncSup} onChange={(event) => setField("rncSup", event.target.value)} placeholder="000-00000-0" /></Field>
              <Field label="Tipo de suplidor"><CatalogSelect required value={form.codTip} options={catalogos.tipos} onChange={(value) => setField("codTip", value)} /></Field>
              <Field label="Concepto predeterminado"><CatalogSelect required value={form.codCon} options={catalogos.conceptos} onChange={(value) => setField("codCon", value)} /></Field>
              <Field label="Ciudad"><CatalogSelect required value={form.codCiu} options={catalogos.ciudades} onChange={(value) => setField("codCiu", value)} /></Field>
              <Field label="Representante"><input maxLength={100} value={form.repSup} onChange={(event) => setField("repSup", event.target.value)} /></Field>
              <Field label="Referencia"><input maxLength={40} value={form.refSup ?? ""} onChange={(event) => setField("refSup", event.target.value || null)} /></Field>
              {supplier ? <Field label="Estado"><select value={form.nulo} onChange={(event) => setField("nulo", Number(event.target.value))}><option value={0}>Activo</option><option value={1}>Inactivo</option></select></Field> : null}
            </div>
          </FormSection>

          <FormSection icon={<FiMapPin />} title="Contacto" description="Canales para compras, facturación y seguimiento.">
            <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-4">
              <Field label="Dirección" className="md:col-span-2 lg:col-span-4"><textarea maxLength={100} rows={2} value={form.dirSup} onChange={(event) => setField("dirSup", event.target.value)} /></Field>
              <Field label="Teléfono"><input maxLength={15} value={form.telSup} onChange={(event) => setField("telSup", event.target.value)} /></Field>
              <Field label="Celular"><input maxLength={15} value={form.celSup} onChange={(event) => setField("celSup", event.target.value)} /></Field>
              <Field label="Fax"><input maxLength={15} value={form.faxSup} onChange={(event) => setField("faxSup", event.target.value)} /></Field>
              <Field label="Correo electrónico"><input type="email" maxLength={100} value={form.emaSup} onChange={(event) => setField("emaSup", event.target.value)} placeholder="compras@empresa.com" /></Field>
            </div>
          </FormSection>

          <FormSection icon={<FiCreditCard />} title="Configuración fiscal y contable" description="Valores predeterminados usados al registrar documentos de cuentas por pagar.">
            <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-3">
              <Field label="Clasificación del gasto"><CatalogSelect required value={form.codGas} options={catalogos.gastos} onChange={(value) => setField("codGas", value)} /></Field>
              <Field label="Cuenta por pagar"><AccountSelect required value={form.cueCon} accounts={catalogos.cuentas} onChange={(value) => setField("cueCon", value)} /></Field>
              <Field label="Cuenta de gasto"><AccountSelect required value={form.cueGas} accounts={catalogos.cuentas} onChange={(value) => setField("cueGas", value)} /></Field>
              <Field label="Código tratamiento ITBIS"><input type="number" min={0} value={form.noItbi} onChange={(event) => setField("noItbi", Number(event.target.value))} /></Field>
              <Field label="Código retención ISR"><input type="number" min={0} value={form.retIsr ?? ""} onChange={(event) => setField("retIsr", nullableNumber(event.target.value))} /></Field>
              <Field label="Código retención ITBIS"><input type="number" min={0} value={form.retItbis ?? ""} onChange={(event) => setField("retItbis", nullableNumber(event.target.value))} /></Field>
              <Field label="Tipo de retención"><select value={form.codTipRet ?? 0} onChange={(event) => setField("codTipRet", Number(event.target.value) || null)}><option value={0}>Sin tipo de retención</option>{catalogos.tiposRetencion.map((item) => <option key={item.codigo} value={item.codigo}>{item.descripcion}</option>)}</select></Field>
              <Field label="Código suplidor de tarjeta"><input type="number" min={0} value={form.supTar ?? ""} onChange={(event) => setField("supTar", nullableNumber(event.target.value))} /></Field>
            </div>
          </FormSection>

          <FormSection icon={<FiMail />} title="Observaciones" description="Notas internas relevantes para el equipo de cuentas por pagar.">
            <Field label="Observaciones"><textarea maxLength={1500} rows={4} value={form.obsSup ?? ""} onChange={(event) => setField("obsSup", event.target.value || null)} placeholder="Condiciones, contactos alternos o instrucciones especiales" /><span className="mt-1.5 block text-right text-xs text-muted-foreground">{form.obsSup?.length ?? 0}/1500</span></Field>
          </FormSection>

          {error ? <p className="rounded-xl border border-red-100 bg-red-50 px-4 py-3 text-sm text-destructive" role="alert">{error}</p> : null}
        </div>

        <div className="flex justify-end gap-3 border-t border-border bg-muted/30 px-5 py-4 sm:px-7">
          <button type="button" onClick={onCancel} disabled={saving} className="rounded-xl border border-border bg-card px-4 py-2.5 text-sm font-medium text-foreground transition hover:bg-muted disabled:opacity-50">Cancelar</button>
          <Access capability="modify"><button type="submit" disabled={saving} className="rounded-xl bg-primary px-5 py-2.5 text-sm font-semibold text-primary-foreground transition hover:opacity-90 disabled:opacity-60">{saving ? "Guardando..." : supplier ? "Guardar cambios" : "Crear suplidor"}</button></Access>
        </div>
      </form>
    </div>
  );
}

function FormSection({ icon, title, description, children }: { icon: ReactNode; title: string; description: string; children: ReactNode }) {
  return <section><div className="mb-4 flex items-start gap-3"><div className="grid size-9 shrink-0 place-items-center rounded-xl bg-primary/[.08] text-primary">{icon}</div><div><h3 className="font-semibold text-foreground">{title}</h3><p className="text-xs leading-5 text-muted-foreground">{description}</p></div></div>{children}</section>;
}

function Field({ label, className = "", children }: { label: string; className?: string; children: ReactNode }) {
  return <label className={`block ${className} [&_input]:h-11 [&_input]:w-full [&_input]:rounded-xl [&_input]:border [&_input]:border-border [&_input]:bg-background [&_input]:px-3 [&_input]:text-sm [&_input]:outline-none [&_input]:transition [&_input]:focus:border-primary [&_input]:focus:ring-2 [&_input]:focus:ring-primary/15 [&_select]:h-11 [&_select]:w-full [&_select]:rounded-xl [&_select]:border [&_select]:border-border [&_select]:bg-background [&_select]:px-3 [&_select]:text-sm [&_select]:outline-none [&_select]:transition [&_select]:focus:border-primary [&_select]:focus:ring-2 [&_select]:focus:ring-primary/15 [&_textarea]:w-full [&_textarea]:resize-y [&_textarea]:rounded-xl [&_textarea]:border [&_textarea]:border-border [&_textarea]:bg-background [&_textarea]:px-3 [&_textarea]:py-2.5 [&_textarea]:text-sm [&_textarea]:outline-none [&_textarea]:transition [&_textarea]:focus:border-primary [&_textarea]:focus:ring-2 [&_textarea]:focus:ring-primary/15`}><span className="mb-2 block text-sm font-medium text-foreground">{label}</span>{children}</label>;
}

function CatalogSelect({ value, options, onChange, required = false }: { value: number; options: CatalogoSuplidor[]; onChange: (value: number) => void; required?: boolean }) {
  return <select required={required} value={value} onChange={(event) => onChange(Number(event.target.value))}><option value={0}>Seleccionar</option>{options.map((item) => <option key={item.codigo} value={item.codigo}>{item.descripcion}</option>)}</select>;
}

function AccountSelect({ value, accounts, onChange, required = false }: { value: string; accounts: CatalogosSuplidor["cuentas"]; onChange: (value: string) => void; required?: boolean }) {
  return <select required={required} value={value} onChange={(event) => onChange(event.target.value)}><option value="">Seleccionar cuenta</option>{accounts.map((item) => <option key={item.codigo} value={item.codigo}>{item.codigo} · {item.descripcion}</option>)}</select>;
}

function Summary({ label, value }: { label: string; value: string }) {
  return <div><span className="block uppercase tracking-wider text-muted-foreground">{label}</span><strong className="mt-0.5 block text-sm text-foreground">{value}</strong></div>;
}

function StatusBadge({ inactive }: { inactive: boolean }) {
  return <span className={`inline-flex rounded-full px-2.5 py-1 text-xs font-semibold ${inactive ? "bg-slate-100 text-slate-600" : "bg-emerald-50 text-emerald-700"}`}>{inactive ? "Inactivo" : "Activo"}</span>;
}

function ConfirmModal({ supplier, saving, error, onCancel, onConfirm }: { supplier: Suplidor; saving: boolean; error: string | null; onCancel: () => void; onConfirm: () => void }) {
  const closeFromBackdrop = (event: React.MouseEvent<HTMLDivElement>) => { if (event.target === event.currentTarget && !saving) onCancel(); };
  return <div className="fixed inset-0 z-50 grid place-items-center bg-slate-950/50 p-4 backdrop-blur-[2px]" onMouseDown={closeFromBackdrop}><div className="w-full max-w-md rounded-2xl border border-border bg-card p-6 shadow-2xl" role="alertdialog" aria-modal="true" aria-labelledby="supplier-delete-title"><div className="grid size-11 place-items-center rounded-xl bg-red-50 text-destructive"><FiTrash2 className="size-5" /></div><h2 id="supplier-delete-title" className="mt-4 text-xl font-bold text-foreground">Desactivar suplidor</h2><p className="mt-2 text-sm leading-6 text-muted-foreground"><strong>{supplier.nomSup.trim()}</strong> dejará de aparecer en el listado activo, pero conservará su historial y podrá reactivarse.</p>{error ? <p className="mt-4 rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}<div className="mt-6 flex justify-end gap-3"><button type="button" onClick={onCancel} disabled={saving} className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium hover:bg-muted disabled:opacity-50">Cancelar</button><button type="button" onClick={onConfirm} disabled={saving} className="rounded-xl bg-destructive px-4 py-2.5 text-sm font-semibold text-white disabled:opacity-60">{saving ? "Desactivando..." : "Desactivar"}</button></div></div></div>;
}

function Loading() {
  return <ListSkeleton rows={6} label="Cargando suplidores..." />;
}

function Empty({ onCreate }: { onCreate: () => void }) {
  return <div className="flex min-h-64 items-center justify-center px-6 text-center"><div><FiUser className="mx-auto mb-3 size-7 text-primary/50" /><p className="font-medium text-foreground">No hay suplidores para mostrar</p><p className="mt-1 text-sm text-muted-foreground">Cambia los filtros o registra el primer suplidor.</p><Access capability="create"><button type="button" onClick={onCreate} className="mt-4 inline-flex items-center gap-2 rounded-xl border border-border px-4 py-2 text-sm font-medium hover:bg-muted"><FiPlus /> Nuevo suplidor</button></Access></div></div>;
}

function emptyForm(catalogs: CatalogosSuplidor | null): SuplidorInput {
  return {
    nomSup: "",
    dirSup: "",
    telSup: "",
    codCiu: catalogs?.ciudades[0]?.codigo ?? 0,
    codTip: catalogs?.tipos[0]?.codigo ?? 0,
    codCon: catalogs?.conceptos[0]?.codigo ?? 0,
    rncSup: "",
    celSup: "",
    faxSup: "",
    emaSup: "",
    repSup: "",
    noItbi: 3,
    codGas: catalogs?.gastos[0]?.codigo ?? 0,
    nulo: 0,
    cueCon: catalogs?.cuentas.find((item) => item.codigo === "211.01")?.codigo ?? "",
    cueGas: catalogs?.cuentas.find((item) => item.codigo === "511.01")?.codigo ?? "",
    retIsr: null,
    retItbis: null,
    refSup: null,
    codTipRet: null,
    supTar: null,
    obsSup: null,
  };
}

function toInput(supplier: Suplidor): SuplidorInput {
  return {
    nomSup: supplier.nomSup.trim(),
    dirSup: supplier.dirSup.trim(),
    telSup: supplier.telSup.trim(),
    codCiu: supplier.codCiu,
    codTip: supplier.codTip,
    codCon: supplier.codCon,
    rncSup: supplier.rncSup.trim(),
    celSup: supplier.celSup.trim(),
    faxSup: supplier.faxSup.trim(),
    emaSup: supplier.emaSup.trim(),
    repSup: supplier.repSup.trim(),
    noItbi: supplier.noItbi,
    codGas: supplier.codGas,
    nulo: supplier.nulo,
    cueCon: supplier.cueCon.trim(),
    cueGas: supplier.cueGas.trim(),
    retIsr: supplier.retIsr,
    retItbis: supplier.retItbis,
    refSup: supplier.refSup?.trim() || null,
    codTipRet: supplier.codTipRet,
    supTar: supplier.supTar,
    obsSup: supplier.obsSup?.trim() || null,
  };
}

function money(value: number) {
  return value.toLocaleString("es-DO", { style: "currency", currency: "DOP" });
}

function nullableNumber(value: string): number | null {
  return value === "" ? null : Number(value);
}
