import { lazy } from "react";
import { Route } from "react-router-dom";

const UsuariosSistemaPage = lazy(() => import("./UsuariosSistemaPage"));

// Fragmento de rutas del grupo "Usuarios, seguridad y multiempresa"; App.tsx lo inserta en el MainLayout protegido.
export const usuariosSistemaRoutes = (
  <>
    <Route path="/sistema/usuarios" element={<UsuariosSistemaPage />} />
  </>
);
