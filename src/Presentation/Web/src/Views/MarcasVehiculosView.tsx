import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useState, type FormEvent, type MouseEvent } from "react";
import {
  FiEdit2,
  FiPlus,
  FiSearch,
  FiTag,
  FiTrash2,
  FiX,
} from "react-icons/fi";
import Pagination from "./clientes/Pagination";
import { PageHeader } from "@/components/ui/PageHeader";
import { useMarcaVehiculoStore } from "@/store/useMarcaVehiculoStore";
import type { MarcaVehiculo } from "@/Types/marcaVehiculo";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { useCardsLayout } from "@/components/ui/useCardsLayout";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";
import { errorParaAviso } from "@/store/errorCarga";

type FormMode = "create" | "edit" | null;
const PAGE_SIZE = 10;

function MarcasVehiculosView() {
  const marcas = useMarcaVehiculoStore((state) => state.marcas);
  const totalItems = useMarcaVehiculoStore((state) => state.totalItems);
  const totalPages = useMarcaVehiculoStore((state) => state.totalPages);
  const loading = useMarcaVehiculoStore((state) => state.loading);
  const saving = useMarcaVehiculoStore((state) => state.saving);
  const error = useMarcaVehiculoStore((state) => state.error);
  const errorDetalle = useMarcaVehiculoStore((state) => state.errorDetalle);
  const cards = useCardsLayout("md");
  const cargarMarcas = useMarcaVehiculoStore((state) => state.cargarMarcas);
  const crearMarca = useMarcaVehiculoStore((state) => state.crearMarca);
  const actualizarMarca = useMarcaVehiculoStore(
    (state) => state.actualizarMarca,
  );
  const eliminarMarca = useMarcaVehiculoStore((state) => state.eliminarMarca);
  const limpiarError = useMarcaVehiculoStore((state) => state.limpiarError);

  const [page, setPage] = useState(1);
  const [searchTerm, setSearchTerm] = useState("");
  const [activeSearch, setActiveSearch] = useState("");
  const [formMode, setFormMode] = useState<FormMode>(null);
  const [selectedMarca, setSelectedMarca] = useState<MarcaVehiculo | null>(
    null,
  );
  const [deleteTarget, setDeleteTarget] = useState<MarcaVehiculo | null>(null);
  const [description, setDescription] = useState("");
  const [status, setStatus] = useState(0);
  const [validationError, setValidationError] = useState<string | null>(null);

  useEffect(() => {
    void cargarMarcas(activeSearch, page, PAGE_SIZE);
  }, [activeSearch, cargarMarcas, page]);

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
    setSelectedMarca(null);
    setDescription("");
    setStatus(0);
    setValidationError(null);
    setFormMode("create");
  };

  const openEdit = (marca: MarcaVehiculo) => {
    limpiarError();
    setSelectedMarca(marca);
    setDescription(marca.desMar);
    setStatus(marca.nulo);
    setValidationError(null);
    setFormMode("edit");
  };

  const closeForm = () => {
    if (!saving) {
      setFormMode(null);
      setSelectedMarca(null);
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
    void cargarMarcas(activeSearch, page, PAGE_SIZE);
  };

  const submitForm = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const normalizedDescription = description.trim();
    if (!normalizedDescription) {
      setValidationError("Escribe el nombre de la marca.");
      return;
    }
    if (normalizedDescription.length > 100) {
      setValidationError("El nombre no puede exceder 100 caracteres.");
      return;
    }
    setValidationError(null);
    const success =
      formMode === "create"
        ? await crearMarca(normalizedDescription)
        : selectedMarca
          ? await actualizarMarca(
              selectedMarca.codMar,
              normalizedDescription,
              status,
            )
          : false;
    if (success) {
      setFormMode(null);
      setSelectedMarca(null);
      reload();
    }
  };

  const confirmDelete = async () => {
    if (!deleteTarget) return;
    const success = await eliminarMarca(deleteTarget.codMar);
    if (success) {
      setDeleteTarget(null);
      reload();
    }
  };

  return (
    <section
      className="space-y-4 [&_button:not(:disabled)]:cursor-pointer"
      aria-labelledby="marcas-vehiculos-title"
    >
      <PageHeader
        id="marcas-vehiculos-title"
        context="Inventario · Vehículos"
        title="Marcas de vehículos"
        description="Administra las marcas disponibles para el catálogo vehicular."
        action={
          <Access capability="create"><button
            type="button"
            onClick={openCreate}
            className="inline-flex items-center justify-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground shadow-sm transition hover:opacity-90 pointer-coarse:min-h-11"
          >
            <FiPlus className="size-4" aria-hidden="true" /> Nueva marca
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
              <span className="sr-only">Buscar marca de vehículo</span>
              <FiSearch
                className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
                aria-hidden="true"
              />
              <input
                type="text"
                value={searchTerm}
                onChange={(event) => setSearchTerm(event.target.value)}
                placeholder="Nombre o código"
                className="h-10 w-full rounded-xl border border-border bg-background pl-10 pr-3 text-sm outline-none focus:border-primary focus:ring-2 focus:ring-primary/15"
              />
            </label>
            {searchTerm || activeSearch ? (
              <button
                type="button"
                onClick={clearSearch}
                className="grid size-10 shrink-0 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-xl border border-border text-muted-foreground hover:bg-muted"
                aria-label="Limpiar búsqueda"
              >
                <FiX aria-hidden="true" />
              </button>
            ) : null}
            <button
              type="submit"
              disabled={loading}
              className="grid size-10 shrink-0 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-xl bg-primary text-primary-foreground disabled:opacity-60"
              aria-label="Buscar marca"
            >
              <FiSearch aria-hidden="true" />
            </button>
          </form>
          <p className="shrink-0 text-sm text-muted-foreground">
            <span className="font-semibold text-foreground">{totalItems}</span>{" "}
            {activeSearch ? "resultados" : "registradas"}
          </p>
        </div>
        {error && formMode === null && deleteTarget === null ? (
          <ErrorNotice className="m-4" error={errorParaAviso(error, errorDetalle)} onRetry={() => void cargarMarcas(activeSearch, page, PAGE_SIZE)} retrying={loading} />
        ) : null}
        {loading ? (
          <ListSkeleton rows={5} label="Cargando marcas..." />
        ) : marcas.length === 0 ? (
          <div className="flex min-h-56 flex-col items-center justify-center gap-3 text-center">
            <FiTag className="size-6 text-muted-foreground" />
            <p className="font-semibold text-foreground">
              {activeSearch
                ? "No encontramos marcas"
                : "No hay marcas registradas"}
            </p>
          </div>
        ) : (
          <ResponsiveTable cardsBelow="md" wrapperClassName="overflow-x-auto" className="w-full text-left text-[13px]">
              <thead className="border-b border-border bg-muted/50 text-xs uppercase tracking-wider text-muted-foreground">
                <tr>
                  <th className="px-4 py-3 font-semibold">Código</th>
                  <th className="px-4 py-3 font-semibold">Marca</th>
                  <th className="px-4 py-3 font-semibold">Estado</th>
                  <th className="px-4 py-3 text-right font-semibold">
                    Acciones
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {marcas.map((marca) => (
                  <tr key={marca.codMar} className="hover:bg-muted/30">
                    <td data-card="hide" className="px-4 py-3 font-mono text-xs text-muted-foreground">
                      {marca.codMar}
                    </td>
                    <td data-card="title" className="px-4 py-3 font-medium text-foreground">{cards ? <span className="mr-1.5 font-mono text-xs font-normal text-muted-foreground">{marca.codMar}</span> : null}
                      {marca.desMar}
                    </td>
                    <td className="px-4 py-3">
                      <span className="inline-flex items-center gap-2 rounded-full bg-emerald-50 px-2.5 py-1 text-xs font-medium text-emerald-700">
                        <span
                          className="size-1.5 rounded-full bg-emerald-500"
                          aria-hidden="true"
                        />
                        Activo
                      </span>
                    </td>
                    <td className="px-4 py-3">
                      <div className="flex justify-end gap-2">
                        <Access capability="modify"><button
                          type="button"
                          onClick={() => openEdit(marca)}
                          className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg border border-border text-muted-foreground hover:border-primary/30 hover:text-primary"
                          aria-label={`Editar ${marca.desMar}`}
                        >
                          <FiEdit2 aria-hidden="true" />
                        </button></Access>
                        <Access capability="cancel"><button
                          type="button"
                          onClick={() => {
                            limpiarError();
                            setDeleteTarget(marca);
                          }}
                          className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg border border-border text-muted-foreground hover:border-red-200 hover:text-destructive"
                          aria-label={`Eliminar ${marca.desMar}`}
                        >
                          <FiTrash2 aria-hidden="true" />
                        </button></Access>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </ResponsiveTable>
        )}
        <Pagination
          page={page}
          totalPages={totalPages || 1}
          totalItems={totalItems}
          currentItems={marcas.length}
          cargando={loading}
          onPageChange={setPage}
          countLabel="marcas"
        />
      </div>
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
            aria-labelledby="marca-vehiculo-form-title"
          >
            <div className="flex items-start justify-between gap-4">
              <div>
                <p className="text-xs font-semibold uppercase tracking-wider text-primary">
                  Vehículos
                </p>
                <h2
                  id="marca-vehiculo-form-title"
                  className="mt-1 text-xl font-bold text-foreground"
                >
                  {formMode === "create" ? "Nueva marca" : "Editar marca"}
                </h2>
              </div>
              <button
                type="button"
                onClick={closeForm}
                className="grid size-9 place-items-center active:opacity-80 pointer-coarse:size-11 rounded-lg text-muted-foreground hover:bg-muted"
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
                  maxLength={100}
                  placeholder="Ej. Toyota"
                  className="h-11 w-full rounded-xl border border-border bg-background px-3 text-sm outline-none focus:border-primary focus:ring-2 focus:ring-primary/15"
                />
                <span className="mt-1.5 block text-right text-xs text-muted-foreground">
                  {description.length}/100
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
                    className="h-11 w-full rounded-xl border border-border bg-background px-3 text-sm"
                  >
                    <option value={0}>Activo</option>
                    <option value={1}>Inactivo</option>
                  </select>
                </label>
              ) : null}
              {validationError || error ? (
                <p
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
                onClick={closeForm}
                disabled={saving}
                className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium hover:bg-muted"
              >
                Cancelar
              </button>
              <Access capability="modify"><button
                type="submit"
                disabled={saving}
                className="inline-flex items-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground disabled:opacity-60"
              >
                {saving
                  ? "Guardando..."
                  : formMode === "create"
                    ? "Crear marca"
                    : "Guardar cambios"}
              </button></Access>
            </div>
          </form>
        </div>
      ) : null}
      {deleteTarget ? (
        <div className="fixed inset-0 z-50 grid place-items-center bg-slate-950/45 p-4">
          <div
            className="w-full max-w-sm rounded-2xl border border-border bg-card p-6 shadow-2xl"
            role="alertdialog"
            aria-modal="true"
            aria-labelledby="delete-marca-vehiculo-title"
          >
            <h2
              id="delete-marca-vehiculo-title"
              className="text-xl font-bold text-foreground"
            >
              Eliminar marca
            </h2>
            <p className="mt-2 text-sm leading-6 text-muted-foreground">
              La marca <strong>{deleteTarget.desMar}</strong> se marcará como
              inactiva.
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
                onClick={closeDelete}
                disabled={saving}
                className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium hover:bg-muted"
              >
                Cancelar
              </button>
              <Access capability="cancel"><button
                type="button"
                onClick={() => void confirmDelete()}
                disabled={saving}
                className="inline-flex items-center gap-2 rounded-xl bg-destructive px-4 py-2.5 text-sm font-semibold text-white disabled:opacity-60"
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
}

export default MarcasVehiculosView;
