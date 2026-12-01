import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useState } from "react";
import { FiFileText, FiPlus } from "react-icons/fi";
import { useNavigate } from "react-router-dom";
import { EntityPage } from "@/components/ui/EntityPage";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";
import { errorParaAviso } from "@/store/errorCarga";
import Pagination from "./clientes/Pagination";
import InventoryContentent from "./inventario/InventoryContent";
import { useInventoryStore } from "@/store/useInventoryStore";

function InventoryView() {
  const inventory = useInventoryStore((state) => state.inventory);
  const loading = useInventoryStore((state) => state.loading);
  const error = useInventoryStore((state) => state.error);
  const errorDetalle = useInventoryStore((state) => state.errorDetalle);
  const cargarInventory = useInventoryStore((state) => state.cargarInventory);
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const navigate = useNavigate();

  useEffect(() => {
    void cargarInventory(search, page, 10);
  }, [page, search, cargarInventory]);

  return (
    <EntityPage
      context="Inventario"
      title="Productos"
      description="Controla existencias, precios y datos comerciales de tus productos."
      count={inventory ? inventory.totalItems : loading ? null : 0}
      countLabel="registrados"
      search={search}
      searchPlaceholder="Buscar por nombre, código o SKU..."
      onSearch={(value) => {
        setSearch(value);
        setPage(1);
      }}
      action={
        <div className="flex flex-wrap gap-2">
          <button type="button" className="inline-flex items-center justify-center gap-2 rounded-xl border border-border bg-card px-4 py-2.5 text-sm font-semibold text-foreground shadow-sm transition hover:bg-muted focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary" onClick={() => navigate("/inventario/prefactura")}>
            <FiFileText aria-hidden="true" />
            Pre-factura
          </button>
          <Access capability="create"><button
            type="button"
            className="inline-flex items-center justify-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground shadow-sm transition hover:opacity-90 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2"
            onClick={() => navigate("/inventario/crear/0")}
          >
            <FiPlus aria-hidden="true" />
            Nuevo producto
          </button></Access>
        </div>
      }
      footer={
        <Pagination
          page={page}
          totalPages={inventory?.totalPages ?? 1}
          totalItems={inventory?.totalItems ?? 0}
          currentItems={inventory?.items.length ?? 0}
          cargando={loading}
          onPageChange={setPage}
          countLabel="productos"
        />
      }
    >
      {error ? (
        <ErrorNotice className="m-4" error={errorParaAviso(error, errorDetalle)} onRetry={() => void cargarInventory(search, page, 10)} retrying={loading} />
      ) : loading || !inventory ? (
        <ListSkeleton rows={6} label="Cargando productos..." />
      ) : (
        <InventoryContentent inventory={inventory} />
      )}
    </EntityPage>
  );
}

export default InventoryView;
