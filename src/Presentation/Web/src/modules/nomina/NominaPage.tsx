import { useEffect, type ComponentType } from "react";
import type { IconType } from "react-icons";
import { FiBarChart2, FiBriefcase, FiCalendar, FiCreditCard, FiDollarSign, FiFolder, FiGift, FiInbox, FiList, FiPercent, FiRepeat, FiUserX } from "react-icons/fi";
import { Link, useNavigate, useParams } from "react-router-dom";
import { PageHeader } from "@/components/ui/PageHeader";
import { hasAccess, type Capability } from "@/modules/security/access";
import { useAppStore } from "@/store/useAppStore";
import CatalogosNomina from "./CatalogosNomina";
import CobrosNomina from "./CobrosNomina";
import NovedadesNomina from "./NovedadesNomina";
import PrestamosNomina from "./PrestamosNomina";
import ProcesoNomina from "./ProcesoNomina";
import RegistrosNomina from "./RegistrosNomina";
import RegaliaNomina from "./RegaliaNomina";
import ReportesNomina from "./ReportesNomina";
import SalidasNomina from "./SalidasNomina";
import TiposNomina, { IsrNomina } from "./TiposNomina";
import VacacionesNomina from "./VacacionesNomina";

interface SeccionNomina {
  id: string;
  nombre: string;
  icono: IconType;
  codigos: number[];
  capacidad?: Capability;
  componente: ComponentType;
}

const seccionesNomina: SeccionNomina[] = [
  { id: "proceso", nombre: "Nóminas", icono: FiDollarSign, codigos: [525, 528], componente: ProcesoNomina },
  { id: "registros", nombre: "Ingresos / deducciones", icono: FiRepeat, codigos: [527, 575], componente: RegistrosNomina },
  { id: "prestamos", nombre: "Préstamos", icono: FiCreditCard, codigos: [526, 576], componente: PrestamosNomina },
  // Recursos humanos (sin códigos propios en invdbfprogramas: procesos padre 500/525/526/551). Ver specs/migration/rrhh-spec.md.
  { id: "cobros", nombre: "Cobros de préstamos", icono: FiInbox, codigos: [526], capacidad: "create", componente: CobrosNomina },
  { id: "vacaciones", nombre: "Vacaciones", icono: FiCalendar, codigos: [500, 525], componente: VacacionesNomina },
  { id: "novedades", nombre: "Licencias y ausencias", icono: FiList, codigos: [500], componente: NovedadesNomina },
  { id: "salidas", nombre: "Sueldos y salidas", icono: FiUserX, codigos: [500], componente: SalidasNomina },
  { id: "regalia", nombre: "Regalía", icono: FiGift, codigos: [551], capacidad: "print", componente: RegaliaNomina },
  { id: "catalogos", nombre: "Catálogos", icono: FiFolder, codigos: [501, 502, 503, 504], componente: CatalogosNomina },
  { id: "tipos", nombre: "Tipos ingreso/deducción", icono: FiList, codigos: [505], componente: TiposNomina },
  { id: "isr", nombre: "Retención ISR", icono: FiPercent, codigos: [529], componente: IsrNomina },
  { id: "reportes", nombre: "Reportes", icono: FiBarChart2, codigos: [550, 551], capacidad: "print", componente: ReportesNomina },
];

export default function NominaPage() {
  const sesion = useAppStore((state) => state.sesion);
  const { seccion } = useParams();
  const navigate = useNavigate();
  const permitidas = seccionesNomina.filter((item) => item.codigos.some((codigo) => hasAccess(sesion, codigo, item.capacidad ?? "consult")));
  const activa = permitidas.find((item) => item.id === seccion) ?? permitidas[0];
  const verEmpleados = hasAccess(sesion, 500);

  useEffect(() => {
    if (activa && seccion !== activa.id) navigate(`/nomina/${activa.id}`, { replace: true });
  }, [activa, seccion, navigate]);

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <PageHeader id="nomina-titulo" context="Recursos humanos" title="Nómina" description="Empleados, catálogos, préstamos y cobros, ingresos/deducciones, creación y cierre de nómina, vacaciones, licencias, salidas, regalía y reportes."
        action={verEmpleados ? <Link to="/empleados" className="inline-flex min-h-11 items-center gap-2 rounded-xl border border-border px-4 text-sm font-semibold hover:bg-muted"><FiBriefcase aria-hidden="true" /> Empleados</Link> : null} />
      <div role="tablist" aria-label="Secciones de nómina" className="flex w-full gap-1 overflow-x-auto rounded-2xl border border-border bg-card p-1.5 shadow-sm">
        {permitidas.map((item) => (
          <button key={item.id} type="button" role="tab" aria-selected={activa?.id === item.id} onClick={() => navigate(`/nomina/${item.id}`)}
            className={`inline-flex min-h-11 shrink-0 items-center gap-2 rounded-xl px-4 text-sm font-semibold transition ${activa?.id === item.id ? "bg-primary text-primary-foreground shadow-sm" : "text-muted-foreground hover:bg-muted hover:text-foreground"}`}>
            <item.icono aria-hidden="true" /> {item.nombre}
          </button>
        ))}
      </div>
      {activa ? <activa.componente key={activa.id} /> : <p className="text-sm text-muted-foreground">No tiene permisos para las secciones de nómina.</p>}
    </div>
  );
}
