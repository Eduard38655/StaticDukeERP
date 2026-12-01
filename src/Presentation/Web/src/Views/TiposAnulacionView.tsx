import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useState, type FormEvent, type MouseEvent } from "react";
import {
  FiEdit2,
  FiFileText,
  FiPlus,
  FiSearch,
  FiTrash2,
  FiX,
} from "react-icons/fi";
import Pagination from "@/Views/clientes/Pagination";
import { PageHeader } from "@/components/ui/PageHeader";
import { useTipoAnulacionStore } from "@/store/useTipoAnulacionStore";
import type { TipoAnulacion } from "@/Types/tipoAnulacion";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { useCardsLayout } from "@/components/ui/useCardsLayout";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";
import { errorParaAviso } from "@/store/errorCarga";

type FormMode = "create" | "edit" | null;

const TiposAnulacionView = () => {
  const tipos = useTipoAnulacionStore((state) => state.tipos);
  const totalItems = useTipoAnulacionStore((state) => state.totalItems);
  const totalPages = useTipoAnulacionStore((state) => state.totalPages);
  const loading = useTipoAnulacionStore((state) => state.loading);
  const saving = useTipoAnulacionStore((state) => state.saving);
  const error = useTipoAnulacionStore((state) => state.error);
  const errorDetalle = useTipoAnulacionStore((state) => state.errorDetalle);
  const cards = useCardsLayout("md");
  const cargarTipos = useTipoAnulacionStore((state) => state.cargarTipos);
  const crearTipo = useTipoAnulacionStore((state) => state.crearTipo);
  const actualizarTipo = useTipoAnulacionStore((state) => state.actualizarTipo);
  const eliminarTipo = useTipoAnulacionStore((state) => state.eliminarTipo);
  const limpiarError = useTipoAnulacionStore((state) => state.limpiarError);

  const [searchTerm, setSearchTerm] = useState("");
  const [activeSearch, setActiveSearch] = useState("");
  const [page, setPage] = useState(1);
  const [formMode, setFormMode] = useState<FormMode>(null);
  const [selectedTipo, setSelectedTipo] = useState<TipoAnulacion | null>(null);
  const [deleteTarget, setDeleteTarget] = useState<TipoAnulacion | null>(null);
  const [description, setDescription] = useState("");
  const [status, setStatus] = useState(0);
  const [validationError, setValidationError] = useState<string | null>(null);
  const pageSize = 10;

  useEffect(() => {
    void cargarTipos(activeSearch, page, pageSize);
  }, [activeSearch, cargarTipos, page]);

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
    setSelectedTipo(null);
    setDescription("");
    setStatus(0);
    setValidationError(null);
    setFormMode("create");
  };

  const openEdit = (tipo: TipoAnulacion) => {
    limpiarError();
    setSelectedTipo(tipo);
    setDescription(tipo.destip);
    setStatus(tipo.nulo);
    setValidationError(null);
    setFormMode("edit");
  };

  const closeForm = () => {
    if (!saving) {
      setFormMode(null);
      setSelectedTipo(null);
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

  const submitForm = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const normalizedDescription = description.trim();

    if (!normalizedDescription) {
      setValidationError("Escribe la descripción del tipo de anulación.");
      return;
    }

    if (normalizedDescription.length > 100) {
      setValidationError("La descripción no puede exceder 100 caracteres.");
      return;
    }

    setValidationError(null);
    const success = formMode === "create"
      ? await crearTipo(normalizedDescription)
      : selectedTipo
        ? await actualizarTipo(selectedTipo.codTip, normalizedDescription, status)
        : false;

    if (success) {
      setFormMode(null);
      setSelectedTipo(null);
      void cargarTipos(activeSearch, page, pageSize);
    }
  };

  const confirmDelete = async () => {
    if (!deleteTarget) return;
    const success = await eliminarTipo(deleteTarget.codTip);

    if (success) {
      setDeleteTarget(null);
      void cargarTipos(activeSearch, page, pageSize);
    }
  };

  return (
    <section
      className="space-y-4 [&_button:not(:disabled)]:cursor-pointer"
      aria-labelledby="tipos-anulacion-title"
    >
      <PageHeader
        id="tipos-anulacion-title"
        context="Sistema"
        title="Tipos de anulación"
        description="Define los motivos disponibles para anular documentos."
        action={
          <Access capability="create"><button
            type="button"
            className="inline-flex items-center justify-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground shadow-sm transition hover:opacity-90 pointer-coarse:min-h-11 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2"
            onClick={openCreate}
          >
            <FiPlus className="size-4" aria-hidden="true" />
            Nuevo tipo
          </button></Access>
        }
      />

      <div className="overflow-hidden rounded-2xl border border-border bg-card shadow-sm">
        <div className="flex flex-col gap-3 border-b border-border p-4 sm:flex-row sm:items-center sm:justify-between">
          <form className="flex w-full max-w-lg items-center gap-2" onSubmit={submitSearch} role="search">
            <label className="relative min-w-0 flex-1">
              <span className="sr-only">Buscar tipo de anulación</span>
              <FiSearch className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
              <input
                type="text"
                value={searchTerm}
                onChange={(event) => setSearchTerm(event.target.value)}
                placeholder="Buscar por descripción"
                maxLength={100}
                className="h-10 w-full rounded-xl border border-border bg-background pl-10 pr-3 text-sm outline-none transition placeholder:text-muted-foreground focus:border-primary focus:ring-2 focus:ring-primary/15"
              />
            </label>
            {(searchTerm || activeSearch) && !loading ? (
              <button type="button" onClick={clearSearch} className="grid size-10 shrink-0 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-xl border border-border text-muted-foreground transition hover:bg-muted" aria-label="Limpiar búsqueda" title="Limpiar búsqueda">
                <FiX aria-hidden="true" />
              </button>
            ) : null}
            <button type="submit" disabled={loading} className="grid size-10 shrink-0 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-xl bg-primary text-primary-foreground transition hover:opacity-90 disabled:cursor-not-allowed disabled:opacity-60" aria-label="Buscar" title="Buscar">
              <FiSearch aria-hidden="true" />
            </button>
          </form>
          <p className="shrink-0 text-sm text-muted-foreground" aria-live="polite">
            <span className="font-semibold text-foreground">{totalItems}</span>{" "}
            {activeSearch ? "resultados" : "registrados"}
          </p>
        </div>

        {error && formMode === null && deleteTarget === null ? (
          <ErrorNotice className="m-4" error={errorParaAviso(error, errorDetalle)} onRetry={() => void cargarTipos(activeSearch, page, pageSize)} retrying={loading} />
        ) : null}

        {loading ? (
          <ListSkeleton rows={5} label="Cargando tipos de anulación..." />
        ) : tipos.length === 0 ? (
          <div className="flex min-h-56 flex-col items-center justify-center gap-3 px-6 text-center">
            <div className="grid size-12 place-items-center rounded-2xl bg-muted text-muted-foreground"><FiFileText className="size-5" aria-hidden="true" /></div>
            <p className="font-semibold text-foreground">{activeSearch ? "No encontramos tipos de anulación" : "No hay tipos registrados"}</p>
          </div>
        ) : (
          <ResponsiveTable cardsBelow="md" wrapperClassName="overflow-x-auto" className="w-full text-left text-[13px]">
              <thead className="border-b border-border bg-muted/50 text-xs uppercase tracking-wider text-muted-foreground">
                <tr>
                  <th className="px-4 py-3 font-semibold" scope="col">Código</th>
                  <th className="px-4 py-3 font-semibold" scope="col">Descripción</th>
                  <th className="px-4 py-3 font-semibold" scope="col">Estado</th>
                  <th className="px-4 py-3 text-right font-semibold" scope="col">Acciones</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {tipos.map((tipo) => {
                  const activo = tipo.nulo === 0;
                  return (
                    <tr key={tipo.codTip} className="hover:bg-muted/30">
                      <td data-card="hide" className="px-4 py-3 font-mono text-xs text-muted-foreground">{tipo.codTip}</td>
                      <td data-card="title" className="px-4 py-3 font-medium text-foreground">{cards ? <span className="mr-1.5 font-mono text-xs font-normal text-muted-foreground">{tipo.codTip}</span> : null}{tipo.destip}</td>
                      <td className="px-4 py-3">
                        <span className={`inline-flex items-center gap-2 rounded-full px-2.5 py-1 text-xs font-medium ${activo ? "bg-emerald-50 text-emerald-700" : "bg-slate-100 text-slate-600"}`}>
                          <span className={`size-1.5 rounded-full ${activo ? "bg-emerald-500" : "bg-slate-400"}`} aria-hidden="true" />
                          {activo ? "Activo" : "Inactivo"}
                        </span>
                      </td>
                      <td className="px-4 py-3">
                        <div className="flex justify-end gap-2">
                          <Access capability="modify"><button type="button" onClick={() => openEdit(tipo)} className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg border border-border text-muted-foreground transition hover:border-primary/30 hover:bg-primary/5 hover:text-primary" aria-label={`Editar ${tipo.destip}`} title="Editar"><FiEdit2 aria-hidden="true" /></button></Access>
                          <Access capability="cancel"><button type="button" onClick={() => { limpiarError(); setDeleteTarget(tipo); }} className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg border border-border text-muted-foreground transition hover:border-red-200 hover:bg-red-50 hover:text-destructive" aria-label={`Eliminar ${tipo.destip}`} title="Eliminar"><FiTrash2 aria-hidden="true" /></button></Access>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </ResponsiveTable>
        )}

        <Pagination
          page={page}
          totalPages={totalPages || 1}
          totalItems={totalItems}
          currentItems={tipos.length}
          cargando={loading}
          onPageChange={setPage}
          countLabel="tipos"
        />
      </div>

      {formMode ? (
        <div className="fixed inset-0 z-50 grid place-items-center bg-slate-950/45 p-4 backdrop-blur-[2px]" onMouseDown={closeFromBackdrop}>
          <form className="w-full max-w-md rounded-2xl border border-border bg-card p-6 shadow-2xl" onSubmit={submitForm} role="dialog" aria-modal="true" aria-labelledby="tipo-anulacion-form-title">
            <div className="flex items-start justify-between gap-4">
              <div><p className="text-xs font-semibold uppercase tracking-wider text-primary">Inventario</p><h2 id="tipo-anulacion-form-title" className="mt-1 text-xl font-bold text-foreground">{formMode === "create" ? "Nuevo tipo de anulación" : "Editar tipo de anulación"}</h2></div>
              <button type="button" onClick={closeForm} className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg text-muted-foreground transition hover:bg-muted" aria-label="Cerrar"><FiX aria-hidden="true" /></button>
            </div>
            <div className="mt-6 space-y-4">
              <label className="block">
                <span className="mb-2 block text-sm font-medium text-foreground">Descripción</span>
                <input autoFocus type="text" value={description} onChange={(event) => setDescription(event.target.value)} maxLength={100} placeholder="Ej. Error de impresión" className="h-11 w-full rounded-xl border border-border bg-background px-3 text-sm outline-none transition focus:border-primary focus:ring-2 focus:ring-primary/15" />
                <span className="mt-1.5 block text-right text-xs text-muted-foreground">{description.length}/100</span>
              </label>
              {formMode === "edit" ? (
                <label className="block"><span className="mb-2 block text-sm font-medium text-foreground">Estado</span><select value={status} onChange={(event) => setStatus(Number(event.target.value))} className="h-11 w-full rounded-xl border border-border bg-background px-3 text-sm outline-none transition focus:border-primary focus:ring-2 focus:ring-primary/15"><option value={0}>Activo</option><option value={1}>Inactivo</option></select></label>
              ) : null}
              {validationError || error ? <p className="rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive" role="alert">{validationError ?? error}</p> : null}
            </div>
            <div className="mt-6 flex justify-end gap-3"><button type="button" onClick={closeForm} disabled={saving} className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium text-foreground transition hover:bg-muted">Cancelar</button><Access capability="modify"><button type="submit" disabled={saving} className="inline-flex items-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground transition hover:opacity-90 disabled:opacity-60">{saving ? "Guardando..." : formMode === "create" ? "Crear tipo" : "Guardar cambios"}</button></Access></div>
          </form>
        </div>
      ) : null}

      {deleteTarget ? (
        <div className="fixed inset-0 z-50 grid place-items-center bg-slate-950/45 p-4 backdrop-blur-[2px]">
          <div className="w-full max-w-sm rounded-2xl border border-border bg-card p-6 shadow-2xl" role="alertdialog" aria-modal="true" aria-labelledby="delete-tipo-anulacion-title">
            <div className="grid size-11 place-items-center rounded-xl bg-red-50 text-destructive"><FiTrash2 className="size-5" aria-hidden="true" /></div>
            <h2 id="delete-tipo-anulacion-title" className="mt-4 text-xl font-bold text-foreground">Eliminar tipo de anulación</h2>
            <p className="mt-2 text-sm leading-6 text-muted-foreground">Se marcará como inactivo: <strong>{deleteTarget.destip}</strong>.</p>
            {error ? <p className="mt-4 rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive" role="alert">{error}</p> : null}
            <div className="mt-6 flex justify-end gap-3"><button type="button" onClick={closeDelete} disabled={saving} className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium text-foreground transition hover:bg-muted">Cancelar</button><Access capability="cancel"><button type="button" onClick={() => void confirmDelete()} disabled={saving} className="inline-flex items-center gap-2 rounded-xl bg-destructive px-4 py-2.5 text-sm font-semibold text-white transition hover:opacity-90 disabled:opacity-60"><FiTrash2 aria-hidden="true" />{saving ? "Eliminando..." : "Eliminar"}</button></Access></div>
          </div>
        </div>
      ) : null}
    </section>
  );
};

export default TiposAnulacionView;
