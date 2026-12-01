import MainLayout from "@/Layouts/MainLayout";
import {
  PublicLogin,
  SessionBootstrap,
  SessionGuard,
} from "@/modules/security/SessionGuard";
import { Suspense } from "react";
import { lazyWithRetry } from "@/lib/chunkErrors";
import { RouteErrorBoundary } from "@/components/ui/RouteErrorBoundary";
import { Navigate, Route, Routes } from "react-router-dom";
import { Toaster } from "sileo";
import { FullScreenStatus } from "@/components/ui/StatusViews";
import { inventoryReportRoutes } from "@/modules/invReports/routes";
import { contabilidadFiscalRoutes } from "@/modules/contabilidadFiscal/routes";
import { contabilidadVehiculosRoutes } from "@/modules/contabilidadVehiculos/routes";
import { nominaRutas } from "@/modules/nomina/routes";
import { catalogosRoutes } from "@/modules/catalogos/routes";
import { usuariosSistemaRoutes } from "@/modules/usuariosSistema/routes";
import { inventoryProcessRoutes } from "@/modules/inventoryProcesses/routes";
import { inventoryTransferRoutes } from "@/modules/inventoryTransfers/routes";
import { facturacionRoutes } from "@/modules/facturacion/routes";
import "./index.css";

import { cxpBancosRoutes } from "@/modules/cxpBancos/routes";
const ChangePasswordPage = lazyWithRetry(
  () => import("@/modules/security/ChangePasswordPage"),
);
const LoginPage = lazyWithRetry(() => import("@/Views/usuarios/pages/LoginPage"));
const DashboardView = lazyWithRetry(() => import("@/Views/DashboardView"));

const EmpleadosView = lazyWithRetry(() => import("@/Views/EmpleadosView"));
const CustomerView = lazyWithRetry(() => import("@/Views/CustomerView"));
const EditEmployeeView = lazyWithRetry(() => import("@/Views/EditEmployeeView"));

const InventoryView = lazyWithRetry(() => import("@/Views/InventoryView"));
const InventoryAdjustmentsPage = lazyWithRetry(
  () => import("@/modules/inventoryAdjustments/InventoryAdjustmentsPage"),
);
const AdjustmentPrintPage = lazyWithRetry(
  () => import("@/modules/inventoryAdjustments/AdjustmentPrintPage"),
);
const DocumentHistoryPage = lazyWithRetry(
  () => import("@/modules/documentHistory/DocumentHistoryPage"),
);
const DepartmentsView = lazyWithRetry(() => import("@/Views/DepartmentsView"));
const MarcasView = lazyWithRetry(() => import("@/Views/MarcasView"));
const UnidadView = lazyWithRetry(() => import("@/Views/UnitView"));
const MangInventoryView = lazyWithRetry(() => import("@/Views/MangInventoryView"));
const OrdenesView = lazyWithRetry(() => import("@/Views/OrdenesView"));
const ViewNCF = lazyWithRetry(() => import("@/Views/NCFView"));

const PlataformaPage = lazyWithRetry(() =>
  import("@/Views/plataforma/pages/PlataformaPage").then((module) => ({
    default: module.PlataformaPage,
  })),
);
const ContabilidadPage = lazyWithRetry(() =>
  import("@/Views/contabilidad/pages/ContabilidadPage").then((module) => ({
    default: module.ContabilidadPage,
  })),
);
const AccountingPrintPage = lazyWithRetry(() => import("@/modules/accounting/AccountingPrintPage"));
const CxcReportsPage = lazyWithRetry(() => import("@/modules/cxcReports/CxcReportsPage"));
import { cxcProcessRoutes } from "@/modules/cxcProcesses/routes";
const TechnicalStatusPage = lazyWithRetry(
  () => import("@/Views/technical/TechnicalStatusPage"),
);

const AlmacenView = lazyWithRetry(() => import("@/Views/almacen/Index"));
const ModelosView = lazyWithRetry(() => import("@/Views/ModelosView"));
const ColorView = lazyWithRetry(() => import("@/Views/colores/Index"));
const TiposAnulacionView = lazyWithRetry(() => import("@/Views/TiposAnulacionView"));
const MarcasVehiculosView = lazyWithRetry(() => import("@/Views/MarcasVehiculosView"));
const VehiculosView = lazyWithRetry(() => import("@/Views/VehiculosView"));
const PreFacturaView = lazyWithRetry(() => import("@/Views/PreFacturaView"));
const FacturaView = lazyWithRetry(() => import("@/Views/facturas/FacturaView"));
const GeneralInvoicePage = lazyWithRetry(() => import("@/modules/invoices/GeneralInvoicePage"));
const FacturasListView = lazyWithRetry(
  () => import("@/Views/facturas/FacturasListView"),
);
const InvoicePrintView = lazyWithRetry(
  () => import("@/Views/facturas/InvoicePrintView"),
);
const CotizacionView = lazyWithRetry(
  () => import("@/Views/cotizaciones/CotizacionView"),
);
const CotizacionPrintView = lazyWithRetry(
  () => import("@/Views/cotizaciones/CotizacionPrintView"),
);
const PedidoView = lazyWithRetry(() => import("@/Views/pedidos/PedidoView"));
const PedidoPrintView = lazyWithRetry(() => import("@/Views/pedidos/PedidoPrintView"));
const SalesReturnsView = lazyWithRetry(
  () => import("@/Views/devoluciones/SalesReturnsView"),
);
const SalesReturnPrintView = lazyWithRetry(
  () => import("@/Views/devoluciones/SalesReturnPrintView"),
);
const SuplidoresView = lazyWithRetry(() => import("@/Views/SuplidoresView"));
const ReportesOverView = lazyWithRetry(() => import("@/Views/ReportesOverView"));
const BanksView = lazyWithRetry(() => import("@/Views/BanksView"));

const CuentasXPagar = lazyWithRetry(() => import("@/Views/CuentasXPagar"));
const CuentasXEgresos = lazyWithRetry(() => import("@/Views/CuentasXEgresosView"));
const CajaChicaView = lazyWithRetry(() => import("@/Views/CajaChicaView"));

export default function App() {
  return (
    <>
      <Toaster
        position="top-center"
        offset={{ top: 72 }}
        options={{
          styles: {
            title: "text-base! font-semibold!",
            description: "text-base! leading-6!",
          },
        }}
      />
      {/* Fuera del shell (login, cambio de clave): si falla una pantalla no queda en blanco (QA-UI-031). */}
      <RouteErrorBoundary>
      <Suspense fallback={<FullScreenStatus><p role="status" className="text-sm font-medium text-muted-foreground">Cargando DukeERP…</p></FullScreenStatus>}>
        <SessionBootstrap />
        <Routes>
        <Route
          path="/"
          element={
            <PublicLogin>
              <LoginPage />
            </PublicLogin>
          }
        />
        <Route element={<SessionGuard />}>
          <Route path="/cambiar-clave" element={<ChangePasswordPage />} />
          <Route element={<MainLayout />}>
            <Route path="/dashboard" element={<DashboardView />} />
            <Route
              path="/dasboard"
              element={<Navigate to="/dashboard" replace />}
            />
            <Route path="/empleados" element={<EmpleadosView />} />
            <Route
              path="/empleados/:employeeId"
              element={<EditEmployeeView />}
            />
            <Route path="/inventario" element={<InventoryView />} />
            <Route path="/inventario/ordenes-compra" element={<DocumentHistoryPage key="purchaseOrders" kind="purchaseOrders" />} />
            <Route path="/inventario/compras" element={<DocumentHistoryPage key="purchases" kind="purchases" />} />
            <Route path="/inventario/devoluciones-compra" element={<DocumentHistoryPage key="purchaseReturns" kind="purchaseReturns" />} />
            <Route path="/inventario/inventario-inicial" element={<DocumentHistoryPage key="openingInventory" kind="openingInventory" />} />
            <Route path="/inventario/cuadre-caja" element={<DocumentHistoryPage key="cashReconciliation" kind="cashReconciliation" />} />
            {inventoryProcessRoutes}
            {inventoryTransferRoutes}
            <Route
              path="/inventario/ajustes"
              element={<InventoryAdjustmentsPage />}
            />
 
            <Route
              path="/NCF"
              element={<ViewNCF />}
            />
            <Route
              path="/inventario/ajustes/:number/imprimir"
              element={<AdjustmentPrintPage />}
            />
            <Route path="/reportes/overview" element={<ReportesOverView />} />
            <Route path="/bancos/*" element={<BanksView />} />
            {cxpBancosRoutes}

            <Route>
              <Route
                path="/inventario/:operacion/:id"
                element={<MangInventoryView />}
              />
              <Route path="/marcas" element={<MarcasView />} />
              <Route path="/unidades" element={<UnidadView />} />
              <Route path="/departamentos" element={<DepartmentsView />} />
              <Route path="/almacen" element={<AlmacenView />} />
              <Route path="/modelos" element={<ModelosView />} />
              <Route path="/colores" element={<ColorView />} />
              <Route path="/tipos-anulacion" element={<TiposAnulacionView />} />
              <Route
                path="/marcas-vehiculos"
                element={<MarcasVehiculosView />}
              />
              <Route path="/vehiculos" element={<VehiculosView />} />
              <Route
                path="/inventario/prefactura"
                element={<PreFacturaView />}
              />
              <Route path="/inventario/factura" element={<FacturaView />} />
              <Route path="/inventario/factura-general" element={<GeneralInvoicePage />} />
              <Route
                path="/inventario/facturas"
                element={<FacturasListView />}
              />
              <Route
                path="/inventario/cotizacion"
                element={<CotizacionView />}
              />
              <Route
                path="/inventario/cotizacion/:numcot/imprimir"
                element={<CotizacionPrintView />}
              />
              <Route path="/inventario/pedido" element={<PedidoView />} />
              <Route
                path="/inventario/pedido/:numped/imprimir"
                element={<PedidoPrintView />}
              />
              <Route
                path="/inventario/devoluciones"
                element={<SalesReturnsView />}
              />
              <Route
                path="/inventario/devoluciones/:number/imprimir"
                element={<SalesReturnPrintView />}
              />
              <Route
                path="/inventario/factura/:numfac"
                element={<InvoicePrintView />}
              />
              <Route
                path="/inventario/factura/:numfac/imprimir"
                element={<InvoicePrintView />}
              />
            </Route>

            <Route path="/cuentas-x-pagar" element={<CuentasXPagar />} />
            <Route path="/cuentas-x-cobrar/reportes" element={<CxcReportsPage />} />
            {cxcProcessRoutes}
            {inventoryReportRoutes}
            <Route
              path="/cuentas-x-pagar/egresos"
              element={<CuentasXEgresos />}
            />
            <Route path="/caja-chica" element={<CajaChicaView />} />

            <Route path="/transacciones" element={<OrdenesView />} />

            {/*Buscar una mejor forma de usar las rutas  */}
            <Route path="/clientes" element={<CustomerView />} />
            <Route path="/cliente" element={<CustomerView />} />

            <Route path="/plataforma" element={<PlataformaPage />} />
            <Route path="/contabilidad" element={<ContabilidadPage />} />
            <Route path="/contabilidad/reportes/catalogo/imprimir" element={<AccountingPrintPage kind="catalog" />} />
            <Route path="/contabilidad/reportes/diario/imprimir" element={<AccountingPrintPage kind="journal" />} />
            {contabilidadFiscalRoutes}
            {contabilidadVehiculosRoutes}
            <Route path="/suplidores" element={<SuplidoresView />} />
            <Route path="/estado" element={<TechnicalStatusPage />} />
            {nominaRutas()}
            {catalogosRoutes}
            {usuariosSistemaRoutes}
            {facturacionRoutes}
          </Route>
          <Route path="*" element={<Navigate to="/dashboard" replace />} />
        </Route>
        </Routes>
      </Suspense>
      </RouteErrorBoundary>
    </>
  );
}
