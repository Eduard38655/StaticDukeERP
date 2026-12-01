import { PageHeader } from "@/components/ui/PageHeader";
import { hasAccess } from "@/modules/security/access";
import { useAppStore } from "@/store/useAppStore";
import { useState } from "react";
import type { IconType } from "react-icons";
import { FiBarChart2, FiCode, FiFileText, FiHash, FiMinusCircle, FiSearch, FiSend, FiSettings } from "react-icons/fi";
import ConsultasDoc from "./NCF/ConsultaDoc";
import ConsultasNCF from "./NCF/ConsultasNCF";
import ConfEncf from "./NCF/ConfENCF";
import EnvioDeCompras from "./NCF/EnvioDecompras";
import { CreditNotesPanel, FiscalPeriodPanel, FiscalSequencePanel } from "@/modules/contabilidadFiscal/FiscalPanels";
import EcfDocumentsPanel from "@/modules/ecf/EcfDocumentsPanel";

type NcfSection = "formatos" | "secuencias" | "notas-credito" | "reportes" | "envio-compras" | "configuracion" | "documentos" | "ecf";

// Códigos legacy (invdbfprogramas): 800 SECUENCIA NCF; 825/826/827 procesos 606/607/608;
// 875/876/877 consultas 606/607/608; 851 notas de crédito [04].
const sections = [
  { id: "formatos", label: "Formatos 606 · 607 · 608", icon: FiFileText, codes: [825, 826, 827, 875, 876, 877] },
  { id: "secuencias", label: "Secuencias NCF", icon: FiHash, codes: [800] },
  { id: "notas-credito", label: "Notas de crédito [04]", icon: FiMinusCircle, codes: [851] },
  { id: "reportes", label: "Consulta 606–608", icon: FiBarChart2, codes: [825, 826, 827, 875, 876, 877] },
  { id: "envio-compras", label: "Envío de compras", icon: FiSend, codes: [825] },
  { id: "configuracion", label: "Configuración e-CF", icon: FiSettings, codes: [800] },
  { id: "documentos", label: "Consulta de documentos", icon: FiSearch, codes: [800] },
  { id: "ecf", label: "Documentos e-CF (XML)", icon: FiCode, codes: [800] },
] satisfies { id: NcfSection; label: string; icon: IconType; codes: number[] }[];

function NCFView() {
  const session = useAppStore((state) => state.sesion);
  const [selected, setSelected] = useState<NcfSection>("formatos");
  const allowedSections = sections.filter((section) =>
    section.codes.some((code) => hasAccess(session, code)),
  );
  const current =
    allowedSections.find((section) => section.id === selected) ?? allowedSections[0];

  return (
    <div className="flex flex-col gap-4">
      <PageHeader
        id="ncf-title"
        context="Financiero"
        title="NCF y comprobantes electrónicos"
        description="Consulta reportes 606, 607 y 608, secuencias autorizadas y estados de documentos fiscales."
      />

      <div
        role="tablist"
        aria-label="Secciones de NCF"
        className="inline-flex w-fit max-w-full flex-wrap gap-1 rounded-2xl border border-border bg-card p-1.5 shadow-sm"
      >
        {allowedSections.map((section) => {
          const isSelected = current?.id === section.id;

          return (
            <button
              key={section.id}
              type="button"
              role="tab"
              id={`ncf-tab-${section.id}`}
              aria-selected={isSelected}
              aria-controls="ncf-panel"
              onClick={() => setSelected(section.id)}
              className={`inline-flex cursor-pointer items-center gap-2 rounded-xl px-4 py-2 text-sm font-semibold transition pointer-coarse:min-h-11 ${
                isSelected
                  ? "bg-primary text-primary-foreground shadow-sm"
                  : "text-muted-foreground hover:bg-muted hover:text-foreground"
              }`}
            >
              <section.icon aria-hidden="true" />
              {section.label}
            </button>
          );
        })}
      </div>

      <div id="ncf-panel" role="tabpanel" aria-labelledby={current ? `ncf-tab-${current.id}` : undefined}>
        {current?.id === "formatos" ? <FiscalPeriodPanel /> : null}
        {current?.id === "secuencias" ? <FiscalSequencePanel /> : null}
        {current?.id === "notas-credito" ? <CreditNotesPanel /> : null}
        {current?.id === "reportes" ? <ConsultasNCF /> : null}
        {current?.id === "envio-compras" ? <EnvioDeCompras /> : null}
        {current?.id === "configuracion" ? <ConfEncf /> : null}
        {current?.id === "documentos" ? <ConsultasDoc /> : null}
        {current?.id === "ecf" ? <EcfDocumentsPanel /> : null}
      </div>
    </div>
  );
}

export default NCFView;
