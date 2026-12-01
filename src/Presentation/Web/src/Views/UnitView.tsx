import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useRef, useState } from "react";
import { FiEdit2, FiPlus, FiTrash2 } from "react-icons/fi";
import { EntityPage } from "@/components/ui/EntityPage";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { useCardsLayout } from "@/components/ui/useCardsLayout";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";
import { errorParaAviso } from "@/store/errorCarga";
import Pagination from "./clientes/Pagination";
import DialogDeleteClient from "./clientes/DialogDelete";
import { useUnitStore } from "../store/useUnitStore";
import DialogUpdate from "../Views/inventario/DialogUnit";
import SaveItems from "./inventario/SaveItemsUnit";
import type { Unidad } from "@/api/Unidad";

function UnitView() {
  const [page, setPage] = useState(1);
  const [codUni, setCodUni] = useState<number | null>(null);
  const [search, setSearch] = useState("");
  const dialogRef = useRef<HTMLDialogElement>(null);
  const dialogRefEdit = useRef<HTMLDialogElement>(null);
  const dialogRefSave = useRef<HTMLDialogElement>(null);
  const pageSize = 10;

  const getAllUnit = useUnitStore((state) => state.getAllUnidades);
  const unidades = useUnitStore((state) => state.unidades);
  const totalItems = useUnitStore((state) => state.totalItems);
  const totalPages = useUnitStore((state) => state.totalPages);
  const error = useUnitStore((state) => state.error);
  const errorDetalle = useUnitStore((state) => state.errorDetalle);
  const cargando = useUnitStore((state) => state.isLoading);
  const cards = useCardsLayout("md");
  const [selected, setSelected] = useState<Unidad | null>(null);

  useEffect(() => {
    void getAllUnit(search, page, pageSize);
  }, [page, search, getAllUnit]);

  const onOpen = (id: number) => {
    setCodUni(id);
    dialogRef.current?.showModal();
  };

  const onClose = () => dialogRef.current?.close();
  const onCloseEdit = () => dialogRefEdit.current?.close();
  const onCloseSave = () => dialogRefSave.current?.close();

  function onEdit(unit: Unidad) {
    setSelected(unit);
    dialogRefEdit.current?.showModal();
  }

  function onSave() {
    dialogRefSave.current?.showModal();
  }

  return (
    <>
      <SaveItems dialogRefSave={dialogRefSave} onClose={onCloseSave} />
      <DialogDeleteClient
        ChoosenId={codUni}
        dialogRef={dialogRef}
        onClose={onClose}
      />
      <DialogUpdate
        item={selected}
        dialogRefEdit={dialogRefEdit}
        onClose={onCloseEdit}
      />

      <EntityPage
        context="Inventario"
        title="Unidades"
        description="Define las unidades de medida disponibles en tu inventario."
        count={totalItems}
        countLabel="registradas"
        search={search}
        searchPlaceholder="Buscar unidad por nombre..."
        onSearch={(value) => {
          setSearch(value);
          setPage(1);
        }}
        footer={
          <Pagination
            page={page}
            totalPages={totalPages || 1}
            totalItems={totalItems}
            currentItems={unidades.length}
            cargando={cargando}
            onPageChange={setPage}
            countLabel="unidades"
          />
        }
      >
        <div className="flex justify-end border-b border-border px-4 py-3"><Access capability="create"><button type="button" className="btn btn-primary btn-sm" onClick={onSave}><FiPlus aria-hidden="true" />Agregar</button></Access></div>
        {error ? (
          <ErrorNotice className="m-4" error={errorParaAviso(error, errorDetalle)} onRetry={() => void getAllUnit(search, page, pageSize)} retrying={cargando} />
        ) : cargando ? (
          <ListSkeleton rows={5} label="Cargando unidades..." />
        ) : unidades.length === 0 ? (
          <p className="px-6 py-16 text-center text-sm text-muted-foreground">
            No hay unidades para mostrar.
          </p>
        ) : (
          <ResponsiveTable wrapperClassName="" className="text-[13px]">
            <thead>
              <tr>
                <th scope="col">Código</th>
                <th scope="col">Unidad</th>
                <th scope="col">Abreviatura</th>
                <th scope="col">Estado</th>
                <th className="text-right" scope="col">
                  Acciones
                </th>
              </tr>
            </thead>
            <tbody>
              {unidades.map((unidad, index) => (
                <tr key={index}>
                  <td data-card="hide" className="font-mono text-xs text-muted-foreground">
                    {unidad.codUni}
                  </td>
                  <td data-card="title" className="font-medium text-foreground">
                    {cards ? <span className="mr-1.5 font-mono text-xs font-normal text-muted-foreground">{unidad.codUni}</span> : null}{unidad.desUni}
                  </td>
                  <td className="text-muted-foreground">{unidad.abrUni}</td>
                  <td>
                    <span
                      className={
                        unidad.nulo === 0
                          ? "text-emerald-700"
                          : "text-muted-foreground"
                      }
                    >
                      {unidad.nulo === 0 ? "Activo" : "Inactivo"}
                    </span>
                  </td>
                  <td>
                    <div className="flex justify-end gap-2">
                      <Access capability="modify"><button
                        type="button"
                        className="grid size-9 place-items-center rounded-lg border active:bg-muted pointer-coarse:size-11 border-border text-muted-foreground transition hover:border-primary/30 hover:bg-primary/5 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
                        aria-label={`Editar ${unidad.desUni}`}
                        title="Editar"
                        onClick={() => onEdit(unidad)}
                      >
                        <FiEdit2 aria-hidden="true" />
                      </button></Access>
                      <Access capability="cancel"><button
                        type="button"
                        className="grid size-9 place-items-center rounded-lg border active:bg-muted pointer-coarse:size-11 border-border text-muted-foreground transition hover:border-red-200 hover:bg-red-50 hover:text-destructive focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-destructive"
                        onClick={() => onOpen(unidad.codUni)}
                        aria-label={`Eliminar ${unidad.desUni}`}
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
    </>
  );
}

export default UnitView;
