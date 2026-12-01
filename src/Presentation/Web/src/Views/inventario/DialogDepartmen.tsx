import { useEffect, useState, type RefObject } from "react";
import { FiGrid, FiSearch } from "react-icons/fi";

import { AppDialog } from "@/components/ui/AppDialog";
import Pagination from "../clientes/Pagination";

import { useDepartmentStore } from "../../store/useDepartmentStore";

interface DialogDepartmentProps {
  dialogRef: RefObject<HTMLDialogElement | null>;
  onClose: () => void;
  onSelect?: (codigo: number, descripcion: string) => void;
}

function DialogDepartment({
  dialogRef,
  onClose,
  onSelect,
}: DialogDepartmentProps) {
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");

  const pageSize = 10;

  const getAllDep = useDepartmentStore((state) => state.getAllDep);
  const departments = useDepartmentStore((state) => state.departments);
  const cargando = useDepartmentStore((state) => state.isLoading);

  useEffect(() => {
    void getAllDep(search, page, pageSize);
  }, [page, search, getAllDep]);

  const items = departments?.items ?? [];

  return (
    <AppDialog
      dialogRef={dialogRef}
      onClose={onClose}
      size="md"
      tone="success"
      icon={<FiGrid />}
      title="Seleccionar departamento"
      description={
        onSelect
          ? "Haz clic en un departamento para asignarlo."
          : "Catálogo de departamentos."
      }
    >
      <div className="-m-5">
        <div className="border-b border-border p-4">
          <label className="relative block">
            <span className="sr-only">Buscar departamento</span>
            <FiSearch
              className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
              aria-hidden="true"
            />
            <input
              type="text"
              value={search}
              placeholder="Buscar departamento..."
              className="h-10! min-h-0! w-full pl-9! text-sm"
              onChange={(event) => {
                setSearch(event.target.value);
                setPage(1);
              }}
            />
          </label>
        </div>

        <table className="text-[13px]">
          <thead>
            <tr>
              <th scope="col">Código</th>
              <th scope="col">Departamento</th>
              <th scope="col">Estado</th>
            </tr>
          </thead>
          <tbody>
            {items.map((department) => (
              <tr
                key={department.codDep}
                className={onSelect ? "cursor-pointer hover:bg-emerald-50!" : ""}
                onClick={() => onSelect?.(department.codDep, department.desDep)}
              >
                <td className="font-mono text-xs text-muted-foreground">
                  {department.codDep}
                </td>
                <td className="font-medium text-foreground">
                  {department.desDep}
                </td>
                <td>
                  <span
                    className={`badge ${department.nulo === 0 ? "badge-success" : "badge-neutral"}`}
                  >
                    {department.nulo === 0 ? "Activo" : "Inactivo"}
                  </span>
                </td>
              </tr>
            ))}
            {items.length === 0 && (
              <tr>
                <td colSpan={3} className="py-10 text-center text-muted-foreground">
                  {cargando ? "Cargando..." : "No hay departamentos para mostrar."}
                </td>
              </tr>
            )}
          </tbody>
        </table>
        <Pagination
          page={page}
          totalPages={departments?.totalPages ?? 1}
          totalItems={departments?.totalItems ?? 0}
          currentItems={items.length}
          cargando={cargando}
          onPageChange={setPage}
          countLabel="departamentos"
        />
      </div>
    </AppDialog>
  );
}

export default DialogDepartment;
