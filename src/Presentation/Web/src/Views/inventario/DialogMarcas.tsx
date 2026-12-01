import { useEffect, useState, type RefObject } from "react";
import { FiSearch, FiTag } from "react-icons/fi";

import { AppDialog } from "@/components/ui/AppDialog";
import Pagination from "../clientes/Pagination";

import { useMarcaStore } from "../../store/useMarcaStore";

interface DialogMarcaProps {
  dialogRef: RefObject<HTMLDialogElement | null>;
  onClose: () => void;
  onSelect?: (codigo: number, descripcion: string) => void;
}

function DialogMarcas({ dialogRef, onClose, onSelect }: DialogMarcaProps) {
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");

  const pageSize = 10;

  const getAllMarcas = useMarcaStore((state) => state.getAllMarcas);
  const marcas = useMarcaStore((state) => state.marcas);
  const totalItems = useMarcaStore((state) => state.totalItems);
  const totalPages = useMarcaStore((state) => state.totalPages);
  const cargando = useMarcaStore((state) => state.isLoading);
  useEffect(() => {
    void getAllMarcas(search, page, pageSize);
  }, [page, search, getAllMarcas]);

  return (
    <AppDialog
      dialogRef={dialogRef}
      onClose={onClose}
      size="md"
      tone="info"
      icon={<FiTag />}
      title="Seleccionar marca"
      description={onSelect ? "Haz clic en una marca para asignarla." : "Catálogo de marcas."}
    >
      <div className="-m-5">
        <div className="border-b border-border p-4">
          <label className="relative block">
            <span className="sr-only">Buscar marca</span>
            <FiSearch
              className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
              aria-hidden="true"
            />
            <input
              type="text"
              value={search}
              placeholder="Buscar marca..."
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
              <th scope="col">Marca</th>
              <th scope="col">Estado</th>
            </tr>
          </thead>
          <tbody>
            {marcas.map((marca) => (
              <tr
                key={marca.codMar}
                className={onSelect ? "cursor-pointer hover:bg-sky-50!" : ""}
                onClick={() => onSelect?.(marca.codMar, marca.desMar)}
              >
                <td className="font-mono text-xs text-muted-foreground">
                  {marca.codMar}
                </td>
                <td className="font-medium text-foreground">{marca.desMar}</td>
                <td>
                  <span
                    className={`badge ${marca.nulo === 0 ? "badge-success" : "badge-neutral"}`}
                  >
                    {marca.nulo === 0 ? "Activo" : "Inactivo"}
                  </span>
                </td>
              </tr>
            ))}
            {marcas.length === 0 && (
              <tr>
                <td colSpan={3} className="py-10 text-center text-muted-foreground">
                  {cargando ? "Cargando..." : "No hay marcas para mostrar."}
                </td>
              </tr>
            )}
          </tbody>
        </table>
        <Pagination
          page={page}
          totalPages={totalPages || 1}
          totalItems={totalItems}
          currentItems={marcas.length}
          cargando={cargando}
          onPageChange={setPage}
          countLabel="marcas"
        />
      </div>
    </AppDialog>
  );
}

export default DialogMarcas;
