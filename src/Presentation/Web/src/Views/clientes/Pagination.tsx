import { FiChevronLeft, FiChevronRight } from "react-icons/fi";

interface PaginationProps {
  page: number;
  totalPages: number;
  totalItems: number;
  currentItems: number;
  cargando: boolean;
  onPageChange: (page: number) => void;
  countLabel?: string;
}

function Pagination({
  page,
  totalPages,
  totalItems,
  currentItems,
  cargando,
  onPageChange,
  countLabel = "registros",
}: PaginationProps) {
  return (
    <footer className="flex flex-col gap-3 border-t border-border px-5 py-4 text-xs text-muted-foreground sm:flex-row sm:items-center sm:justify-between sm:px-6">
      {/* Mientras carga no se muestra «0 de 0» (estado vacío falso, QA-UI-018). */}
      <span aria-live="polite">
        {cargando ? (
          `Cargando ${countLabel}...`
        ) : (
          <>
            Mostrando{" "}
            <strong className="font-semibold text-foreground">
              {currentItems}
            </strong>{" "}
            de {totalItems} {countLabel}
          </>
        )}
      </span>

      <div className="flex items-center gap-3">
        <span>
          Página {page} de {totalPages}
        </span>

        <div className="flex gap-1">
          <button
            type="button"
            className="grid size-8 place-items-center rounded-lg border border-border transition hover:bg-muted active:bg-muted disabled:cursor-not-allowed disabled:opacity-40 pointer-coarse:size-11"
            disabled={page <= 1 || cargando}
            onClick={() => onPageChange(page - 1)}
            aria-label="Página anterior"
          >
            <FiChevronLeft />
          </button>

          <button
            type="button"
            className="grid size-8 place-items-center rounded-lg border border-border transition hover:bg-muted active:bg-muted disabled:cursor-not-allowed disabled:opacity-40 pointer-coarse:size-11"
            disabled={page >= totalPages || cargando}
            onClick={() => onPageChange(page + 1)}
            aria-label="Página siguiente"
          >
            <FiChevronRight />
          </button>
        </div>
      </div>
    </footer>
  );
}

export default Pagination;
