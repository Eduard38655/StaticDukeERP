import { lazy } from "react";
import { Route } from "react-router-dom";

const PurchaseDocumentEditor = lazy(() => import("./PurchaseDocumentEditor"));
const PurchaseReturnEditor = lazy(() => import("./PurchaseReturnEditor"));
const OpeningInventoryEditor = lazy(() => import("./OpeningInventoryEditor"));
const CashClosingPage = lazy(() => import("./CashClosingPage"));
const BillingClosePage = lazy(() => import("./CashClosingPage").then((module) => ({ default: module.BillingClosePage })));
const DeliveryNotesPage = lazy(() => import("./DeliveryNotesPage"));
const DeliveryNotePrintPage = lazy(() => import("./DeliveryNotesPage").then((module) => ({ default: module.DeliveryNotePrintPage })));
const SalesStatisticsPage = lazy(() => import("./SalesStatisticsPage"));
const PurchaseDocumentPrintPage = lazy(() => import("./SalesStatisticsPage").then((module) => ({ default: module.PurchaseDocumentPrintPage })));

/** Rutas de procesos de inventario/ventas/compras (12, 13, 14, 15, 36, 101, 105, 111). */
export const inventoryProcessRoutes = <>
  <Route path="/inventario/ordenes-compra/editor" element={<PurchaseDocumentEditor key="order" mode="order" />} />
  <Route path="/inventario/compras/editor" element={<PurchaseDocumentEditor key="purchase" mode="purchase" />} />
  <Route path="/inventario/devoluciones-compra/editor" element={<PurchaseReturnEditor />} />
  <Route path="/inventario/documento-compra/imprimir" element={<PurchaseDocumentPrintPage />} />
  <Route path="/inventario/inventario-inicial/editor" element={<OpeningInventoryEditor />} />
  <Route path="/inventario/cuadre-caja/nuevo" element={<CashClosingPage />} />
  <Route path="/inventario/cierre-facturacion" element={<BillingClosePage />} />
  <Route path="/inventario/conduces" element={<DeliveryNotesPage />} />
  <Route path="/inventario/conduces/imprimir" element={<DeliveryNotePrintPage />} />
  <Route path="/inventario/estadisticas" element={<SalesStatisticsPage />} />
</>;
