import { useCallback, type ReactNode } from "react";
import { Link, useParams, useSearchParams } from "react-router-dom";
import { nominaApi, type EmpleadoReporte, type HistorialNomina, type NominaDetalle, type Prestamo } from "./nominaApi";
import {
  billetes,
  columnasNomina,
  diaCumpleanos,
  distribucionMonedas,
  estadoConAcumulado,
  formatoFecha,
  formatoMonto,
  meses,
  monedas,
  prestamosResumidos,
  sumarColumnas,
  type ColumnasNomina,
} from "./nominaLogic";
import { EstadoCarga, botonPrimario, botonSecundario } from "./NominaUi";
import { useCarga } from "./useCarga";
import RrhhPrintPage from "./RrhhPrintPage";

const tabla = "w-full border-collapse text-xs [&_td]:border-b [&_td]:border-slate-200 [&_td]:px-2 [&_td]:py-1 [&_th]:border-b-2 [&_th]:border-slate-500 [&_th]:px-2 [&_th]:py-1 [&_th]:text-left";
const num = "text-right tabular-nums whitespace-nowrap";
const numero = (valor: string | null) => (valor ? Number(valor) || undefined : undefined);
const entero = (valor: string | null) => (valor === null || valor === "" || !Number.isFinite(Number(valor)) ? undefined : Number(valor));

function Hoja({ titulo, subtitulo, apaisado = false, listo, children }: { titulo: string; subtitulo?: string; apaisado?: boolean; listo: boolean; children: ReactNode }) {
  return (
    <section className={`mx-auto min-w-0 space-y-4 ${apaisado ? "max-w-6xl" : "max-w-4xl"}`}>
      <div className="flex flex-wrap items-center justify-between gap-3 print:hidden">
        <Link to="/nomina/reportes" className={botonSecundario}>Volver a reportes</Link>
        <button type="button" className={botonPrimario} disabled={!listo} onClick={() => window.print()}>Imprimir / Guardar PDF</button>
      </div>
      <article className="rounded-xl border border-border bg-white p-4 text-slate-950 sm:p-6 print:border-0 print:p-0">
        <header className="mb-4 flex flex-wrap items-start justify-between gap-2 border-b border-slate-300 pb-3">
          <div><p className="text-xs uppercase tracking-wide">DukeERP · Nómina</p><h1 className="text-lg font-bold">{titulo}</h1>{subtitulo ? <p className="text-sm">{subtitulo}</p> : null}</div>
          <p className="text-xs">Fecha: {new Date().toLocaleDateString("es-DO")} · Hora: {new Date().toLocaleTimeString("es-DO")}</p>
        </header>
        <div className="overflow-x-auto">{children}</div>
      </article>
      <style>{`@media print { @page { size: letter ${apaisado ? "landscape" : "portrait"}; margin: 10mm; } }`}</style>
    </section>
  );
}

export default function NominaPrintPage() {
  const { reporte = "" } = useParams();
  if (reporte.startsWith("rrhh-")) return <RrhhPrintPage reporte={reporte} />;
  if (reporte.startsWith("empleados-")) return <ReporteEmpleados formato={reporte.slice("empleados-".length)} />;
  if (reporte === "nomina") return <ReporteNomina />;
  if (reporte === "nominas") return <ReporteNominas />;
  if (reporte === "historial") return <ReporteHistorial />;
  if (reporte === "prestamos") return <ReportePrestamos />;
  if (reporte === "balances") return <ReporteBalances />;
  if (reporte === "cobros") return <ReporteCobros />;
  if (reporte === "estado") return <ReporteEstado />;
  return <Hoja titulo="Reporte no disponible" listo={false}><p className="text-sm">El reporte solicitado no existe.</p></Hoja>;
}

// ------------------------------------------------------------------ 550 Empleados (nomrepempleados001, nomrepempleados002, nomrepempleados003, nomrepempleados004)

function ReporteEmpleados({ formato }: { formato: string }) {
  const [params] = useSearchParams();
  const nulo = entero(params.get("nulo"));
  const departamento = numero(params.get("departamento"));
  const tipoNomina = numero(params.get("tipoNomina"));
  const mes = numero(params.get("mesNacimiento"));
  const cargar = useCallback(
    (signal: AbortSignal) => nominaApi.reporteEmpleados({ nulo, departamento, tipoNomina, mesNacimiento: mes }, signal),
    [nulo, departamento, tipoNomina, mes],
  );
  const { datos, cargando, error, recargar } = useCarga(cargar);
  const anio = new Date().getFullYear();
  const titulo = { listado: "Listado de empleados", sueldo: "Listado de empleados con sueldo", plantilla: "Plantilla de empleados", cumpleanos: "Listado de cumpleaños de empleados" }[formato] ?? "Empleados";
  const filas = datos ?? [];
  return (
    <Hoja titulo={titulo} subtitulo={formato === "cumpleanos" && mes ? `Para el mes de ${meses[mes - 1]} del ${anio}` : undefined} apaisado={formato === "sueldo"} listo={Boolean(datos)}>
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} />
      {filas.length ? (
        formato === "plantilla" ? (
          <div className="space-y-3">{filas.map((empleado) => <FichaEmpleado key={empleado.codigo} empleado={empleado} />)}</div>
        ) : (
          <table className={tabla}>
            <thead>
              {formato === "sueldo" ? <tr><th>Código</th><th>Cédula</th><th>Nombre</th><th>Departamento</th><th>Cargo</th><th className={num}>Sueldo</th><th /></tr>
                : formato === "cumpleanos" ? <tr><th>Código</th><th>Nombre</th><th>Cargo</th><th>Día</th><th className={num}>Fecha</th></tr>
                  : <tr><th>Código</th><th>Nombre</th><th>Dirección</th><th>Teléfono</th></tr>}
            </thead>
            <tbody>
              {filas.map((empleado) => (
                <tr key={empleado.codigo}>
                  <td>{String(empleado.codigo).padStart(5, "0")}</td>
                  {formato === "sueldo" ? (
                    <><td>{empleado.cedula}</td><td>{empleado.nombre}</td><td>{empleado.departamento}</td><td>{empleado.cargo}</td><td className={num}>{formatoMonto(empleado.sueldo)}</td><td>{empleado.nulo ? "NULO" : ""}</td></>
                  ) : formato === "cumpleanos" ? (
                    <><td>{empleado.nombre}</td><td>{empleado.cargo}</td><td>{empleado.fechaNacimiento ? diaCumpleanos(empleado.fechaNacimiento, anio) : ""}</td><td className={num}>{empleado.fechaNacimiento ? Number(empleado.fechaNacimiento.slice(8, 10)) : ""}</td></>
                  ) : (
                    <><td>{empleado.nombre}</td><td>{empleado.direccion}</td><td>{empleado.telefono}</td></>
                  )}
                </tr>
              ))}
            </tbody>
            {formato === "sueldo" ? <tfoot><tr className="font-bold"><td colSpan={5}>Total sueldos (activos)</td><td className={num}>{formatoMonto(filas.filter((e) => !e.nulo).reduce((suma, e) => suma + e.sueldo, 0))}</td><td /></tr></tfoot> : null}
          </table>
        )
      ) : null}
      {datos ? <p className="mt-3 text-sm font-semibold">Cantidad de empleados: {filas.length}</p> : null}
      {formato === "sueldo" && datos ? <div className="mt-10 grid grid-cols-2 gap-8 text-center text-xs"><p className="border-t border-slate-500 pt-1">Realizado por</p><p className="border-t border-slate-500 pt-1">Revisado por</p></div> : null}
    </Hoja>
  );
}

function FichaEmpleado({ empleado }: { empleado: EmpleadoReporte }) {
  const dato = (etiqueta: string, valor: ReactNode) => <p><span className="inline-block w-28 text-slate-600">{etiqueta}</span> {valor}</p>;
  return (
    <div className="break-inside-avoid border-b border-dashed border-slate-400 pb-3 text-xs">
      <p className="font-bold">[{empleado.codigo}] {empleado.nombre}{empleado.nulo ? " · NULO" : ""}</p>
      <div className="grid gap-x-6 sm:grid-cols-2">
        {dato("Cédula", empleado.cedula)}
        {dato("Dirección", empleado.direccion)}
        {dato("Teléfono", `${empleado.telefono}${empleado.celular ? ` · Cel. ${empleado.celular}` : ""}`)}
        {dato("Cuenta banc.", empleado.cuentaBanco)}
        {dato("Nómina", empleado.tipoNomina)}
        {dato("Departamento", empleado.departamento)}
        {dato("Cargo", empleado.cargo)}
        {dato("Sueldo", formatoMonto(empleado.sueldo))}
        {dato("Cuota / Bal.", `${formatoMonto(empleado.cuotaPrestamo)} / ${formatoMonto(empleado.balance)}`)}
        {dato("Fecha nac.", formatoFecha(empleado.fechaNacimiento))}
      </div>
    </div>
  );
}

// ------------------------------------------------------------------ 551 Nómina (nomrepnomina003, nomrepnomina004 sobres, nomrepnomina005 volantes, nomrepnomina006, nomrepnomina008 pagos)

function FilaColumnas({ columnas }: { columnas: ColumnasNomina }) {
  return (
    <>
      <td className={num}>{formatoMonto(columnas.sueldo)}</td><td className={num}>{formatoMonto(columnas.extras)}</td>
      <td className={num}>{formatoMonto(columnas.afp)}</td><td className={num}>{formatoMonto(columnas.sfs)}</td>
      <td className={num}>{formatoMonto(columnas.isr)}</td><td className={num}>{formatoMonto(columnas.prestamos)}</td>
      <td className={num}>{formatoMonto(columnas.otros)}</td><td className={`${num} font-semibold`}>{formatoMonto(columnas.neto)}</td>
    </>
  );
}
const encabezadoColumnas = <><th className={num}>Sueldos</th><th className={num}>Extras</th><th className={num}>AFP</th><th className={num}>SFS</th><th className={num}>ISR</th><th className={num}>Prést.</th><th className={num}>Otros</th><th className={num}>Neto</th></>;

function ReporteNomina() {
  const [params] = useSearchParams();
  const numeroNomina = Number(params.get("numero")) || 0;
  const formato = params.get("formato") ?? "detalle";
  const cargar = useCallback((signal: AbortSignal) => nominaApi.nomina(numeroNomina, signal), [numeroNomina]);
  const { datos, cargando, error, recargar } = useCarga(numeroNomina ? cargar : null);
  const titulos: Record<string, string> = {
    detalle: "Nómina · detalle por empleado", sobres: "Sobres de pago", volantes: "Sobres de pago por tipo", firmas: "Firma de empleados",
    pagos: "Detalle de pagos por empleados", monedas: "Distribución de monedas",
  };
  const encabezado = datos?.encabezado;
  return (
    <Hoja titulo={`${titulos[formato] ?? "Nómina"} · Nómina ${numeroNomina}`} subtitulo={encabezado ? `Desde ${formatoFecha(encabezado.fechaInicial)} hasta ${formatoFecha(encabezado.fechaFinal)}` : undefined} apaisado={formato === "detalle"} listo={Boolean(datos)}>
      <EstadoCarga cargando={cargando} error={error} onReintentar={recargar} />
      {datos ? <CuerpoNomina formato={formato} datos={datos} /> : null}
    </Hoja>
  );
}

function CuerpoNomina({ formato, datos }: { formato: string; datos: NominaDetalle }) {
  const filas = datos.empleados.map((empleado) => ({ empleado, columnas: columnasNomina(empleado.desglose) }));
  const totales = sumarColumnas(filas.map((fila) => fila.columnas));
  if (formato === "sobres" || formato === "volantes") {
    return (
      <div className="grid gap-4 sm:grid-cols-2 print:grid-cols-2">
        {filas.map(({ empleado, columnas }) => (
          <div key={empleado.codigoEmpleado} className="break-inside-avoid rounded border border-slate-400 p-3 text-xs">
            <p className="font-bold">SOBRE DE PAGO · NÓMINA {datos.encabezado.numero}</p>
            <p>{empleado.nombre} {empleado.cedula}</p>
            <p>Desde {formatoFecha(datos.encabezado.fechaInicial)} hasta {formatoFecha(datos.encabezado.fechaFinal)}</p>
            <table className="mt-2 w-full"><tbody>
              {formato === "volantes"
                ? empleado.desglose.map((linea) => <tr key={linea.codigoTipo}><td>{linea.descripcion}</td><td className={num}>{linea.funcion === 1 ? "+" : "−"}{formatoMonto(linea.valor)}</td></tr>)
                : ([["Sueldo", columnas.sueldo], ["Extras", columnas.extras], ["AFP", columnas.afp], ["SFS", columnas.sfs], ["Préstamo", columnas.prestamos], ["ISR", columnas.isr], ["Otros", columnas.otros]] as const)
                  .map(([etiqueta, valor]) => <tr key={etiqueta}><td>{etiqueta}</td><td className={num}>{formatoMonto(valor)}</td></tr>)}
              <tr className="font-bold"><td>TOTAL</td><td className={`${num} border-t border-slate-500`}>{formatoMonto(empleado.neto)}</td></tr>
            </tbody></table>
            <p className="mt-6 border-t border-slate-500 pt-1 text-center">Firma</p>
          </div>
        ))}
      </div>
    );
  }
  if (formato === "firmas") {
    return (
      <table className={tabla}>
        <thead><tr><th>Empleado</th><th>Cédula</th><th className="w-1/3">Firma</th></tr></thead>
        <tbody>{filas.map(({ empleado }) => <tr key={empleado.codigoEmpleado} className="h-10"><td>{empleado.nombre}</td><td>{empleado.cedula}</td><td className="border-b border-slate-500" /></tr>)}</tbody>
        <tfoot><tr><td colSpan={3} className="pt-2 font-semibold">Cantidad de empleados: {filas.length}</td></tr></tfoot>
      </table>
    );
  }
  if (formato === "pagos") {
    return (
      <table className={tabla}>
        <thead><tr><th>Cód.</th><th>Nombre</th><th>Cuenta</th><th className={num}>Monto</th></tr></thead>
        <tbody>{filas.map(({ empleado }) => <tr key={empleado.codigoEmpleado}><td>{empleado.codigoEmpleado}</td><td>{empleado.nombre}</td><td>{empleado.cuentaBanco}</td><td className={num}>{formatoMonto(empleado.neto)}</td></tr>)}</tbody>
        <tfoot><tr className="font-bold"><td colSpan={3}>Cant. registros: {filas.length}</td><td className={num}>{formatoMonto(totales.neto)}</td></tr></tfoot>
      </table>
    );
  }
  if (formato === "monedas") {
    const distribucion = distribucionMonedas(filas.map(({ empleado }) => empleado.neto));
    return (
      <div className="grid gap-6 sm:grid-cols-2">
        <table className={tabla}><thead><tr><th colSpan={3}>Pesos</th></tr></thead><tbody>{billetes.map((billete) => <tr key={billete}><td className={num}>{distribucion.billetes[billete]}</td><td>× {billete}</td><td className={num}>{formatoMonto(distribucion.billetes[billete] * billete)}</td></tr>)}</tbody>
          <tfoot><tr className="font-bold"><td colSpan={2}>Total pesos</td><td className={num}>{formatoMonto(distribucion.enteros)}</td></tr></tfoot></table>
        <table className={tabla}><thead><tr><th colSpan={3}>Centavos</th></tr></thead><tbody>{monedas.map((moneda) => <tr key={moneda}><td className={num}>{distribucion.monedas[moneda]}</td><td>× {moneda.toFixed(2)}</td><td className={num}>{formatoMonto(distribucion.monedas[moneda] * moneda)}</td></tr>)}</tbody>
          <tfoot><tr className="font-bold"><td colSpan={2}>Total centavos</td><td className={num}>{formatoMonto(distribucion.centavos)}</td></tr><tr className="font-bold"><td colSpan={2}>Total RD$</td><td className={num}>{formatoMonto(distribucion.enteros + distribucion.centavos)}</td></tr></tfoot></table>
      </div>
    );
  }
  return (
    <table className={tabla}>
      <thead><tr><th>Empleado</th>{encabezadoColumnas}</tr></thead>
      <tbody>{filas.map(({ empleado, columnas }) => <tr key={empleado.codigoEmpleado}><td>{empleado.nombre} [{empleado.codigoEmpleado}]</td><FilaColumnas columnas={columnas} /></tr>)}</tbody>
      <tfoot><tr className="font-bold"><td>Totales · {filas.length} empleados</td><FilaColumnas columnas={totales} /></tr></tfoot>
    </table>
  );
}

/** nomrepnomina001: nómina general por período (una fila por nómina). */
function ReporteNominas() {
  const [params] = useSearchParams();
  const desde = params.get("desde") ?? "";
  const hasta = params.get("hasta") ?? "";
  const cargar = useCallback((signal: AbortSignal) => nominaApi.historial({ desde, hasta }, signal), [desde, hasta]);
  const { datos, cargando, error, recargar } = useCarga(desde && hasta ? cargar : null);
  const porNomina = new Map<number, { fila: HistorialNomina; columnas: ColumnasNomina[]; empleados: number }>();
  for (const fila of datos ?? []) {
    const actual = porNomina.get(fila.numero) ?? { fila, columnas: [], empleados: 0 };
    actual.columnas.push(columnasNomina(fila.desglose));
    actual.empleados += 1;
    porNomina.set(fila.numero, actual);
  }
  const resumen = [...porNomina.values()].sort((a, b) => a.fila.numero - b.fila.numero).map((item) => ({ ...item, total: sumarColumnas(item.columnas) }));
  const general = sumarColumnas(resumen.map((item) => item.total));
  return (
    <Hoja titulo="Nómina general" subtitulo={`Desde ${formatoFecha(desde)} hasta ${formatoFecha(hasta)}`} apaisado listo={Boolean(datos)}>
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} />
      {resumen.length ? (
        <>
          <table className={tabla}>
            <thead><tr><th>Nómina</th><th>Desde</th><th>Hasta</th><th className={num}>Emp.</th>{encabezadoColumnas}</tr></thead>
            <tbody>{resumen.map((item) => <tr key={item.fila.numero}><td>{item.fila.numero}</td><td>{formatoFecha(item.fila.fechaInicial)}</td><td>{formatoFecha(item.fila.fechaFinal)}</td><td className={num}>{item.empleados}</td><FilaColumnas columnas={item.total} /></tr>)}</tbody>
            <tfoot><tr className="font-bold"><td colSpan={4}>Totales</td><FilaColumnas columnas={general} /></tr></tfoot>
          </table>
          <dl className="mt-4 grid max-w-sm grid-cols-2 gap-1 text-sm"><dt>Total ingresos</dt><dd className={num}>{formatoMonto(general.ingresos)}</dd><dt>Total deducciones</dt><dd className={num}>{formatoMonto(general.deducciones)}</dd><dt className="font-bold">Total general</dt><dd className={`${num} font-bold`}>{formatoMonto(general.neto)}</dd></dl>
        </>
      ) : null}
    </Hoja>
  );
}

/** nomrepnomina007: detalle de pagos por empleado en un período. */
function ReporteHistorial() {
  const [params] = useSearchParams();
  const desde = params.get("desde") ?? "";
  const hasta = params.get("hasta") ?? "";
  const codigo = numero(params.get("codigoEmpleado"));
  const cargar = useCallback((signal: AbortSignal) => nominaApi.historial({ codigoEmpleado: codigo, desde, hasta }, signal), [codigo, desde, hasta]);
  const { datos, cargando, error, recargar } = useCarga(desde && hasta ? cargar : null);
  const grupos = new Map<number, HistorialNomina[]>();
  (datos ?? []).forEach((fila) => grupos.set(fila.codigoEmpleado, [...(grupos.get(fila.codigoEmpleado) ?? []), fila]));
  return (
    <Hoja titulo="Detalle de pagos por empleados" subtitulo={`Desde ${formatoFecha(desde)} hasta ${formatoFecha(hasta)}`} apaisado listo={Boolean(datos)}>
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} />
      <div className="space-y-5">
        {[...grupos.entries()].map(([codigoEmpleado, filas]) => {
          const columnas = filas.map((fila) => columnasNomina(fila.desglose));
          return (
            <section key={codigoEmpleado} className="break-inside-avoid">
              <h2 className="font-bold">{filas[0].nombre} [{codigoEmpleado}]</h2>
              <table className={tabla}>
                <thead><tr><th>Nómina</th><th>Desde</th><th>Hasta</th>{encabezadoColumnas}</tr></thead>
                <tbody>{filas.map((fila, indice) => <tr key={fila.numero}><td>{fila.numero}</td><td>{formatoFecha(fila.fechaInicial)}</td><td>{formatoFecha(fila.fechaFinal)}</td><FilaColumnas columnas={columnas[indice]} /></tr>)}</tbody>
                <tfoot><tr className="font-bold"><td colSpan={3}>Cant. registros: {filas.length}</td><FilaColumnas columnas={sumarColumnas(columnas)} /></tr></tfoot>
              </table>
            </section>
          );
        })}
      </div>
    </Hoja>
  );
}

// ------------------------------------------------------------------ Préstamos (nomrepprestamos001, nomrepprestamos002, nomrepprestamos003, nomrepprestamo_balance_fecha001, nomrepestado001, nomrepcobros001)

function ReportePrestamos() {
  const [params] = useSearchParams();
  const formato = params.get("formato") ?? "listado";
  const codigoEmpleado = numero(params.get("codigoEmpleado"));
  const desde = params.get("desde") ?? undefined;
  const hasta = params.get("hasta") ?? undefined;
  const incluirAnulados = params.get("incluirAnulados") === "true";
  const soloConBalance = params.get("soloConBalance") === "true";
  const cargar = useCallback(
    (signal: AbortSignal) => nominaApi.prestamos({ codigoEmpleado, desde, hasta, incluirAnulados, soloConBalance }, signal),
    [codigoEmpleado, desde, hasta, incluirAnulados, soloConBalance],
  );
  const { datos, cargando, error, recargar } = useCarga(cargar);
  const activos = (datos ?? []).filter((prestamo) => prestamo.nulo === 0);
  const titulo = formato === "empleado" ? "Listado de préstamos por empleado" : formato === "resumido" ? "Listado de préstamos resumido por empleado" : "Listado de préstamos";
  const subtitulo = desde || hasta ? `Desde ${formatoFecha(desde)} hasta ${formatoFecha(hasta)}` : undefined;
  const grupos = new Map<number, Prestamo[]>();
  (datos ?? []).forEach((prestamo) => grupos.set(prestamo.codigoEmpleado, [...(grupos.get(prestamo.codigoEmpleado) ?? []), prestamo]));
  const resumidos = formato === "resumido" ? prestamosResumidos(datos ?? []) : [];
  return (
    <Hoja titulo={titulo} subtitulo={subtitulo} listo={Boolean(datos)}>
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} />
      {datos?.length ? (
        formato === "empleado" ? (
          <div className="space-y-4">
            {[...grupos.entries()].map(([codigo, prestamos]) => (
              <section key={codigo} className="break-inside-avoid">
                <h2 className="font-bold">[{codigo}] {prestamos[0].nombreEmpleado}</h2>
                <p className="text-xs">Departamento: {prestamos[0].departamento}</p>
                <table className={tabla}><thead><tr><th>Fecha</th><th>Documento</th><th>Concepto</th><th className={num}>Total</th><th className={num}>Balance</th><th /></tr></thead>
                  <tbody>{prestamos.map((prestamo) => <tr key={prestamo.numero}><td>{formatoFecha(prestamo.fecha)}</td><td>{prestamo.numero}</td><td>{prestamo.nota}</td><td className={num}>{formatoMonto(prestamo.total)}</td><td className={num}>{formatoMonto(prestamo.balance)}</td><td>{prestamo.nulo ? "NULO" : ""}</td></tr>)}</tbody>
                  <tfoot><tr className="font-bold"><td colSpan={3}>Préstamos:</td><td className={num}>{formatoMonto(prestamos.filter((p) => !p.nulo).reduce((s, p) => s + p.total, 0))}</td><td className={num}>{formatoMonto(prestamos.filter((p) => !p.nulo).reduce((s, p) => s + p.balance, 0))}</td><td /></tr></tfoot></table>
              </section>
            ))}
            <p className="text-right text-sm font-bold">Total general (balance activos): {formatoMonto(activos.reduce((s, p) => s + p.balance, 0))}</p>
          </div>
        ) : formato === "resumido" ? (
          <table className={tabla}>
            <thead><tr><th>Fecha</th><th>Documento</th><th>Empleado</th><th>Cargo / departamento</th><th className={num}>Préstamos</th><th className={num}>Balance</th></tr></thead>
            <tbody>{resumidos.map((fila) => <tr key={fila.codigoEmpleado}><td>{formatoFecha(fila.fecha)}</td><td>{fila.numero}</td><td>{fila.nombreEmpleado}</td><td>{fila.departamento}</td><td className={num}>{fila.prestamos}</td><td className={num}>{formatoMonto(fila.balance)}</td></tr>)}</tbody>
            <tfoot><tr className="font-bold"><td colSpan={5}>Total:</td><td className={num}>{formatoMonto(resumidos.reduce((s, f) => s + f.balance, 0))}</td></tr></tfoot>
          </table>
        ) : (
          <table className={tabla}>
            <thead><tr><th>Fecha</th><th>Documento</th><th>Empleado</th>{formato === "resumido" ? <th>Departamento</th> : null}<th className={num}>Total</th><th className={num}>Balance</th><th /></tr></thead>
            <tbody>{datos.map((prestamo) => <tr key={prestamo.numero}><td>{formatoFecha(prestamo.fecha)}</td><td>{prestamo.numero}</td><td>{prestamo.nombreEmpleado}</td>{formato === "resumido" ? <td>{prestamo.departamento}</td> : null}<td className={num}>{formatoMonto(prestamo.total)}</td><td className={num}>{formatoMonto(prestamo.balance)}</td><td>{prestamo.nulo ? "NULO" : ""}</td></tr>)}</tbody>
            <tfoot><tr className="font-bold"><td colSpan={formato === "resumido" ? 4 : 3}>Total:</td><td className={num}>{formatoMonto(activos.reduce((s, p) => s + p.total, 0))}</td><td className={num}>{formatoMonto(activos.reduce((s, p) => s + p.balance, 0))}</td><td /></tr></tfoot>
          </table>
        )
      ) : null}
      {datos ? <p className="mt-3 text-sm font-semibold">{formato === "resumido" ? `Cantidad de préstamos: ${activos.length} · Empleados: ${resumidos.length}` : `Préstamos activos: ${activos.length}`}</p> : null}
    </Hoja>
  );
}

function ReporteBalances() {
  const [params] = useSearchParams();
  const aLaFecha = params.get("aLaFecha") ?? undefined;
  const codigo = numero(params.get("codigoEmpleado"));
  const cargar = useCallback((signal: AbortSignal) => nominaApi.balances({ aLaFecha, codigoEmpleado: codigo }, signal), [aLaFecha, codigo]);
  const { datos, cargando, error, recargar } = useCarga(cargar);
  return (
    <Hoja titulo="Balance préstamos empleados" subtitulo={aLaFecha ? `A la fecha ${formatoFecha(aLaFecha)}` : undefined} listo={Boolean(datos)}>
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} />
      {datos?.length ? (
        <table className={tabla}><thead><tr><th>Código</th><th>Nombre</th><th className={num}>Balance</th></tr></thead>
          <tbody>{datos.map((fila) => <tr key={fila.codigoEmpleado}><td>{String(fila.codigoEmpleado).padStart(5, "0")}</td><td>{fila.nombreEmpleado}</td><td className={num}>{formatoMonto(fila.balance)}</td></tr>)}</tbody>
          <tfoot><tr className="font-bold"><td colSpan={2}>Cantidad de empleados: {datos.length} · Total:</td><td className={num}>{formatoMonto(datos.reduce((s, f) => s + f.balance, 0))}</td></tr></tfoot></table>
      ) : null}
    </Hoja>
  );
}

function ReporteCobros() {
  const [params] = useSearchParams();
  const desde = params.get("desde") ?? undefined;
  const hasta = params.get("hasta") ?? undefined;
  const codigo = numero(params.get("codigoEmpleado"));
  const cargar = useCallback((signal: AbortSignal) => nominaApi.cobros({ codigoEmpleado: codigo, desde, hasta }, signal), [codigo, desde, hasta]);
  const { datos, cargando, error, recargar } = useCarga(cargar);
  const activos = (datos ?? []).filter((cobro) => !cobro.nulo);
  return (
    <Hoja titulo="Listado de cobros de préstamos" subtitulo={`Desde ${formatoFecha(desde)} hasta ${formatoFecha(hasta)}`} listo={Boolean(datos)}>
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} />
      {datos?.length ? (
        <table className={tabla}><thead><tr><th>Fecha</th><th>Cobro</th><th>Empleado</th><th className={num}>Balance</th><th className={num}>Total</th><th /></tr></thead>
          <tbody>{datos.map((cobro) => <tr key={cobro.numero}><td>{formatoFecha(cobro.fecha)}</td><td>{cobro.numero}</td><td>{cobro.nombreEmpleado}</td><td className={num}>{formatoMonto(cobro.balanceEmpleado)}</td><td className={num}>{formatoMonto(cobro.total)}</td><td>{cobro.nulo ? "NULO" : ""}</td></tr>)}</tbody>
          <tfoot><tr className="font-bold"><td colSpan={3}>Cobros activos: {activos.length} · Total:</td><td className={num}>{formatoMonto(activos.reduce((s, c) => s + c.balanceEmpleado, 0))}</td><td className={num}>{formatoMonto(activos.reduce((s, c) => s + c.total, 0))}</td><td /></tr></tfoot></table>
      ) : null}
    </Hoja>
  );
}

/** nomrepestado001: estado de préstamos por empleado. */
function ReporteEstado() {
  const [params] = useSearchParams();
  const codigo = numero(params.get("codigoEmpleado"));
  const desde = params.get("desde") ?? "";
  const hasta = params.get("hasta") ?? "";
  const cargar = useCallback((signal: AbortSignal) => nominaApi.estadoPrestamos(codigo ?? 0, desde, hasta, signal), [codigo, desde, hasta]);
  const { datos, cargando, error, recargar } = useCarga(codigo && desde && hasta ? cargar : null);
  const estado = datos ? estadoConAcumulado(datos.balanceAnterior, datos.movimientos) : null;
  return (
    <Hoja titulo="Estado de préstamos" subtitulo={`Desde ${formatoFecha(desde)} hasta ${formatoFecha(hasta)}`} listo={Boolean(datos)}>
      <EstadoCarga cargando={cargando} error={error} onReintentar={recargar} />
      {datos && estado ? (
        <>
          <p className="mb-2 font-bold">[{datos.codigoEmpleado}] {datos.nombreEmpleado}</p>
          <table className={tabla}><thead><tr><th>Fecha</th><th>Documento</th><th>Nómina</th><th>Tipo</th><th className={num}>Débito</th><th className={num}>Crédito</th><th className={num}>Acumulado</th></tr></thead>
            <tbody>{estado.filas.map((fila, indice) => <tr key={indice}><td>{formatoFecha(fila.fecha)}</td><td>{fila.documento}</td><td>{fila.nomina}</td><td>{fila.tipo}</td><td className={num}>{formatoMonto(fila.debito)}</td><td className={num}>{formatoMonto(fila.credito)}</td><td className={num}>{formatoMonto(fila.balance)}</td></tr>)}</tbody>
            <tfoot><tr className="font-bold"><td colSpan={4}>Totales:</td><td className={num}>{formatoMonto(estado.debitos)}</td><td className={num}>{formatoMonto(estado.creditos)}</td><td className={num}>{formatoMonto(estado.balance)}</td></tr></tfoot></table>
          <dl className="mt-4 grid max-w-sm grid-cols-2 gap-1 text-sm"><dt>Balance anterior</dt><dd className={num}>{formatoMonto(datos.balanceAnterior)}</dd><dt>Más débitos</dt><dd className={num}>{formatoMonto(estado.debitos)}</dd><dt>Menos créditos</dt><dd className={num}>{formatoMonto(estado.creditos)}</dd><dt className="font-bold">Balance</dt><dd className={`${num} font-bold`}>{formatoMonto(estado.balance)}</dd></dl>
        </>
      ) : null}
    </Hoja>
  );
}
