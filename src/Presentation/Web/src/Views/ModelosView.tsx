import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useState, type FormEvent, type MouseEvent } from "react";
import { FiEdit2, FiPlus, FiSearch, FiTag, FiTrash2, FiX } from "react-icons/fi";
import Pagination from "./clientes/Pagination";
import { PageHeader } from "@/components/ui/PageHeader";
import { useModeloStore } from "@/store/useModeloStore";
import type { Modelo } from "@/Types/modelo";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { useCardsLayout } from "@/components/ui/useCardsLayout";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";
import { errorParaAviso } from "@/store/errorCarga";

type FormMode = "create" | "edit" | null;
const PAGE_SIZE = 10;

function ModelosView() {
  const modelos = useModeloStore((state) => state.modelos);
  const marcas = useModeloStore((state) => state.marcas);
 
  const saving = useModeloStore((state) => state.saving);
  const error = useModeloStore((state) => state.error);
  const errorDetalle = useModeloStore((state) => state.errorDetalle);
  const cards = useCardsLayout("md");
  const cargarModelos = useModeloStore((state) => state.cargarModelos);
  const cargarMarcas = useModeloStore((state) => state.cargarMarcas);
  const crearModelo = useModeloStore((state) => state.crearModelo);
  const actualizarModelo = useModeloStore((state) => state.actualizarModelo);
  const eliminarModelo = useModeloStore((state) => state.eliminarModelo);
  const limpiarError = useModeloStore((state) => state.limpiarError);


  const totalItems = useModeloStore((state) => state.totalItems);
  const totalPages = useModeloStore((state) => state.totalPages);
  const loading = useModeloStore((state) => state.loading);
const [page, setPage] = useState(1);
  const [searchTerm, setSearchTerm] = useState("");
  const [activeSearch, setActiveSearch] = useState("");


   
  const [formMode, setFormMode] = useState<FormMode>(null);
  const [selectedModelo, setSelectedModelo] = useState<Modelo | null>(null);
  const [deleteTarget, setDeleteTarget] = useState<Modelo | null>(null);
  const [codMar, setCodMar] = useState(0);
  const [desMod, setDesMod] = useState("");
  const [nulo, setNulo] = useState(0);
  const [validationError, setValidationError] = useState<string | null>(null);

  useEffect(() => {
    void cargarModelos(activeSearch, page, PAGE_SIZE);
  }, [activeSearch, cargarModelos, page]);

  useEffect(() => {
    void cargarMarcas();
  }, [cargarMarcas]);

  const submitSearch = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setActiveSearch(searchTerm.trim());
    setPage(1);
  };

  const clearSearch = () => {
    setSearchTerm("");
    setActiveSearch("");
    setPage(1);
  };

  const openCreate = () => {
    limpiarError();
    setSelectedModelo(null);
    setCodMar(marcas[0]?.codMar ?? 0);
    setDesMod("");
    setNulo(0);
    setValidationError(null);
    setFormMode("create");
  };

  const openEdit = (modelo: Modelo) => {
    limpiarError();
    setSelectedModelo(modelo);
    setCodMar(modelo.codMar);
    setDesMod(modelo.desMod);
    setNulo(modelo.nulo);
    setValidationError(null);
    setFormMode("edit");
  };

  const closeForm = () => {
    if (!saving) {
      setFormMode(null);
      setSelectedModelo(null);
      limpiarError();
    }
  };

  const closeDelete = () => {
    if (!saving) {
      setDeleteTarget(null);
      limpiarError();
    }
  };

  const closeFromBackdrop = (event: MouseEvent<HTMLDivElement>) => {
    if (event.target === event.currentTarget) closeForm();
  };

  const reload = () => {
    void cargarModelos(activeSearch, page, PAGE_SIZE);
  };

  const submitForm = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const normalizedDescription = desMod.trim();

    if (codMar <= 0) {
      setValidationError("Selecciona una marca de vehículo.");
      return;
    }
    if (!normalizedDescription) {
      setValidationError("Escribe el nombre del modelo.");
      return;
    }
    if (normalizedDescription.length > 100) {
      setValidationError("El nombre no puede exceder 100 caracteres.");
      return;
    }

    setValidationError(null);
    const success = formMode === "create"
      ? await crearModelo(codMar, normalizedDescription)
      : selectedModelo
        ? await actualizarModelo(selectedModelo.codMod, codMar, normalizedDescription, nulo)
        : false;

    if (success) {
      setFormMode(null);
      setSelectedModelo(null);
      reload();
    }
  };

  const confirmDelete = async () => {
    if (!deleteTarget) return;
    const success = await eliminarModelo(deleteTarget.codMod);
    if (success) {
      setDeleteTarget(null);
      reload();
    }
  };

  return (
    <section className="space-y-4 [&_button:not(:disabled)]:cursor-pointer" aria-labelledby="modelos-title">
      <PageHeader
        id="modelos-title"
        context="Inventario · Vehículos"
        title="Modelos"
        description="Consulta y administra los modelos asociados a cada marca."
        action={
          <Access capability="create"><button type="button" onClick={openCreate} className="inline-flex items-center justify-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground shadow-sm transition hover:opacity-90 pointer-coarse:min-h-11">
            <FiPlus className="size-4" aria-hidden="true" /> Nuevo modelo
          </button></Access>
        }
      />

      <div className="overflow-hidden rounded-2xl border border-border bg-card shadow-sm">
        <div className="flex flex-col gap-3 border-b border-border p-4 sm:flex-row sm:items-center sm:justify-between">
          <form className="flex w-full max-w-lg items-center gap-2" onSubmit={submitSearch} role="search">
            <label className="relative min-w-0 flex-1">
              <span className="sr-only">Buscar modelo</span>
              <FiSearch className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
              <input type="text" value={searchTerm} onChange={(event) => setSearchTerm(event.target.value)} placeholder="Modelo o marca" className="h-10 w-full rounded-xl border border-border bg-background pl-10 pr-3 text-sm outline-none transition focus:border-primary focus:ring-2 focus:ring-primary/15" />
            </label>
            {searchTerm || activeSearch ? <button type="button" onClick={clearSearch} className="grid size-10 shrink-0 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-xl border border-border text-muted-foreground transition hover:bg-muted" aria-label="Limpiar búsqueda"><FiX aria-hidden="true" /></button> : null}
            <button type="submit" disabled={loading} className="grid size-10 shrink-0 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-xl bg-primary text-primary-foreground transition hover:opacity-90 disabled:opacity-60" aria-label="Buscar modelo"><FiSearch aria-hidden="true" /></button>
          </form>
          <p className="shrink-0 text-sm text-muted-foreground"><span className="font-semibold text-foreground">{totalItems}</span> {activeSearch ? "resultados" : "registrados"}</p>
        </div>

        {error && formMode === null && deleteTarget === null ? <ErrorNotice className="m-4" error={errorParaAviso(error, errorDetalle)} onRetry={() => void cargarModelos(activeSearch, page, PAGE_SIZE)} retrying={loading} /> : null}
        {loading ? <ListSkeleton rows={5} label="Cargando modelos..." /> : modelos.length === 0 ? (
          <div className="flex min-h-56 flex-col items-center justify-center gap-3 px-6 text-center"><div className="grid size-12 place-items-center rounded-2xl bg-muted text-muted-foreground"><FiTag className="size-5" aria-hidden="true" /></div><p className="font-semibold text-foreground">{activeSearch ? "No encontramos modelos" : "No hay modelos registrados"}</p></div>
        ) : (
          <ResponsiveTable cardsBelow="md" wrapperClassName="overflow-x-auto" className="w-full text-left text-[13px]">
              <thead className="border-b border-border bg-muted/50 text-xs uppercase tracking-wider text-muted-foreground"><tr><th className="px-4 py-3 font-semibold">Código</th><th className="px-4 py-3 font-semibold">Marca</th><th className="px-4 py-3 font-semibold">Modelo</th><th className="px-4 py-3 font-semibold">Estado</th><th className="px-4 py-3 text-right font-semibold">Acciones</th></tr></thead>
              <tbody className="divide-y divide-border">
                {modelos.map((modelo) => <tr key={modelo.codMod} className="hover:bg-muted/30"><td data-card="hide" className="px-4 py-3 font-mono text-xs text-muted-foreground">{modelo.codMod}</td><td data-card="title" className="px-4 py-3 text-muted-foreground">{cards ? <span className="mr-1.5 font-mono text-xs font-normal text-muted-foreground">{modelo.codMod}</span> : null}{modelo.desMar || `Marca ${modelo.codMar}`}</td><td className="px-4 py-3 font-medium text-foreground">{modelo.desMod}</td><td className="px-4 py-3"><span className="inline-flex items-center gap-2 rounded-full bg-emerald-50 px-2.5 py-1 text-xs font-medium text-emerald-700"><span className="size-1.5 rounded-full bg-emerald-500" aria-hidden="true" />Activo</span></td><td className="px-4 py-3"><div className="flex justify-end gap-2"><Access capability="modify"><button type="button" onClick={() => openEdit(modelo)} className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg border border-border text-muted-foreground transition hover:border-primary/30 hover:bg-primary/5 hover:text-primary" aria-label={`Editar ${modelo.desMod}`}><FiEdit2 aria-hidden="true" /></button></Access><Access capability="cancel"><button type="button" onClick={() => { limpiarError(); setDeleteTarget(modelo); }} className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg border border-border text-muted-foreground transition hover:border-red-200 hover:bg-red-50 hover:text-destructive" aria-label={`Eliminar ${modelo.desMod}`}><FiTrash2 aria-hidden="true" /></button></Access></div></td></tr>)}
              </tbody>
            </ResponsiveTable>
        )}
        <Pagination page={page} totalPages={totalPages || 1} totalItems={totalItems} currentItems={modelos.length} cargando={loading} onPageChange={setPage} countLabel="modelos" />
      </div>

      {formMode ? <div className="fixed inset-0 z-50 grid place-items-center bg-slate-950/45 p-4 backdrop-blur-[2px]" onMouseDown={closeFromBackdrop}><form className="w-full max-w-md rounded-2xl border border-border bg-card p-6 shadow-2xl" onSubmit={submitForm} role="dialog" aria-modal="true" aria-labelledby="modelo-form-title"><div className="flex items-start justify-between gap-4"><div><p className="text-xs font-semibold uppercase tracking-wider text-primary">Vehículos</p><h2 id="modelo-form-title" className="mt-1 text-xl font-bold text-foreground">{formMode === "create" ? "Nuevo modelo" : "Editar modelo"}</h2></div><button type="button" onClick={closeForm} className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg text-muted-foreground hover:bg-muted" aria-label="Cerrar"><FiX aria-hidden="true" /></button></div><div className="mt-6 space-y-4"><label className="block"><span className="mb-2 block text-sm font-medium text-foreground">Marca</span><select autoFocus value={codMar} onChange={(event) => setCodMar(Number(event.target.value))} className="h-11 w-full rounded-xl border border-border bg-background px-3 text-sm outline-none focus:border-primary focus:ring-2 focus:ring-primary/15"><option value={0}>Selecciona una marca</option>{marcas.map((marca) => <option key={marca.codMar} value={marca.codMar}>{marca.desMar}</option>)}</select></label><label className="block"><span className="mb-2 block text-sm font-medium text-foreground">Modelo</span><input type="text" value={desMod} onChange={(event) => setDesMod(event.target.value)} maxLength={100} placeholder="Ej. Corolla 1.6" className="h-11 w-full rounded-xl border border-border bg-background px-3 text-sm outline-none focus:border-primary focus:ring-2 focus:ring-primary/15" /><span className="mt-1.5 block text-right text-xs text-muted-foreground">{desMod.length}/100</span></label>{formMode === "edit" ? <label className="block"><span className="mb-2 block text-sm font-medium text-foreground">Estado</span><select value={nulo} onChange={(event) => setNulo(Number(event.target.value))} className="h-11 w-full rounded-xl border border-border bg-background px-3 py-2 text-sm"><option value={0}>Activo</option><option value={1}>Inactivo</option></select></label> : null}{validationError || error ? <p className="rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive" role="alert">{validationError ?? error}</p> : null}</div><div className="mt-6 flex justify-end gap-3"><button type="button" onClick={closeForm} disabled={saving} className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium hover:bg-muted">Cancelar</button><Access capability="modify"><button type="submit" disabled={saving || marcas.length === 0} className="inline-flex items-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground disabled:opacity-60">{saving ? "Guardando..." : formMode === "create" ? "Crear modelo" : "Guardar cambios"}</button></Access></div></form></div> : null}

      {deleteTarget ? <div className="fixed inset-0 z-50 grid place-items-center bg-slate-950/45 p-4 backdrop-blur-[2px]"><div className="w-full max-w-sm rounded-2xl border border-border bg-card p-6 shadow-2xl" role="alertdialog" aria-modal="true" aria-labelledby="delete-modelo-title"><div className="grid size-11 place-items-center rounded-xl bg-red-50 text-destructive"><FiTrash2 className="size-5" aria-hidden="true" /></div><h2 id="delete-modelo-title" className="mt-4 text-xl font-bold text-foreground">Eliminar modelo</h2><p className="mt-2 text-sm leading-6 text-muted-foreground">El modelo <strong>{deleteTarget.desMod}</strong> se marcará como inactivo.</p>{error ? <p className="mt-4 rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}<div className="mt-6 flex justify-end gap-3"><button type="button" onClick={closeDelete} disabled={saving} className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium hover:bg-muted">Cancelar</button><Access capability="cancel"><button type="button" onClick={() => void confirmDelete()} disabled={saving} className="inline-flex items-center gap-2 rounded-xl bg-destructive px-4 py-2.5 text-sm font-semibold text-white disabled:opacity-60"><FiTrash2 aria-hidden="true" />{saving ? "Eliminando..." : "Eliminar"}</button></Access></div></div></div> : null}
    </section>
  );
}

export default ModelosView;
