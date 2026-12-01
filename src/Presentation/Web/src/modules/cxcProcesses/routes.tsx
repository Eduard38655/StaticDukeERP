import { lazy } from "react";
import { Route } from "react-router-dom";

const CxcHomePage = lazy(() => import("./CxcHomePage"));
const CxcDocumentListPage = lazy(() => import("./CxcDocumentListPage"));
const CxcDocumentFormPage = lazy(() => import("./CxcDocumentFormPage"));
const CxcDocumentPage = lazy(() => import("./CxcDocumentPage"));
const CxcAdvanceApplicationPage = lazy(() => import("./CxcAdvanceApplicationPage"));

/** Rutas del área «Cuentas por cobrar» (procesos 45–49, 104, 106; consultas 59–63, 109, 110). */
export const cxcProcessRoutes = <>
  <Route path="/cuentas-x-cobrar" element={<CxcHomePage />} />
  <Route path="/cuentas-x-cobrar/cobros-adelantado/aplicar" element={<CxcAdvanceApplicationPage />} />
  <Route path="/cuentas-x-cobrar/:slug" element={<CxcDocumentListPage />} />
  <Route path="/cuentas-x-cobrar/:slug/nuevo" element={<CxcDocumentFormPage />} />
  <Route path="/cuentas-x-cobrar/:slug/:number" element={<CxcDocumentPage />} />
  <Route path="/cuentas-x-cobrar/:slug/:number/imprimir" element={<CxcDocumentPage print />} />
</>;
