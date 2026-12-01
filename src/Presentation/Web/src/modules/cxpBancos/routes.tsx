import { lazy } from "react";
import { Route } from "react-router-dom";

const ReportesCxpBancosPage = lazy(() => import("./ReportesCxpBancosPage"));

// Rutas propias del grupo CxP/Bancos. Son más específicas que "/bancos/*", así que tienen prioridad.
export const cxpBancosRoutes = [
  <Route key="cxp-reportes" path="/cuentas-x-pagar/reportes" element={<ReportesCxpBancosPage grupo="cxp" />} />,
  <Route key="bancos-reportes" path="/bancos/reportes" element={<ReportesCxpBancosPage grupo="bancos" />} />,
  <Route key="caja-chica-reportes" path="/caja-chica/reportes" element={<ReportesCxpBancosPage grupo="caja" />} />,
];
