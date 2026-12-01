import { useState } from "react";
import { FiXCircle } from "react-icons/fi";
import { useAccess } from "@/modules/security/useAccess";
import { CancelDocumentDialog, Notice, buttonClass } from "./ProcessUi";

/** Anulación de factura (100 Cancelar o 7 Cancelar) con dbo.pa_inv_factura_cancelacion tal cual. */
export function InvoiceCancelAction({ number }: { number: string }) {
  const consult = useAccess(100, "cancel");
  const process = useAccess(7, "cancel");
  const [open, setOpen] = useState(false);
  const [done, setDone] = useState(false);
  if (!(consult || process)) return null;
  if (done) return <Notice tone="success">Factura {number} anulada.</Notice>;
  return <>
    <button type="button" className={buttonClass} onClick={() => setOpen(true)}><FiXCircle aria-hidden="true" />Anular factura</button>
    {open ? <CancelDocumentDialog kind="invoices" number={number} title="factura" onClose={() => setOpen(false)} onCanceled={() => { setOpen(false); setDone(true); }} /> : null}
  </>;
}
