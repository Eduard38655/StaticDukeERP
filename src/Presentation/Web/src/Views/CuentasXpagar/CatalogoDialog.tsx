import { Access } from "@/modules/security/PermissionAccess";
import type { ReactNode } from "react";
import { FiPlus, FiSearch } from "react-icons/fi";
import { AppDialog, type TonoDialogo } from "@/components/ui/AppDialog";
import Pagination from "../clientes/Pagination";

interface CatalogoDialogProps {
  title: string;
  description: string;
  icon: ReactNode;
  tone?: TonoDialogo;
  search: string;
  searchPlaceholder: string;
  onSearch: (value: string) => void;
  onAdd: () => void;
  addDisabled?: boolean;
  columns: string[];
  isEmpty: boolean;
  cargando: boolean;
  page: number;
  totalPages: number;
  totalItems: number;
  currentItems: number;
  countLabel: string;
  onPageChange: (page: number) => void;
  onClose: () => void;
  children: ReactNode;
}

// Diálogo de catálogo de CxP: búsqueda, alta en línea, tabla y paginación.
function CatalogoDialog({
  title,
  description,
  icon,
  tone = "info",
  search,
  searchPlaceholder,
  onSearch,
  onAdd,
  addDisabled = false,
  columns,
  isEmpty,
  cargando,
  page,
  totalPages,
  totalItems,
  currentItems,
  countLabel,
  onPageChange,
  onClose,
  children,
}: CatalogoDialogProps) {
  return (
    <AppDialog
      open
      size="lg"
      tone={tone}
      icon={icon}
      title={title}
      description={description}
      onClose={onClose}
    >
      <div className="-m-5 flex flex-col">
        <div className="flex flex-col gap-3 border-b border-border p-4 sm:flex-row sm:items-center sm:justify-between">
          <label className="relative block w-full max-w-sm">
            <span className="sr-only">{searchPlaceholder}</span>
            <FiSearch
              className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
              aria-hidden="true"
            />
            <input
              type="text"
              value={search}
              placeholder={searchPlaceholder}
              onChange={(event) => onSearch(event.target.value)}
              className="h-10! min-h-0! w-full pl-9! text-sm"
            />
          </label>
          <Access capability="create"><button
            type="button"
            className="btn btn-primary btn-sm"
            onClick={onAdd}
            disabled={addDisabled}
          >
            <FiPlus aria-hidden="true" />
            Agregar nuevo
          </button></Access>
        </div>

        <div className="overflow-x-auto">
          <table className="text-[13px] [&_td_input]:min-h-9! [&_td_input]:py-1.5! [&_td_select]:min-h-9! [&_td_select]:py-1.5!">
            <thead>
              <tr>
                {columns.map((columna, indice) => (
                  <th
                    key={columna}
                    scope="col"
                    className={indice === columns.length - 1 ? "text-right" : ""}
                  >
                    {columna}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {children}
              {isEmpty && (
                <tr>
                  <td
                    colSpan={columns.length}
                    className="py-10 text-center text-sm text-muted-foreground"
                  >
                    {cargando ? "Cargando..." : "No hay registros para mostrar."}
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>

        <Pagination
          page={page}
          totalPages={totalPages}
          totalItems={totalItems}
          currentItems={currentItems}
          cargando={cargando}
          onPageChange={onPageChange}
          countLabel={countLabel}
        />
      </div>
    </AppDialog>
  );
}

export default CatalogoDialog;
