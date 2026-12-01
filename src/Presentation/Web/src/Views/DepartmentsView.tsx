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
import { useDepartmentStore } from "@/store/useDepartmentStore";
import DepartmentForm from "./inventario/DepartmentForm";
import type { Departamento } from "@/api/Departments";

function DepartmentsView() {
  const [page, setPage] = useState(1);
  const [codDep, setCodDep] = useState<number | null>(null);
  const [search, setSearch] = useState("");

  // Departamento que estamos editando
  const [selectedDepartment, setSelectedDepartment] =
    useState<Departamento | null>(null);

  const dialogRef = useRef<HTMLDialogElement>(null);
  const dialogRefEdit = useRef<HTMLDialogElement>(null);

  const pageSize = 10;

  const getAllDep = useDepartmentStore((state) => state.getAllDep);
  const departments = useDepartmentStore((state) => state.departments);
  const error = useDepartmentStore((state) => state.error);
  const errorDetalle = useDepartmentStore((state) => state.errorDetalle);
  const cargando = useDepartmentStore((state) => state.isLoading);
  const cards = useCardsLayout("md");

  const items = departments?.items ?? [];

  useEffect(() => {
    void getAllDep(search, page, pageSize);
  }, [page, search, getAllDep]);

  // Abrir formulario para editar
  const onEdit = (department: Departamento | null) => {
    setSelectedDepartment(department);
    dialogRefEdit.current?.showModal();
  };

  // Abrir formulario para eliminar
  const onOpen = (id: number) => {
    setCodDep(id);
    dialogRef.current?.showModal();
  };

  const onClose = () => {
    dialogRef.current?.close();
  };

  const onCloseEdit = () => {
    dialogRefEdit.current?.close();
    setSelectedDepartment(null);
  };

  return (
    <>
      {/* FORMULARIO DE CREAR / EDITAR */}
      <DepartmentForm
        dialogRefEdit={dialogRefEdit}
        onClose={onCloseEdit}
        onEdit={selectedDepartment}
      />

      {/* DIALOGO DE ELIMINAR */}
      <DialogDeleteClient
        ChoosenId={codDep}
        dialogRef={dialogRef}
        onClose={onClose}
      />

      <EntityPage
        context="Inventario"
        title="Departamentos"
        description="Organiza los productos por áreas y categorías operativas."
        count={departments?.totalItems ?? 0}
        countLabel="registrados"
        search={search}
        searchPlaceholder="Buscar departamento por nombre..."
        onSearch={(value) => {
          setSearch(value);
          setPage(1);
        }}
        footer={
          <Pagination
            page={page}
            totalPages={departments?.totalPages ?? 1}
            totalItems={departments?.totalItems ?? 0}
            currentItems={items.length}
            cargando={cargando}
            onPageChange={setPage}
            countLabel="departamentos"
          />
        }
      >
        <div className="flex justify-end border-b border-border px-4 py-3"><Access capability="create"><button type="button" className="btn btn-primary btn-sm" onClick={() => onEdit(null)}><FiPlus aria-hidden="true" />Agregar nuevo</button></Access></div>
        {error ? (
          <ErrorNotice className="m-4" error={errorParaAviso(error, errorDetalle)} onRetry={() => void getAllDep(search, page, pageSize)} retrying={cargando} />
        ) : cargando ? (
          <ListSkeleton rows={5} label="Cargando departamentos..." />
        ) : items.length === 0 ? (
          <p className="px-6 py-16 text-center text-sm text-muted-foreground">
            No hay departamentos para mostrar.
          </p>
        ) : (
          <ResponsiveTable wrapperClassName="" className="text-[13px]">
            <thead>
              <tr>
                <th scope="col">Código</th>
                <th scope="col">Departamento</th>
                <th scope="col">Estado</th>
                <th className="text-right" scope="col">
                  Acciones
                </th>
              </tr>
            </thead>

            <tbody>
              {items.map((department) => (
                <tr key={department.codDep}>
                  <td data-card="hide" className="font-mono text-xs text-muted-foreground">
                    {department.codDep}
                  </td>

                  <td data-card="title" className="font-medium text-foreground">
                    {cards ? <span className="mr-1.5 font-mono text-xs font-normal text-muted-foreground">{department.codDep}</span> : null}{department.desDep}
                  </td>

                  <td>
                    <span
                      className={
                        department.nulo === 0
                          ? "text-emerald-700"
                          : "text-muted-foreground"
                      }
                    >
                      {department.nulo === 0 ? "Activo" : "Inactivo"}
                    </span>
                  </td>

                  <td>
                    <div className="flex justify-end gap-2">
                      {/* EDITAR */}
                      <Access capability="modify"><button
                        type="button"
                        className="grid size-9 place-items-center rounded-lg border active:bg-muted pointer-coarse:size-11 border-border text-muted-foreground transition hover:border-primary/30 hover:bg-primary/5 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
                        aria-label={`Editar ${department.desDep}`}
                        title="Editar"
                        onClick={() => onEdit(department)}
                      >
                        <FiEdit2 aria-hidden="true" />
                      </button></Access>

                      {/* ELIMINAR */}
                      <Access capability="cancel"><button
                        type="button"
                        className="grid size-9 place-items-center rounded-lg border active:bg-muted pointer-coarse:size-11 border-border text-muted-foreground transition hover:border-red-200 hover:bg-red-50 hover:text-destructive focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-destructive"
                        onClick={() => onOpen(department.codDep)}
                        aria-label={`Eliminar ${department.desDep}`}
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

export default DepartmentsView;
