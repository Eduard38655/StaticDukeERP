import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useState, type FormEvent, type MouseEvent } from "react";
import {
  FiEdit2,
  FiPackage,
  FiPlus,
  FiSearch,
  FiTrash2,
  FiX,
} from "react-icons/fi";
import Pagination from "@/Views/clientes/Pagination";
import { PageHeader } from "@/components/ui/PageHeader";
import { useAlmacenStore } from "@/store/useAlmacenStore";
import type { Almacen } from "@/Types/almacen";

type FormMode = "create" | "edit" | null;

const Index = () => {
  const almacenes = useAlmacenStore((state) => state.almacenes);
  const totalItems = useAlmacenStore((state) => state.totalItems);
  const totalPages = useAlmacenStore((state) => state.totalPages);
  const loading = useAlmacenStore((state) => state.loading);
  const saving = useAlmacenStore((state) => state.saving);
  const error = useAlmacenStore((state) => state.error);
  const cargarAlmacenes = useAlmacenStore((state) => state.cargarAlmacenes);
  const crearAlmacen = useAlmacenStore((state) => state.crearAlmacen);
  const actualizarAlmacen = useAlmacenStore(
    (state) => state.actualizarAlmacen,
  );
  const eliminarAlmacen = useAlmacenStore((state) => state.eliminarAlmacen);
  const limpiarError = useAlmacenStore((state) => state.limpiarError);

  const [searchTerm, setSearchTerm] = useState("");
  const [activeSearch, setActiveSearch] = useState("");
  const [page, setPage] = useState(1);
  const [formMode, setFormMode] = useState<FormMode>(null);
  const [selectedAlmacen, setSelectedAlmacen] = useState<Almacen | null>(null);
  const [deleteTarget, setDeleteTarget] = useState<Almacen | null>(null);
  const [description, setDescription] = useState("");
  const [status, setStatus] = useState(0);
  const [validationError, setValidationError] = useState<string | null>(null);
  const pageSize = 10;

  useEffect(() => {
    void cargarAlmacenes(page, pageSize, activeSearch);
  }, [activeSearch, cargarAlmacenes, page]);

  const submitSearch = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();

    const normalizedSearch = searchTerm.trim();
    setActiveSearch(normalizedSearch);

    setPage(1);
  };

  const clearSearch = () => {
    setSearchTerm("");
    setActiveSearch("");
    setPage(1);
  };

  const openCreate = () => {
    limpiarError();
    setSelectedAlmacen(null);
    setDescription("");
    setStatus(0);
    setValidationError(null);
    setFormMode("create");
  };

  const openEdit = (almacen: Almacen) => {
    limpiarError();
    setSelectedAlmacen(almacen);
    setDescription(almacen.desAlm);
    setStatus(almacen.nulo);
    setValidationError(null);
    setFormMode("edit");
  };

  const closeForm = () => {
    if (!saving) {
      setFormMode(null);
      setSelectedAlmacen(null);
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
      setValidationError("Escribe el nombre del almacén.");
      return;
    }

    if (normalizedDescription.length > 50) {
      setValidationError("El nombre no puede exceder 50 caracteres.");
      return;
    }

    setValidationError(null);

    const success =
      formMode === "create"
        ? await crearAlmacen(normalizedDescription)
        : selectedAlmacen
          ? await actualizarAlmacen(
              selectedAlmacen.codAlm,
              normalizedDescription,
              status,
            )
          : false;

    if (success) {
      setFormMode(null);
      setSelectedAlmacen(null);
      void cargarAlmacenes(page, pageSize, activeSearch);
    }
  };

  const confirmDelete = async () => {
    if (!deleteTarget) return;

    const success = await eliminarAlmacen(deleteTarget.codAlm);

    if (success) {
      setDeleteTarget(null);
      void cargarAlmacenes(page, pageSize, activeSearch);
    }
  };

  return (
    <section
      className="space-y-4 [&_button:not(:disabled)]:cursor-pointer"
      aria-labelledby="almacenes-title"
    >
      <PageHeader
        id="almacenes-title"
        context="Inventario"
        title="Almacenes"
        description="Organiza las existencias por ubicación y disponibilidad."
        action={
          <Access capability="create"><button
            type="button"
            className="inline-flex items-center justify-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground shadow-sm transition hover:opacity-90 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2"
            onClick={openCreate}
          >
            <FiPlus className="size-4" aria-hidden="true" />
            Nuevo almacén
          </button></Access>
        }
      />

      <div className="overflow-hidden rounded-2xl border border-border bg-card shadow-sm">
        <div className="flex flex-col gap-3 border-b border-border p-4 sm:flex-row sm:items-center sm:justify-between">
          <form
            className="flex w-full max-w-lg items-center gap-2"
            onSubmit={submitSearch}
            role="search"
          >
            <label className="relative min-w-0 flex-1">
              <span className="sr-only">Buscar almacén por nombre</span>
              <FiSearch
                className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
                aria-hidden="true"
              />
              <input
                type="text"
                value={searchTerm}
                onChange={(event) => setSearchTerm(event.target.value)}
                placeholder="Nombre del almacén"
                className="h-10 w-full rounded-xl border border-border bg-background pl-10 pr-3 text-sm outline-none transition placeholder:text-muted-foreground focus:border-primary focus:ring-2 focus:ring-primary/15"
              />
            </label>
            {(searchTerm || activeSearch) && !loading ? (
              <button
                type="button"
                className="grid size-10 shrink-0 place-items-center rounded-xl border border-border text-muted-foreground transition hover:bg-muted hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
                onClick={clearSearch}
                aria-label="Limpiar búsqueda"
                title="Limpiar búsqueda"
              >
                <FiX aria-hidden="true" />
              </button>
            ) : null}
            <button
              type="submit"
              className="grid size-10 shrink-0 place-items-center rounded-xl bg-primary text-primary-foreground transition hover:opacity-90 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2 disabled:cursor-not-allowed disabled:opacity-60"
              disabled={loading}
              aria-label="Buscar almacén"
              title="Buscar"
            >
              <FiSearch aria-hidden="true" />
            </button>
          </form>

          <p className="shrink-0 text-sm text-muted-foreground" aria-live="polite">
            <span className="font-semibold text-foreground">
              {totalItems}
            </span>{" "}
            {activeSearch ? "resultados" : "registrados"}
          </p>
        </div>

        {error && formMode === null && deleteTarget === null ? (
          <div
            className="border-b border-red-100 bg-red-50 px-5 py-3 text-sm text-destructive"
            role="alert"
          >
            {error}
          </div>
        ) : null}

        {loading ? (
          <div className="flex min-h-56 items-center justify-center text-sm text-muted-foreground">
            Cargando almacenes...
          </div>
        ) : almacenes.length === 0 ? (
          <div className="flex min-h-56 flex-col items-center justify-center gap-3 px-6 text-center">
            <div className="grid size-12 place-items-center rounded-2xl bg-muted text-muted-foreground">
              {activeSearch ? (
                <FiSearch className="size-5" aria-hidden="true" />
              ) : (
                <FiPackage className="size-5" aria-hidden="true" />
              )}
            </div>
            <div>
              <p className="font-semibold text-foreground">
                {activeSearch
                  ? "No encontramos almacenes"
                  : "No hay almacenes registrados"}
              </p>
              <p className="mt-1 text-sm text-muted-foreground">
                {activeSearch
                  ? "Prueba con otro nombre o limpia la búsqueda."
                  : "Crea el primer almacén para comenzar."}
              </p>
            </div>
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-[13px]">
              <thead className="border-b border-border bg-muted/50 text-xs uppercase tracking-wider text-muted-foreground">
                <tr>
                  <th className="px-4 py-3 font-semibold" scope="col">
                    Código
                  </th>
                  <th className="px-4 py-3 font-semibold" scope="col">
                    Descripción
                  </th>
                  <th className="px-4 py-3 font-semibold" scope="col">
                    Estado
                  </th>
                  <th className="px-4 py-3 text-right font-semibold" scope="col">
                    Acciones
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {almacenes.map((almacen) => {
                  const activo = almacen.nulo === 0;

                  return (
                    <tr key={almacen.codAlm} className="hover:bg-muted/30">
                      <td className="px-4 py-3 font-mono text-xs text-muted-foreground">
                        {almacen.codAlm}
                      </td>
                      <td className="px-4 py-3 font-medium text-foreground">
                        {almacen.desAlm}
                      </td>
                      <td className="px-4 py-3">
                        <span
                          className={`inline-flex items-center gap-2 rounded-full px-2.5 py-1 text-xs font-medium ${
                            activo
                              ? "bg-emerald-50 text-emerald-700"
                              : "bg-slate-100 text-slate-600"
                          }`}
                        >
                          <span
                            className={`size-1.5 rounded-full ${
                              activo ? "bg-emerald-500" : "bg-slate-400"
                            }`}
                            aria-hidden="true"
                          />
                          {activo ? "Activo" : "Inactivo"}
                        </span>
                      </td>
                      <td className="px-4 py-3">
                        <div className="flex justify-end gap-2">
                          <Access capability="modify"><button
                            type="button"
                            className="grid size-9 place-items-center rounded-lg border border-border text-muted-foreground transition hover:border-primary/30 hover:bg-primary/5 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
                            onClick={() => openEdit(almacen)}
                            aria-label={`Editar ${almacen.desAlm}`}
                            title="Editar"
                          >
                            <FiEdit2 aria-hidden="true" />
                          </button></Access>
                          <Access capability="cancel"><button
                            type="button"
                            className="grid size-9 place-items-center rounded-lg border border-border text-muted-foreground transition hover:border-red-200 hover:bg-red-50 hover:text-destructive focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-destructive"
                            onClick={() => {
                              limpiarError();
                              setDeleteTarget(almacen);
                            }}
                            aria-label={`Eliminar ${almacen.desAlm}`}
                            title="Eliminar"
                          >
                            <FiTrash2 aria-hidden="true" />
                          </button></Access>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>

      <Pagination
        page={page}
        totalPages={totalPages || 1}
        totalItems={totalItems}
        currentItems={almacenes.length}
        cargando={loading}
        onPageChange={setPage}
        countLabel="almacenes"
      />

      {formMode ? (
        <div
          className="fixed inset-0 z-50 grid place-items-center bg-slate-950/45 p-4 backdrop-blur-[2px]"
          onMouseDown={closeFromBackdrop}
        >
          <form
            className="w-full max-w-md rounded-2xl border border-border bg-card p-6 shadow-2xl"
            onSubmit={submitForm}
            role="dialog"
            aria-modal="true"
            aria-labelledby="almacen-form-title"
          >
            <div className="flex items-start justify-between gap-4">
              <div>
                <p className="text-xs font-semibold uppercase tracking-wider text-primary">
                  Inventario
                </p>
                <h2
                  id="almacen-form-title"
                  className="mt-1 text-xl font-bold text-foreground"
                >
                  {formMode === "create" ? "Nuevo almacén" : "Editar almacén"}
                </h2>
              </div>
              <button
                type="button"
                className="grid size-9 place-items-center rounded-lg text-muted-foreground transition hover:bg-muted hover:text-foreground"
                onClick={closeForm}
                aria-label="Cerrar"
              >
                <FiX aria-hidden="true" />
              </button>
            </div>

            <div className="mt-6 space-y-4">
              <label className="block">
                <span className="mb-2 block text-sm font-medium text-foreground">
                  Nombre
                </span>
                <input
                  autoFocus
                  type="text"
                  value={description}
                  onChange={(event) => setDescription(event.target.value)}
                  maxLength={50}
                  placeholder="Ej. Almacén principal"
                  className="h-11 w-full rounded-xl border border-border bg-background px-3 text-sm outline-none transition focus:border-primary focus:ring-2 focus:ring-primary/15"
                  aria-describedby="almacen-form-error"
                />
                <span className="mt-1.5 block text-right text-xs text-muted-foreground">
                  {description.length}/50
                </span>
              </label>

              {formMode === "edit" ? (
                <label className="block">
                  <span className="mb-2 block text-sm font-medium text-foreground">
                    Estado
                  </span>
                  <select
                    value={status}
                    onChange={(event) => setStatus(Number(event.target.value))}
                    className="h-11 w-full rounded-xl border border-border bg-background px-3 text-sm outline-none transition focus:border-primary focus:ring-2 focus:ring-primary/15"
                  >
                    <option value={0}>Activo</option>
                    <option value={1}>Inactivo</option>
                  </select>
                </label>
              ) : null}

              {validationError || error ? (
                <p
                  id="almacen-form-error"
                  className="rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive"
                  role="alert"
                >
                  {validationError ?? error}
                </p>
              ) : null}
            </div>

            <div className="mt-6 flex justify-end gap-3">
              <button
                type="button"
                className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium text-foreground transition hover:bg-muted"
                onClick={closeForm}
                disabled={saving}
              >
                Cancelar
              </button>
              <Access capability="modify"><button
                type="submit"
                className="inline-flex items-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground transition hover:opacity-90 disabled:cursor-not-allowed disabled:opacity-60"
                disabled={saving}
              >
                {formMode === "create" ? (
                  <FiPlus aria-hidden="true" />
                ) : (
                  <FiEdit2 aria-hidden="true" />
                )}
                {saving
                  ? "Guardando..."
                  : formMode === "create"
                    ? "Crear almacén"
                    : "Guardar cambios"}
              </button></Access>
            </div>
          </form>
        </div>
      ) : null}

      {deleteTarget ? (
        <div className="fixed inset-0 z-50 grid place-items-center bg-slate-950/45 p-4 backdrop-blur-[2px]">
          <div
            className="w-full max-w-sm rounded-2xl border border-border bg-card p-6 shadow-2xl"
            role="alertdialog"
            aria-modal="true"
            aria-labelledby="delete-almacen-title"
          >
            <div className="grid size-11 place-items-center rounded-xl bg-red-50 text-destructive">
              <FiTrash2 className="size-5" aria-hidden="true" />
            </div>
            <h2
              id="delete-almacen-title"
              className="mt-4 text-xl font-bold text-foreground"
            >
              Eliminar almacén
            </h2>
            <p className="mt-2 text-sm leading-6 text-muted-foreground">
              Se eliminará <strong>{deleteTarget.desAlm}</strong>. Esta acción no
              se puede deshacer.
            </p>

            {error ? (
              <p
                className="mt-4 rounded-xl bg-red-50 px-3 py-2.5 text-sm text-destructive"
                role="alert"
              >
                {error}
              </p>
            ) : null}

            <div className="mt-6 flex justify-end gap-3">
              <button
                type="button"
                className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium text-foreground transition hover:bg-muted"
                onClick={closeDelete}
                disabled={saving}
              >
                Cancelar
              </button>
              <Access capability="cancel"><button
                type="button"
                className="inline-flex items-center gap-2 rounded-xl bg-destructive px-4 py-2.5 text-sm font-semibold text-white transition hover:opacity-90 disabled:cursor-not-allowed disabled:opacity-60"
                onClick={() => void confirmDelete()}
                disabled={saving}
              >
                <FiTrash2 aria-hidden="true" />
                {saving ? "Eliminando..." : "Eliminar"}
              </button></Access>
            </div>
          </div>
        </div>
      ) : null}
    </section>
  );
};

export default Index;
