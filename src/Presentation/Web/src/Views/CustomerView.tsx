import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useRef, useState } from "react";
import { FaUserPlus } from "react-icons/fa";
import { EntityPage } from "@/components/ui/EntityPage";
import ViewClientTable, { ViewClientTableReloadNotice } from "./clientes/ViewClientTable";
import DialogDeleteClient from "./clientes/DialogDelete";
import CustomerDialog from "./clientes/CustomerDialog";
import Pagination from "./clientes/Pagination";
import { useClientStore } from "@/store/useClientStore";

function CustomerView() {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const dialogRefEdit = useRef<HTMLDialogElement>(null);
  const [customerId, setCustomerId] = useState<number | null>(null);
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);

  const clientes = useClientStore((state) => state.clientes);
  const cargando = useClientStore((state) => state.cargando);
  const cargarCustomer = useClientStore((state) => state.cargarCustomer);
  // QA-UI-042: `page` es la página pedida; la que se muestra es la última que cargó bien
  // (clientes.page). Si falla el paso a otra página, el paginador no se adelanta a las filas, y
  // Reintentar vuelve a pedir la página que falló.
  const paginaMostrada = clientes?.page ?? page;

  useEffect(() => {
    void cargarCustomer(search, page, 10);
  }, [search, page, cargarCustomer]);

  const openDeleteDialog = (id: number) => {
    setCustomerId(id);
    dialogRef.current?.showModal();
  };

  const closeDeleteDialog = () => {
    dialogRef.current?.close();
    setCustomerId(null);
  };

  const openEditDialog = (id: number) => {
    setCustomerId(id);
    dialogRefEdit.current?.showModal();
  };

  const closeEditDialog = () => {
    dialogRefEdit.current?.close();
    setCustomerId(null);
  };

  const openNewCustomerDialog = () => {
    setCustomerId(null);
    dialogRefEdit.current?.showModal();
  };

  return (
    <>
      <DialogDeleteClient
        dialogRef={dialogRef}
        onClose={closeDeleteDialog}
        ChoosenId={customerId}
      />
      <CustomerDialog
        customerId={customerId}
        dialogRef={dialogRefEdit}
        onClose={closeEditDialog}
      />

      <EntityPage
        context="Comercial"
        title="Clientes"
        compactTitle
        description="Consulta y administra las cuentas de tus clientes."
        count={clientes ? clientes.totalItems : cargando ? null : 0}
        countLabel="registrados"
        search={search}
        searchPlaceholder="Buscar por nombre, ID o ciudad..."
        onSearch={(value) => {
          setSearch(value);
          setPage(1);
        }}
        action={
          <Access capability="create"><button
            type="button"
            className="inline-flex items-center justify-center gap-2 rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground shadow-sm transition hover:opacity-90 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2"
            onClick={openNewCustomerDialog}
          >
            <FaUserPlus aria-hidden="true" />
            Nuevo cliente
          </button></Access>
        }
        footer={
          <>
          {/* El aviso de recarga fallida va junto al paginador, donde está el usuario (QA-UI-042). */}
          <ViewClientTableReloadNotice onRetry={() => void cargarCustomer(search, page, 10)} />
          <Pagination
            page={paginaMostrada}
            totalPages={clientes?.totalPages ?? 1}
            totalItems={clientes?.totalItems ?? 0}
            currentItems={clientes?.items.length ?? 0}
            cargando={cargando}
            onPageChange={setPage}
            countLabel="clientes"
          />
          </>
        }
      >
        <ViewClientTable onOpen={openDeleteDialog} onEdit={openEditDialog} onRetry={() => void cargarCustomer(search, page, 10)} />
      </EntityPage>
    </>
  );
}

export default CustomerView;
