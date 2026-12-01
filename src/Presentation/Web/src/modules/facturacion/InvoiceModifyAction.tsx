import { FiEdit2 } from "react-icons/fi";
import { useNavigate } from "react-router-dom";
import { useAccess } from "@/modules/security/useAccess";

/** Abre la factura en la pantalla de facturación general en modo modificación (permiso 7 Modificar). */
export function InvoiceModifyAction({ number, isWorkshop }: { number: string; isWorkshop: boolean }) {
  const canModify = useAccess(7, "modify");
  const navigate = useNavigate();
  if (!canModify || isWorkshop) return null;
  return <button type="button" onClick={() => navigate(`/inventario/factura-general?modificar=${encodeURIComponent(number)}`)}
    className="inline-flex items-center gap-2 rounded-xl border border-border bg-card px-3 py-2 text-sm font-medium text-foreground hover:bg-muted">
    <FiEdit2 aria-hidden="true" /> Modificar factura
  </button>;
}
