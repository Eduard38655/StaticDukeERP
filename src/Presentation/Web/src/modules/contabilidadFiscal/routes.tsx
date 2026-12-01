import { lazy } from 'react'
import { Route } from 'react-router-dom'

const LedgerPrintPage = lazy(() => import('./LedgerPrintPage'))
const FiscalPrintPage = lazy(() => import('./FiscalPrintPage'))
const JournalEntryPrintPage = lazy(() => import('./JournalEntryPrintPage'))

/** Rutas de impresión del grupo Contabilidad y Fiscal (permisos en modules/security/routes/contabilidadFiscal.ts). */
export const contabilidadFiscalRoutes = [
  <Route key="cf-balanza" path="/contabilidad/reportes/balanza/imprimir" element={<LedgerPrintPage kind="balanza" />} />,
  <Route key="cf-mayor" path="/contabilidad/reportes/mayor/imprimir" element={<LedgerPrintPage kind="mayor" />} />,
  <Route key="cf-actividad" path="/contabilidad/reportes/actividad/imprimir" element={<LedgerPrintPage kind="actividad" />} />,
  <Route key="cf-diario" path="/contabilidad/reportes/diario-completo/imprimir" element={<LedgerPrintPage kind="diario-completo" />} />,
  <Route key="cf-entrada" path="/contabilidad/reportes/entrada/imprimir" element={<JournalEntryPrintPage />} />,
  <Route key="cf-606" path="/NCF/reportes/606/imprimir" element={<FiscalPrintPage kind={606} />} />,
  <Route key="cf-607" path="/NCF/reportes/607/imprimir" element={<FiscalPrintPage kind={607} />} />,
  <Route key="cf-608" path="/NCF/reportes/608/imprimir" element={<FiscalPrintPage kind={608} />} />,
  <Route key="cf-nc" path="/NCF/reportes/notas-credito/imprimir" element={<FiscalPrintPage kind="notas-credito" />} />,
]
