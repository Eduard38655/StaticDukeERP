import { useCallback, useState } from "react";
import { FiPrinter } from "react-icons/fi";
import { Link } from "react-router-dom";
import { useAccess } from "@/modules/security/useAccess";
import { BalanceEmpleadoTarjeta } from "./CobrosNomina";
import { fechaIso } from "./nominaLogic";
import { EstadoCarga, Seccion, botonSecundario } from "./NominaUi";
import NovedadesNomina from "./NovedadesNomina";
import { rrhhApi } from "./rrhhApi";
import SalidasNomina from "./SalidasNomina";
import { useCarga } from "./useCarga";
import VacacionesNomina from "./VacacionesNomina";

type Vista = "vacaciones" | "novedades" | "salida" | "prestamos";

const vistas: { id: Vista; texto: string }[] = [
  { id: "vacaciones", texto: "Vacaciones" },
  { id: "novedades", texto: "Licencias y ausencias" },
  { id: "salida", texto: "Sueldo y salida" },
  { id: "prestamos", texto: "Balance y estado" },
];

/** Pestaña "Recursos humanos" del perfil del empleado (/empleados/:id). Reutiliza las secciones del área /nomina. */
export default function EmpleadoRrhh({ codigoEmpleado }: { codigoEmpleado: number }) {
  const [vista, setVista] = useState<Vista>("vacaciones");
  return (
    <div className="space-y-4">
      <div role="tablist" aria-label="Recursos humanos del empleado" className="flex gap-1 overflow-x-auto rounded-xl border border-border bg-card p-1">
        {vistas.map((item) => (
          <button key={item.id} type="button" role="tab" aria-selected={vista === item.id} onClick={() => setVista(item.id)}
            className={`inline-flex min-h-11 shrink-0 items-center rounded-lg px-4 text-sm font-semibold ${vista === item.id ? "bg-primary text-primary-foreground" : "text-muted-foreground hover:bg-muted"}`}>
            {item.texto}
          </button>
        ))}
      </div>
      {vista === "vacaciones" ? <VacacionesNomina empleadoFijo={codigoEmpleado} /> : null}
      {vista === "novedades" ? <NovedadesNomina empleadoFijo={codigoEmpleado} /> : null}
      {vista === "salida" ? <SalidasNomina empleadoFijo={codigoEmpleado} /> : null}
      {vista === "prestamos" ? <BalanceEmpleado codigoEmpleado={codigoEmpleado} /> : null}
    </div>
  );
}

function BalanceEmpleado({ codigoEmpleado }: { codigoEmpleado: number }) {
  const puedeImprimir = useAccess(551, "print");
  const cargar = useCallback((signal: AbortSignal) => rrhhApi.balance(codigoEmpleado, signal), [codigoEmpleado]);
  const { datos, cargando, error, recargar } = useCarga(cargar);
  const anio = new Date().getFullYear();
  return (
    <Seccion
      titulo="Balance de préstamos y estado de cuenta"
      descripcion="Balance calculado por pa_nom_empleados_balance, comparado con la ficha y los préstamos activos (nomrepestado001)."
      accion={puedeImprimir ? <Link className={botonSecundario} to={`/nomina/imprimir/estado?codigoEmpleado=${codigoEmpleado}&desde=${anio}-01-01&hasta=${fechaIso(new Date())}`}><FiPrinter aria-hidden="true" /> Estado de cuenta</Link> : null}
    >
      <EstadoCarga cargando={cargando} error={error} onReintentar={recargar} />
      {datos ? <BalanceEmpleadoTarjeta balance={datos} /> : null}
    </Seccion>
  );
}
