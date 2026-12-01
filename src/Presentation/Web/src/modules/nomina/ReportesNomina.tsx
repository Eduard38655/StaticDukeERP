import { useEffect, useState, type ReactNode } from "react";
import { FiPrinter } from "react-icons/fi";
import { Link } from "react-router-dom";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import { nominaApi, type Catalogo, type NominaResumen } from "./nominaApi";
import { esCancelacion, fechaIso, formatoFecha, formatoMonto, meses } from "./nominaLogic";
import { Campo, Seccion, botonSecundario, inputClass } from "./NominaUi";
import { SelectorEmpleado } from "./SelectorEmpleado";

const consulta = (params: Record<string, string | number | null | undefined>) =>
  new URLSearchParams(Object.entries(params).filter(([, valor]) => valor !== null && valor !== undefined && valor !== "").map(([clave, valor]) => [clave, String(valor)])).toString();

function Enlace({ to, children }: { to: string; children: ReactNode }) {
  return <Link className={botonSecundario} to={to}><FiPrinter aria-hidden="true" /> {children}</Link>;
}

/** 550 Reporte de empleados y 551 reportes de nómina/préstamos (FRX nomrep*). */
export default function ReportesNomina() {
  const puedeEmpleados = useAccess(550, "print");
  const puedeNomina = useAccess(551, "print");
  return (
    <div className="grid gap-4 xl:grid-cols-2">
      {puedeEmpleados ? <ReporteEmpleados /> : null}
      {puedeNomina ? <ReportesDeNomina /> : null}
      {puedeNomina ? <ReportesPrestamos /> : null}
    </div>
  );
}

function ReporteEmpleados() {
  const [estado, setEstado] = useState("0");
  const [departamento, setDepartamento] = useState("");
  const [tipoNomina, setTipoNomina] = useState("");
  const [mes, setMes] = useState(String(new Date().getMonth() + 1));
  const [departamentos, setDepartamentos] = useState<Catalogo[]>([]);
  const [tipos, setTipos] = useState<Catalogo[]>([]);

  useEffect(() => {
    const controller = new AbortController();
    nominaApi.catalogo("departments", controller.signal).then(setDepartamentos).catch((error: unknown) => { if (!esCancelacion(error)) setDepartamentos([]); });
    nominaApi.catalogo("payroll-types", controller.signal).then(setTipos).catch((error: unknown) => { if (!esCancelacion(error)) setTipos([]); });
    return () => controller.abort();
  }, []);

  const filtros = consulta({ nulo: estado === "todos" ? null : estado, departamento, tipoNomina });
  return (
    <Seccion titulo="Empleados (550)" descripcion="Listado, listado con sueldo, plantilla y cumpleaños del mes.">
      <div className="grid gap-3 sm:grid-cols-3">
        <div className="space-y-1.5"><span className="text-sm font-medium">Estado</span>
          <SearchableSelect label="Estado" placeholder="Estado" value={estado} options={[{ value: "0", text: "Activos" }, { value: "1", text: "Inactivos" }, { value: "todos", text: "Todos" }]} onChange={setEstado} />
        </div>
        <div className="space-y-1.5"><span className="text-sm font-medium">Departamento</span>
          <SearchableSelect label="Departamento" placeholder="Todos" value={departamento} options={[{ value: "", text: "Todos" }, ...departamentos.map((item) => ({ value: String(item.codigo), text: item.descripcion }))]} onChange={setDepartamento} />
        </div>
        <div className="space-y-1.5"><span className="text-sm font-medium">Tipo de nómina</span>
          <SearchableSelect label="Tipo de nómina" placeholder="Todos" value={tipoNomina} options={[{ value: "", text: "Todos" }, ...tipos.map((item) => ({ value: String(item.codigo), text: item.descripcion }))]} onChange={setTipoNomina} />
        </div>
      </div>
      <div className="flex flex-wrap gap-2">
        <Enlace to={`/nomina/imprimir/empleados-listado?${filtros}`}>Listado</Enlace>
        <Enlace to={`/nomina/imprimir/empleados-sueldo?${filtros}`}>Con sueldo</Enlace>
        <Enlace to={`/nomina/imprimir/empleados-plantilla?${filtros}`}>Plantilla</Enlace>
      </div>
      <div className="grid items-end gap-2 sm:grid-cols-[1fr_auto]">
        <div className="space-y-1.5"><span className="text-sm font-medium">Mes de cumpleaños</span>
          <SearchableSelect label="Mes" placeholder="Mes" value={mes} options={meses.map((nombre, indice) => ({ value: String(indice + 1), text: nombre }))} onChange={setMes} />
        </div>
        <Enlace to={`/nomina/imprimir/empleados-cumpleanos?${consulta({ mesNacimiento: mes, nulo: 0, departamento, tipoNomina })}`}>Cumpleaños</Enlace>
      </div>
    </Seccion>
  );
}

function ReportesDeNomina() {
  const anio = new Date().getFullYear();
  const [desde, setDesde] = useState(`${anio}-01-01`);
  const [hasta, setHasta] = useState(fechaIso(new Date()));
  const [numero, setNumero] = useState("");
  const [empleado, setEmpleado] = useState<number | null>(null);
  const [nominas, setNominas] = useState<NominaResumen[]>([]);

  useEffect(() => {
    const controller = new AbortController();
    nominaApi.nominas({ desde, hasta }, controller.signal).then(setNominas).catch((error: unknown) => { if (!esCancelacion(error)) setNominas([]); });
    return () => controller.abort();
  }, [desde, hasta]);

  return (
    <Seccion titulo="Nómina (551)" descripcion="Nómina general, sobres de pago, firmas, pagos por cuenta, distribución de monedas y detalle por empleado.">
      <div className="grid gap-3 sm:grid-cols-2">
        <Campo etiqueta="Desde"><input className={inputClass} type="date" value={desde} onChange={(event) => setDesde(event.target.value)} /></Campo>
        <Campo etiqueta="Hasta"><input className={inputClass} type="date" value={hasta} onChange={(event) => setHasta(event.target.value)} /></Campo>
      </div>
      <Enlace to={`/nomina/imprimir/nominas?${consulta({ desde, hasta })}`}>Nómina general del período</Enlace>
      <div className="space-y-1.5"><span className="text-sm font-medium">Nómina</span>
        <SearchableSelect label="Nómina" placeholder="Seleccionar nómina" value={numero}
          options={nominas.map((nomina) => ({ value: String(nomina.numero), text: `${nomina.numero} · ${formatoFecha(nomina.fechaInicial)} – ${formatoFecha(nomina.fechaFinal)} · ${formatoMonto(nomina.total)}` }))}
          onChange={setNumero} />
      </div>
      {numero ? (
        <div className="flex flex-wrap gap-2">
          <Enlace to={`/nomina/imprimir/nomina?numero=${numero}&formato=detalle`}>Detalle</Enlace>
          <Enlace to={`/nomina/imprimir/nomina?numero=${numero}&formato=sobres`}>Sobres de pago</Enlace>
          <Enlace to={`/nomina/imprimir/nomina?numero=${numero}&formato=volantes`}>Volantes por tipo</Enlace>
          <Enlace to={`/nomina/imprimir/nomina?numero=${numero}&formato=firmas`}>Firmas</Enlace>
          <Enlace to={`/nomina/imprimir/nomina?numero=${numero}&formato=pagos`}>Pagos por cuenta</Enlace>
          <Enlace to={`/nomina/imprimir/nomina?numero=${numero}&formato=monedas`}>Distribución de monedas</Enlace>
        </div>
      ) : null}
      <div className="grid items-end gap-2 sm:grid-cols-[1fr_auto]">
        <SelectorEmpleado valor={empleado} incluirInactivos etiqueta="Detalle de pagos por empleado" onChange={(codigo) => setEmpleado(codigo)} />
        <Enlace to={`/nomina/imprimir/historial?${consulta({ codigoEmpleado: empleado, desde, hasta })}`}>Detalle por empleado</Enlace>
      </div>
    </Seccion>
  );
}

function ReportesPrestamos() {
  const [desde, setDesde] = useState(`${new Date().getFullYear()}-01-01`);
  const [hasta, setHasta] = useState(fechaIso(new Date()));
  const filtros = consulta({ desde, hasta });
  return (
    <Seccion titulo="Préstamos (551)" descripcion="Listado, por empleado, resumido, balance a la fecha y cobros. El estado por empleado se imprime desde Préstamos.">
      <div className="grid gap-3 sm:grid-cols-2">
        <Campo etiqueta="Desde"><input className={inputClass} type="date" value={desde} onChange={(event) => setDesde(event.target.value)} /></Campo>
        <Campo etiqueta="Hasta"><input className={inputClass} type="date" value={hasta} onChange={(event) => setHasta(event.target.value)} /></Campo>
      </div>
      <div className="flex flex-wrap gap-2">
        <Enlace to={`/nomina/imprimir/prestamos?${filtros}&incluirAnulados=true`}>Listado</Enlace>
        <Enlace to={`/nomina/imprimir/prestamos?${filtros}&incluirAnulados=true&formato=empleado`}>Por empleado</Enlace>
        <Enlace to={`/nomina/imprimir/prestamos?soloConBalance=true&formato=resumido`}>Resumido con balance</Enlace>
        <Enlace to={`/nomina/imprimir/balances?aLaFecha=${hasta}`}>Balance a la fecha</Enlace>
        <Enlace to={`/nomina/imprimir/cobros?${filtros}`}>Cobros</Enlace>
      </div>
    </Seccion>
  );
}
