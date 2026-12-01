import { lazy } from "react";
import { Route } from "react-router-dom";

const PriceListsPage = lazy(() => import("./PriceListsPage"));
const ProformasPage = lazy(() => import("./ProformasPage"));
const CommissionsPage = lazy(() => import("./CommissionsPage"));

/** Rutas de listas de precios, ProFormas y comisiones. Modificar/convertir facturas usan /inventario/factura-general con parámetros. */
export const facturacionRoutes = <>
  <Route path="/ventas/listas-precios" element={<PriceListsPage />} />
  <Route path="/ventas/proformas" element={<ProformasPage />} />
  <Route path="/ventas/comisiones" element={<CommissionsPage />} />
</>;
