import { hasAccess } from "@/modules/security/access";
import { useAppStore } from "@/store/useAppStore";
import { useState } from "react";
import Table606 from "./Table606";
import Table607 from "./Table607";
import Table608 from "./Table608";
import { currentPeriod } from "./ncfFormat";

type ReporteNcf = "606" | "607" | "608";

const reports: { id: ReporteNcf; code: number }[] = [
  { id: "606", code: 825 },
  { id: "607", code: 826 },
  { id: "608", code: 827 },
];

function ConsultasNCF() {
  const session = useAppStore((state) => state.sesion);
  const [selected, setSelected] = useState<ReporteNcf>("606");
  const [period, setPeriod] = useState(currentPeriod);
  const allowedReports = reports.filter((report) => hasAccess(session, report.code));
  const current =
    allowedReports.find((report) => report.id === selected)?.id ?? allowedReports[0]?.id;

  const toolbar = (
    <div className="flex flex-wrap items-end gap-3">
      <div className="field">
        <span className="field-label">Reporte</span>
        <div className="segmented" role="group" aria-label="Tipo de reporte NCF">
          {allowedReports.map((report) => (
            <button
              key={report.id}
              type="button"
              aria-pressed={current === report.id}
              onClick={() => setSelected(report.id)}
            >
              {report.id}
            </button>
          ))}
        </div>
      </div>
      <label className="field w-44">
        <span className="field-label">Período fiscal</span>
        <input
          type="month"
          value={period}
          onChange={(event) => setPeriod(event.target.value)}
        />
      </label>
    </div>
  );

  return current === "606" ? (
    <Table606 key={period} period={period} toolbar={toolbar} />
  ) : current === "607" ? (
    <Table607 key={period} period={period} toolbar={toolbar} />
  ) : current === "608" ? (
    <Table608 key={period} period={period} toolbar={toolbar} />
  ) : null;
}

export default ConsultasNCF;
