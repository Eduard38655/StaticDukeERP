import { Access } from "@/modules/security/PermissionAccess";
import { useClientStore } from "@/store/useClientStore";
import { useEmployeeStore } from "@/store/useEmployeeStore";
import { useInventoryStore } from "@/store/useInventoryStore";
import { useUnitStore } from "@/store/useUnitStore";
import { useDepartmentStore } from "@/store/useDepartmentStore";
import { useMarcaStore } from "@/store/useMarcaStore";

import { useLocation } from "react-router-dom";
import { FiAlertTriangle, FiTrash2, FiX } from "react-icons/fi";
import type { RefObject } from "react";
import { useState } from "react";

interface DialogDeleteProps {
  dialogRef: RefObject<HTMLDialogElement | null>;
  onClose: () => void;
  ChoosenId: number | null;
}

function DialogDeleteClient({
  dialogRef,
  onClose,
  ChoosenId,
}: DialogDeleteProps) {
  const [error, setError] = useState<string | null>(null);
  const location = useLocation();
  const deleteCustomer = useClientStore((state) => state.eliminarCliente);
  const deleteUser = useEmployeeStore((state) => state.deleteUser);
  const deleteProduct = useInventoryStore((state) => state.deleteProduct);
  const deleteUnit = useUnitStore((state) => state.deleteUnidad);
  const deleteDepartment = useDepartmentStore(
    (state) => state.deleteDepartment,
  );
  const deleteMarca = useMarcaStore((state) => state.deleteMarca);
  const takeDecision = async () => {
    if (ChoosenId === null) return;

    setError(null);

    try {
      if (
        location.pathname === "/clientes" ||
        location.pathname === "/cliente"
      ) {
        await deleteCustomer(ChoosenId);
      } else if (
        location.pathname === "/empleados" ||
        location.pathname === "/nomina"
      ) {
        await deleteUser(ChoosenId);
      } else if (location.pathname === "/inventario") {
        await deleteProduct(ChoosenId);
      } else if (location.pathname === "/unidades") {
        await deleteUnit(ChoosenId);
      } else if (location.pathname === "/departamentos") {
        await deleteDepartment(ChoosenId);
      } else if (location.pathname === "/marcas") {
        const deleted = await deleteMarca(ChoosenId);
        if (!deleted) {
          throw new Error("No se pudo eliminar la marca.");
        }
      }

      onClose();
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "No se pudo eliminar el registro.",
      );
    }
  };

  return (
    <dialog
      ref={dialogRef}
      className="w-[min(100%-2rem,28rem)] rounded-2xl border border-border bg-card p-0 text-foreground shadow-2xl backdrop:bg-slate-950/45"
    >
      <div className="p-6">
        <div className="flex items-start justify-between gap-4">
          <div className="grid size-11 place-items-center rounded-xl bg-red-50 text-destructive">
            <FiAlertTriangle className="size-5" aria-hidden="true" />
          </div>
          <button
            type="button"
            className="grid size-9 place-items-center rounded-lg text-muted-foreground transition hover:bg-muted hover:text-foreground"
            onClick={onClose}
            aria-label="Cerrar"
          >
            <FiX aria-hidden="true" />
          </button>
        </div>

        <h2 className="mt-4 text-xl font-bold text-foreground">
          Eliminar registro
        </h2>
        <p className="mt-2 text-sm leading-6 text-muted-foreground">
          Esta acción no se puede deshacer. ¿Deseas continuar?
        </p>
        {error ? (
          <p className="mt-3 text-sm text-destructive" role="alert">
            {error}
          </p>
        ) : null}

        <div className="mt-6 flex justify-end gap-3">
          <button
            type="button"
            className="rounded-xl border border-border px-4 py-2.5 text-sm font-medium transition hover:bg-muted"
            onClick={onClose}
          >
            Cancelar
          </button>
          <Access capability="cancel"><button
            type="button"
            className="inline-flex items-center gap-2 rounded-xl bg-destructive px-4 py-2.5 text-sm font-semibold text-white transition hover:opacity-90"
            onClick={() => void takeDecision()}
            disabled={ChoosenId === null}
          >
            <FiTrash2 aria-hidden="true" />
            Eliminar
          </button></Access>
        </div>
      </div>
    </dialog>
  );
}

export default DialogDeleteClient;
