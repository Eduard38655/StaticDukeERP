import type { CSSProperties } from "react";
import { FiDollarSign, FiPrinter } from "react-icons/fi";
import { TbReceiptDollarFilled } from "react-icons/tb";
import { VscPercentage } from "react-icons/vsc";
import { useReportStore } from "@/store/useReportStore";

const money = new Intl.NumberFormat("es-DO", { style: "currency", currency: "DOP" });
const count = new Intl.NumberFormat("es-DO");

// KPI del resumen de ventas con .kpi-grid/.kpi-card (QA-UI-033): antes salían sin estilos,
// «Total vendidoRD$0» pegado y el icono suelto.
function OverOview() {
  const calculos = useReportStore((state) => state.calculos);

  return (
    <div className="grid min-w-0 gap-3">
      <div className="flex justify-end print:hidden">
        <button type="button" className="btn btn-secondary btn-sm" onClick={() => window.print()}>
          <FiPrinter className="size-4" aria-hidden="true" />
          Imprimir
        </button>
      </div>
      <dl className="kpi-grid grid-cols-2! sm:grid-cols-[repeat(auto-fit,minmax(min(100%,11rem),1fr))]!">
        <div className="kpi-card min-w-0">
          <dt><FiDollarSign aria-hidden="true" />Total vendido</dt>
          <dd className="break-all text-base sm:text-[1.15rem]">{money.format(calculos?.totalVendido ?? 0)}</dd>
        </div>
        <div className="kpi-card min-w-0" style={{ "--kpi-accent": "#0284c7" } as CSSProperties}>
          <dt><TbReceiptDollarFilled aria-hidden="true" />Facturas</dt>
          <dd className="text-base sm:text-[1.15rem]">{count.format(calculos?.totalFacturas ?? 0)}</dd>
        </div>
        <div className="kpi-card min-w-0" style={{ "--kpi-accent": "#059669" } as CSSProperties}>
          <dt><VscPercentage aria-hidden="true" />ITBIS recaudado</dt>
          <dd className="break-all text-base sm:text-[1.15rem]">{money.format(calculos?.itbisRecaudado ?? 0)}</dd>
        </div>
        <div className="kpi-card min-w-0" style={{ "--kpi-accent": "#d97706" } as CSSProperties}>
          <dt><VscPercentage aria-hidden="true" />Ticket promedio</dt>
          <dd className="break-all text-base sm:text-[1.15rem]">{money.format(calculos?.ticketPromedio ?? 0)}</dd>
        </div>
      </dl>
    </div>
  );
}

export default OverOview;
