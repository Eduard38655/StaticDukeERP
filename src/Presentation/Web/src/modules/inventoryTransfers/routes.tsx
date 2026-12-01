import { Route } from "react-router-dom";
import { TransferPrintPage, TransfersPage } from "./lazyPages";

/** Transferencias entre almacenes (permisos en modules/security/routes/inventoryTransfers.ts). */
export const inventoryTransferRoutes = <>
  <Route path="/inventario/transferencias" element={<TransfersPage />} />
  <Route path="/inventario/transferencias/imprimir" element={<TransferPrintPage />} />
</>;
