import { Link } from "react-router-dom";
import { FiFileText, FiPlus, FiSearch } from "react-icons/fi";
import { PageHeader } from "@/components/ui/PageHeader";
import { hasAccess } from "@/modules/security/access";
import { cxcProcessCodes, cxcSlugs } from "@/modules/security/routes/cxc";
import { useAppStore } from "@/store/useAppStore";
import { cxcKinds } from "./cxcProcessLogic";
import { buttonClass, primaryClass } from "./CxcShared";

/** Área «Cuentas por cobrar»: procesos 45–49, 104, 106 y sus consultas 59–63, 109, 110. */
export default function CxcHomePage() {
  const session = useAppStore((state) => state.sesion);
  const visible = cxcSlugs.filter((slug) =>
    hasAccess(session, cxcProcessCodes[slug].consult) || hasAccess(session, cxcProcessCodes[slug].process));
  return <section className="mx-auto flex max-w-6xl flex-col gap-4 p-3 sm:p-5">
    <PageHeader id="cxc-titulo" context="Financiero" title="Cuentas por cobrar"
      description="Registre cobros, notas y otros documentos de clientes, consulte su historial e imprima o anule cada documento."
      action={<Link className={buttonClass} to="/cuentas-x-cobrar/reportes"><FiFileText />Reportes CxC</Link>} />
    {visible.length === 0 ? <p className="rounded-2xl border border-border bg-card p-6 text-sm text-muted-foreground">No tiene procesos de cuentas por cobrar autorizados.</p> : null}
    <ul className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
      {visible.map((slug) => {
        const info = cxcKinds[slug];
        const codes = cxcProcessCodes[slug];
        const canCreate = hasAccess(session, codes.process, "create");
        return <li key={slug} className="flex flex-col justify-between gap-4 rounded-2xl border border-border bg-card p-4 shadow-sm">
          <div>
            <h2 className="text-base font-semibold">{info.title}</h2>
            <p className="mt-1 text-sm text-muted-foreground">{info.description}</p>
          </div>
          <div className="flex flex-wrap gap-2">
            <Link className={buttonClass} to={`/cuentas-x-cobrar/${slug}`}><FiSearch />Consultar</Link>
            {canCreate ? <Link className={primaryClass} to={`/cuentas-x-cobrar/${slug}/nuevo`}><FiPlus />Nuevo</Link> : null}
            {canCreate && slug === "cobros-adelantado"
              ? <Link className={buttonClass} to="/cuentas-x-cobrar/cobros-adelantado/aplicar">Aplicar a facturas</Link> : null}
          </div>
        </li>;
      })}
    </ul>
  </section>;
}
