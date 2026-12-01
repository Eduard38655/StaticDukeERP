import CxpTable from "@/Views/CuentasXpagar/CxpTable";
import { useState } from "react";
import { Link } from "react-router-dom";
import { FiArrowUpRight, FiCreditCard, FiFileText, FiLayers, FiRepeat } from "react-icons/fi";
import { PageHeader } from "@/components/ui/PageHeader";
import "./CuentasXpagar/CxpWorkspace.css";
import NotasDebCre from "../Views/CuentasXpagar/NotasDebCre";
import { NotaDebCreProceso, PagoFacturasProceso, PagosHistorial } from "@/modules/cxpBancos/components/CxpProcesos";
import { useAppStore } from "@/store/useAppStore";
import { hasAccess } from "@/modules/security/access";
import PagosXAdvance from "../Views/CuentasXpagar/PagosXAdvance";
export default function CuentasXPagar() {
  const [changeRoute, setRoute] = useState<"Pagos de Facturas" | "Historial de pagos" | "Registro de Facturas" | "Notas de Débito" | "Pagos adelantados">(
    "Pagos de Facturas",
  );

  const session = useAppStore((state) => state.sesion);
  const routes = [
    { name: "Pagos de Facturas" as const, label: "Pagos de facturas", icon: FiCreditCard },
    { name: "Historial de pagos" as const, label: "Historial de pagos", icon: FiCreditCard },
    { name: "Registro de Facturas" as const, label: "Registro de facturas", icon: FiFileText },
    { name: "Notas de Débito" as const, label: "Notas de crédito y débito", icon: FiRepeat },
    { name: "Pagos adelantados" as const, label: "Pagos adelantados", icon: FiLayers },
  ];
  return (
    <div className="cxp-workspace min-w-0 space-y-4">
      <PageHeader
        id="cuentas-por-pagar-title"
        context="Finanzas · Suplidores"
        title="Cuentas por pagar"
        description="Consulta facturas, prepara su aplicación y revisa los movimientos de tus suplidores."
        action={<div className="flex flex-wrap gap-2"><Link to="/cuentas-x-pagar/reportes" className="btn btn-secondary shrink-0">Reportes</Link><Link to="/cuentas-x-pagar/egresos" className="btn btn-secondary shrink-0">Ver egresos <FiArrowUpRight aria-hidden="true" /></Link></div>}
      />
      <nav className="grid grid-cols-2 gap-1 rounded-2xl border border-border bg-card p-1.5 shadow-sm xl:grid-cols-5" aria-label="Opciones de cuentas por pagar">
        {routes.map((route) => (
          <button
            key={route.name}
            type="button"
            aria-current={changeRoute === route.name ? "page" : undefined}
            aria-controls="cxp-panel"
            className={`flex min-h-11 items-center justify-center gap-2 rounded-xl px-3 py-2.5 text-left text-xs font-medium transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary sm:text-sm ${changeRoute === route.name ? "bg-primary text-primary-foreground shadow-sm" : "text-muted-foreground hover:bg-muted hover:text-foreground"}`}
            onClick={() => setRoute(route.name)}
          >
            <route.icon className="size-4 shrink-0" aria-hidden="true" />
            {route.label}
          </button>
        ))}
      </nav>
      <div id="cxp-panel" className="min-w-0">
        {changeRoute === "Pagos de Facturas" ? <PagoFacturasProceso /> : changeRoute === "Historial de pagos" ? <PagosHistorial /> : changeRoute === "Registro de Facturas" ? <CxpTable /> : changeRoute === "Pagos adelantados" ? <PagosXAdvance /> : (
          <div className="space-y-4">{hasAccess(session, 70) && <NotaDebCreProceso />}<NotasDebCre /></div>
        )}
      </div>
    </div>
  );
}
