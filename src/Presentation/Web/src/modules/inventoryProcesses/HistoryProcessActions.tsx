import { useState } from "react";
import { Link } from "react-router-dom";
import { FiCornerUpLeft, FiEdit2, FiPackage, FiPlus, FiPrinter, FiXCircle } from "react-icons/fi";
import type { DocumentKind } from "@/modules/documentHistory/documentHistoryApi";
import { useAccess } from "@/modules/security/useAccess";
import { CancelDocumentDialog, buttonClass, primaryButtonClass } from "./ProcessUi";

const creation: Partial<Record<DocumentKind, { code: number; label: string; to: string }>> = {
  purchaseOrders: { code: 12, label: "Nueva orden", to: "/inventario/ordenes-compra/editor" },
  purchases: { code: 13, label: "Nueva compra", to: "/inventario/compras/editor" },
  purchaseReturns: { code: 14, label: "Nueva devolución", to: "/inventario/devoluciones-compra/editor" },
  openingInventory: { code: 15, label: "Nuevo inventario", to: "/inventario/inventario-inicial/editor" },
  cashReconciliation: { code: 101, label: "Nuevo cuadre", to: "/inventario/cuadre-caja/nuevo" },
};

/** Botón de alta en el encabezado del historial, visible solo con la capacidad Crear del proceso legacy. */
export function HistoryCreateAction({ kind }: { kind: DocumentKind }) {
  const config = creation[kind];
  const allowed = useAccess(config?.code ?? -1, "create");
  return config && allowed ? <Link to={config.to} className={primaryButtonClass}><FiPlus aria-hidden="true" />{config.label}</Link> : null;
}

const printable: Partial<Record<DocumentKind, [number, number]>> = { purchaseOrders: [12, 102], purchases: [13, 37], purchaseReturns: [14, 38] };

/** Acciones de proceso dentro del detalle del historial: modificar/recibir, devolver, anular e imprimir. */
export function HistoryDocumentActions({ kind, number, rawStatus, onChanged }: { kind: DocumentKind; number: string; rawStatus: number; onChanged: () => void }) {
  const [cancelling, setCancelling] = useState(false);
  const modifyOrder = useAccess(12, "modify");
  const createPurchase = useAccess(13, "create");
  const cancelPurchaseProcess = useAccess(13, "cancel");
  const cancelPurchaseConsult = useAccess(37, "cancel");
  const createReturn = useAccess(14, "create");
  const cancelReturnProcess = useAccess(14, "cancel");
  const cancelReturnConsult = useAccess(38, "cancel");
  const modifyOpening = useAccess(15, "modify");
  const [code, alternative] = printable[kind] ?? [-1, -1];
  const printProcess = useAccess(code, "print");
  const printConsult = useAccess(alternative, "print");
  const print = printProcess || printConsult;
  const cancelPurchase = cancelPurchaseProcess || cancelPurchaseConsult;
  const cancelReturn = cancelReturnProcess || cancelReturnConsult;
  const active = rawStatus === 0;
  const encoded = encodeURIComponent(number);
  const actions = [
    kind === "purchaseOrders" && active && modifyOrder ? <Link key="edit" className={buttonClass} to={`/inventario/ordenes-compra/editor?numero=${encoded}`}><FiEdit2 aria-hidden="true" />Modificar</Link> : null,
    kind === "purchaseOrders" && active && createPurchase ? <Link key="receive" className={buttonClass} to={`/inventario/compras/editor?orden=${encoded}`}><FiPackage aria-hidden="true" />Recibir en compra</Link> : null,
    kind === "purchases" && active && createReturn ? <Link key="return" className={buttonClass} to={`/inventario/devoluciones-compra/editor?compra=${encoded}`}><FiCornerUpLeft aria-hidden="true" />Devolver productos</Link> : null,
    (kind === "purchases" && active && cancelPurchase) || (kind === "purchaseReturns" && active && cancelReturn)
      ? <button key="cancel" type="button" className={buttonClass} onClick={() => setCancelling(true)}><FiXCircle aria-hidden="true" />Anular</button> : null,
    kind === "openingInventory" && modifyOpening ? <Link key="counts" className={buttonClass} to={`/inventario/inventario-inicial/editor?numero=${encoded}`}><FiEdit2 aria-hidden="true" />Conteo y procesamiento</Link> : null,
    printable[kind] && print ? <Link key="print" className={buttonClass} to={`/inventario/documento-compra/imprimir?tipo=${kind}&numero=${encoded}`}><FiPrinter aria-hidden="true" />Imprimir</Link> : null,
  ].filter(Boolean);
  if (!actions.length) return null;
  return <>
    <div className="flex flex-wrap gap-2 border-t border-border pt-4" aria-label="Acciones del documento">{actions}</div>
    {cancelling && (kind === "purchases" || kind === "purchaseReturns") ? <CancelDocumentDialog kind={kind} number={number}
      title={kind === "purchases" ? "compra" : "devolución de compra"} onClose={() => setCancelling(false)} onCanceled={() => { setCancelling(false); onChanged(); }} /> : null}
  </>;
}
