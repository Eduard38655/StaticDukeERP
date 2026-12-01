import { lazy } from "react";
import { Route } from "react-router-dom";

const CatalogoRoutePage = lazy(() => import("./CatalogoPage").then((module) => ({ default: module.CatalogoRoutePage })));
const ComponentesPage = lazy(() => import("./ComponentesPage"));
const ConfiguracionGeneralPage = lazy(() => import("./ConfiguracionGeneralPage"));
const PermisosUsuariosPage = lazy(() => import("./PermisosUsuariosPage"));
const EmpresaPage = lazy(() => import("./EmpresaPage"));
const CambioPrecioPage = lazy(() => import("./CambioPrecioPage"));
const FechaTasaPage = lazy(() => import("./UtilitariosPages").then((module) => ({ default: module.FechaTasaPage })));
const TasasItbisPage = lazy(() => import("./UtilitariosPages").then((module) => ({ default: module.TasasItbisPage })));
const AcercaDePage = lazy(() => import("./UtilitariosPages").then((module) => ({ default: module.AcercaDePage })));

// Fragmento de rutas del grupo; App.tsx lo inserta dentro del MainLayout protegido.
export const catalogosRoutes = (
  <>
    <Route path="/catalogos/componentes" element={<ComponentesPage />} />
    <Route path="/catalogos/:clave" element={<CatalogoRoutePage />} />
    <Route path="/sistema/permisos" element={<PermisosUsuariosPage />} />
    <Route path="/sistema/configuracion" element={<ConfiguracionGeneralPage />} />
    <Route path="/sistema/cuentas-contables" element={<CatalogoRoutePage clave="cuentas-inventario" />} />
    <Route path="/utilitarios/empresa" element={<EmpresaPage />} />
    <Route path="/utilitarios/cambio-precio" element={<CambioPrecioPage />} />
    <Route path="/utilitarios/fecha-tasa" element={<FechaTasaPage />} />
    <Route path="/utilitarios/tasas-itbis" element={<TasasItbisPage />} />
    <Route path="/utilitarios/acerca-de" element={<AcercaDePage />} />
  </>
);
