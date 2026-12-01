import { Route } from 'react-router-dom'
import { InvLabelsPage, InvReportsPage } from './lazyPages'

/** Rutas de reportes de inventario; se insertan como fragmento dentro de las rutas protegidas de App. */
export const inventoryReportRoutes = <>
  <Route path="/inventario/reportes" element={<InvReportsPage />} />
  <Route path="/inventario/reportes/etiquetas" element={<InvLabelsPage />} />
</>
