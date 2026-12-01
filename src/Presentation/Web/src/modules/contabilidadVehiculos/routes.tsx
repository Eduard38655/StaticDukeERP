import { lazy } from 'react'
import { Route } from 'react-router-dom'

const FinancialStatementsPrintPage = lazy(() => import('./FinancialStatementsPrintPage'))

/** Rutas de impresión de estados financieros (permisos en modules/security/routes/contabilidadVehiculos.ts). */
export const contabilidadVehiculosRoutes = [
  <Route key="cv-resultados" path="/contabilidad/reportes/estado-resultados/imprimir" element={<FinancialStatementsPrintPage kind="estado-resultados" />} />,
  <Route key="cv-balance" path="/contabilidad/reportes/balance-general/imprimir" element={<FinancialStatementsPrintPage kind="balance-general" />} />,
]
