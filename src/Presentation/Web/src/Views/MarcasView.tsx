import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useRef, useState } from "react";
import { FiEdit2, FiPlus, FiTrash2, FiX } from "react-icons/fi";
import { EntityPage } from "@/components/ui/EntityPage";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { useCardsLayout } from "@/components/ui/useCardsLayout";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";
import { errorParaAviso } from "@/store/errorCarga";
import Pagination from "./clientes/Pagination";
import DialogDeleteClient from "./clientes/DialogDelete";
import { useMarcaStore } from "@/store/useMarcaStore";
import type { Marca } from "@/api/Marcas";

function MarcasView() {
  const [page, setPage] = useState(1);
  const pageSize = 10;
  const [search, setSearch] = useState("");
  const [codMar, setCodMar] = useState<number | null>(null);
  const dialogRef = useRef<HTMLDialogElement>(null);
  const formRef = useRef<HTMLDialogElement>(null);
  const [selectedMarca, setSelectedMarca] = useState<Marca | null>(null);
  const [description, setDescription] = useState("");
  const [status, setStatus] = useState(0);
  const [saving, setSaving] = useState(false);

  const getAllMarcas = useMarcaStore((state) => state.getAllMarcas);
  const marcas = useMarcaStore((state) => state.marcas);
  const totalItems = useMarcaStore((state) => state.totalItems);
  const totalPages = useMarcaStore((state) => state.totalPages);
  const error = useMarcaStore((state) => state.error);
  const errorDetalle = useMarcaStore((state) => state.errorDetalle);
  const cargando = useMarcaStore((state) => state.isLoading);
  const cards = useCardsLayout("md");
  const createMarca = useMarcaStore((state) => state.createMarca);
  const updateMarca = useMarcaStore((state) => state.updateMarca);

  useEffect(() => {
    void getAllMarcas(search, page, pageSize);
  }, [page, search, getAllMarcas]);

  const onOpen = (id: number) => {
    setCodMar(id);
    dialogRef.current?.showModal();
  };

  const onClose = () => dialogRef.current?.close();

  const openCreate = () => {
    setSelectedMarca(null);
    setDescription("");
    setStatus(0);
    formRef.current?.showModal();
  };

  const openEdit = (marca: Marca) => {
    setSelectedMarca(marca);
    setDescription(marca.desMar);
    setStatus(marca.nulo);
    formRef.current?.showModal();
  };

  const closeForm = () => {
    if (!saving) formRef.current?.close();
  };

  const submitForm = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const normalizedDescription = description.trim();
    if (!normalizedDescription || normalizedDescription.length > 100) return;

    setSaving(true);
    const success = selectedMarca
      ? await updateMarca(selectedMarca.codMar, {
          desMar: normalizedDescription,
          nulo: status,
        })
      : await createMarca({ desMar: normalizedDescription, nulo: 0 });
    setSaving(false);

    if (success) {
      closeForm();
      void getAllMarcas(search, page, pageSize);
    }
  };

  return (
    <>
      <DialogDeleteClient
        ChoosenId={codMar}
        dialogRef={dialogRef}
        onClose={onClose}
      />
      <EntityPage
        context="Inventario"
        title="Marcas"
        description="Mantén un catálogo claro de las marcas de tus productos."
        count={totalItems}
        countLabel="registradas"
        search={search}
        searchPlaceholder="Buscar marca por nombre..."
        onSearch={(value) => {
          setSearch(value);
          setPage(1);
        }}
        action={
          <Access capability="create"><button
            type="button"
            onClick={openCreate}
            className="inline-flex items-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground"
          >
            <FiPlus aria-hidden="true" /> Nueva marca
          </button></Access>
        }
        footer={
          <Pagination
            page={page}
            totalPages={totalPages || 1}
            totalItems={totalItems}
            currentItems={marcas.length}
            cargando={cargando}
            onPageChange={setPage}
            countLabel="marcas"
          />
        }
      >
        {error ? (
          <ErrorNotice className="m-4" error={errorParaAviso(error, errorDetalle)} onRetry={() => void getAllMarcas(search, page, pageSize)} retrying={cargando} />
        ) : cargando ? (
          <ListSkeleton rows={5} label="Cargando marcas..." />
        ) : marcas.length === 0 ? (
          <p className="px-6 py-16 text-center text-sm text-muted-foreground">
            No hay marcas para mostrar.
          </p>
        ) : (
          <ResponsiveTable wrapperClassName="" className="text-[13px]">
            <thead>
              <tr>
                <th scope="col">Código</th>
                <th scope="col">Marca</th>
                <th scope="col">Estado</th>
                <th className="text-right" scope="col">
                  Acciones
                </th>
              </tr>
            </thead>
            <tbody>
              {marcas.map((marca) => (
                <tr key={marca.codMar}>
                  <td data-card="hide" className="font-mono text-xs text-muted-foreground">
                    {marca.codMar}
                  </td>
                  <td data-card="title" className="font-medium text-foreground">
                    {cards ? <span className="mr-1.5 font-mono text-xs font-normal text-muted-foreground">{marca.codMar}</span> : null}{marca.desMar}
                  </td>
                  <td>
                    <span
                      className={
                        marca.nulo === 0
                          ? "text-emerald-700"
                          : "text-muted-foreground"
                      }
                    >
                      {marca.nulo === 0 ? "Activo" : "Inactivo"}
                    </span>
                  </td>
                  <td>
                    <div className="flex justify-end gap-2">
                      <Access capability="modify"><button
                        type="button"
                        className="grid size-9 place-items-center rounded-lg border active:bg-muted pointer-coarse:size-11 border-border text-muted-foreground transition hover:border-primary/30 hover:bg-primary/5 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
                        aria-label={`Editar ${marca.desMar}`}
                        title="Editar"
                        onClick={() => openEdit(marca)}
                      >
                        <FiEdit2 aria-hidden="true" />
                      </button></Access>
                      <Access capability="cancel"><button
                        type="button"
                        className="grid size-9 place-items-center rounded-lg border active:bg-muted pointer-coarse:size-11 border-border text-muted-foreground transition hover:border-red-200 hover:bg-red-50 hover:text-destructive focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-destructive"
                        onClick={() => onOpen(marca.codMar)}
                        aria-label={`Eliminar ${marca.desMar}`}
                        title="Eliminar"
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
      </EntityPage>
      <dialog
        ref={formRef}
        className="w-[min(100%-2rem,28rem)] rounded-2xl border border-border bg-card p-6 text-foreground shadow-2xl"
      >
        <form onSubmit={(event) => void submitForm(event)}>
          <div className="flex items-start justify-between gap-4">
            <h2 className="text-xl font-bold">
              {selectedMarca ? "Editar marca" : "Nueva marca"}
            </h2>
            <button type="button" onClick={closeForm} aria-label="Cerrar">
              <FiX aria-hidden="true" />
            </button>
          </div>
          <label className="mt-6 block text-sm font-medium">
            Nombre
            <input
              className="mt-2 h-10 w-full rounded-xl border border-border bg-background px-3"
              value={description}
              onChange={(event) => setDescription(event.target.value)}
              maxLength={100}
              required
            />
          </label>
          {selectedMarca ? (
            <label className="mt-4 block text-sm font-medium">
              Estado
              <select
                className="mt-2 h-10 w-full rounded-xl border border-border bg-background px-3"
                value={status}
                onChange={(event) => setStatus(Number(event.target.value))}
              >
                <option value={0}>Activo</option>
                <option value={1}>Inactivo</option>
              </select>
            </label>
          ) : null}
          <div className="mt-6 flex justify-end gap-3">
            <button type="button" onClick={closeForm} disabled={saving}>
              Cancelar
            </button>
            <Access capability={["create", "modify"]}><button type="submit" disabled={saving}>
              {saving ? "Guardando..." : "Guardar"}
            </button></Access>
          </div>
        </form>
      </dialog>
    </>
  );
}

export default MarcasView;
