import { lazy } from "react";
import { Route } from "react-router-dom";

const NominaPage = lazy(() => import("./NominaPage"));
const NominaPrintPage = lazy(() => import("./NominaPrintPage"));

/** Rutas del área de nómina; App.tsx las incluye dentro de MainLayout. Permisos en modules/security/routes/nomina.ts. */
export function nominaRutas() {
  return (
    <>
      <Route path="/nomina" element={<NominaPage />} />
      <Route path="/nomina/imprimir/:reporte" element={<NominaPrintPage />} />
      <Route path="/nomina/:seccion" element={<NominaPage />} />
    </>
  );
}
