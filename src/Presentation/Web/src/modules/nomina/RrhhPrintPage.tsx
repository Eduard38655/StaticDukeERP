import { useCallback, type ReactNode } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { formatoFecha, formatoMonto } from "./nominaLogic";
import { EstadoCarga, botonPrimario, botonSecundario } from "./NominaUi";
import { rrhhApi, type SalidaEmpleado } from "./rrhhApi";
import { textoCartaDespido, textoCartaRenuncia, textoDescargo } from "./rrhhLogic";
import { useCarga } from "./useCarga";

// Impresión de RR. HH.: /nomina/imprimir/rrhh-* (550: cartas y salidas; 551: regalía).

const tabla = "w-full border-collapse text-xs [&_td]:border-b [&_td]:border-slate-200 [&_td]:px-2 [&_td]:py-1 [&_th]:border-b-2 [&_th]:border-slate-500 [&_th]:px-2 [&_th]:py-1 [&_th]:text-left";
const num = "text-right tabular-nums whitespace-nowrap";
const entero = (valor: string | null) => (valor && Number.isFinite(Number(valor)) ? Number(valor) : undefined);

function Hoja({ titulo, subtitulo, listo, encabezado = true, children }: { titulo: string; subtitulo?: string; listo: boolean; encabezado?: boolean; children: ReactNode }) {
  return (
    <section className="mx-auto min-w-0 max-w-4xl space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3 print:hidden">
        <Link to="/nomina/reportes" className={botonSecundario}>Volver a reportes</Link>
        <button type="button" className={botonPrimario} disabled={!listo} onClick={() => window.print()}>Imprimir / Guardar PDF</button>
      </div>
      <article className="rounded-xl border border-border bg-white p-4 text-slate-950 sm:p-6 print:border-0 print:p-0">
        {encabezado ? (
          <header className="mb-4 flex flex-wrap items-start justify-between gap-2 border-b border-slate-300 pb-3">
            <div><p className="text-xs uppercase tracking-wide">DukeERP · Recursos humanos</p><h1 className="text-lg font-bold">{titulo}</h1>{subtitulo ? <p className="text-sm">{subtitulo}</p> : null}</div>
            <p className="text-xs">Fecha: {new Date().toLocaleDateString("es-DO")} · Hora: {new Date().toLocaleTimeString("es-DO")}</p>
          </header>
        ) : null}
        <div className="overflow-x-auto">{children}</div>
      </article>
      <style>{"@media print { @page { size: letter portrait; margin: 12mm; } .salto { break-after: page; } }"}</style>
    </section>
  );
}

export default function RrhhPrintPage({ reporte }: { reporte: string }) {
  if (reporte === "rrhh-regalia") return <ReporteRegalia />;
  if (reporte === "rrhh-regalia-recibos") return <RecibosRegalia />;
  if (reporte === "rrhh-carta-renuncia" || reporte === "rrhh-carta-despido") return <Carta tipo={reporte === "rrhh-carta-renuncia" ? "renuncia" : "despido"} />;
  if (reporte === "rrhh-salidas") return <ReporteSalidas />;
  return <Hoja titulo="Reporte no disponible" listo={false}><p className="text-sm">El reporte solicitado no existe.</p></Hoja>;
}

function ReporteRegalia() {
  const [params] = useSearchParams();
  const anio = entero(params.get("anio")) ?? new Date().getFullYear();
  const tipoNomina = entero(params.get("tipoNomina"));
  const incluirInactivos = params.get("incluirInactivos") === "true";
  const cargar = useCallback((signal: AbortSignal) => rrhhApi.regalia({ anio, tipoNomina, incluirInactivos }, signal), [anio, tipoNomina, incluirInactivos]);
  const { datos, cargando, error, recargar } = useCarga(cargar);
  const filas = datos ?? [];
  const total = filas.reduce((suma, fila) => ({ devengado: suma.devengado + fila.devengado, regalia: suma.regalia + fila.regalia }), { devengado: 0, regalia: 0 });
  return (
    <Hoja titulo={`Salario de Navidad ${anio}`} subtitulo="1/12 del salario ordinario devengado en el año" listo={Boolean(datos)}>
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} />
      {filas.length ? (
        <table className={tabla}>
          <thead><tr><th>Código</th><th>Empleado</th><th>Cédula</th><th>Departamento</th><th>Ingreso</th><th className={num}>Devengado</th><th className={num}>Regalía</th></tr></thead>
          <tbody>
            {filas.map((fila) => (
              <tr key={fila.codigoEmpleado}>
                <td>{String(fila.codigoEmpleado).padStart(5, "0")}</td><td>{fila.nombreEmpleado}</td><td>{fila.cedula}</td><td>{fila.departamento}</td>
                <td>{formatoFecha(fila.fechaIngreso)}</td><td className={num}>{formatoMonto(fila.devengado)}</td><td className={num}>{formatoMonto(fila.regalia)}</td>
              </tr>
            ))}
          </tbody>
          <tfoot><tr className="font-bold"><td colSpan={5}>Cantidad de empleados: {filas.length}</td><td className={num}>{formatoMonto(total.devengado)}</td><td className={num}>{formatoMonto(total.regalia)}</td></tr></tfoot>
        </table>
      ) : null}
    </Hoja>
  );
}

function RecibosRegalia() {
  const [params] = useSearchParams();
  const numero = entero(params.get("numero"));
  const cargar = useCallback((signal: AbortSignal) => rrhhApi.recibosRegalia(numero ?? 0, signal), [numero]);
  const { datos, cargando, error, recargar } = useCarga(numero ? cargar : null);
  return (
    <Hoja titulo="Recibos de descargo de salario de Navidad" subtitulo={numero ? `Nómina ${numero}` : "Seleccione una nómina"} listo={Boolean(datos?.length)}>
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} mensajeVacio="La nómina no tiene empleados con pago." />
      <div className="space-y-6">
        {(datos ?? []).map((recibo, indice, todos) => {
          const anio = new Date(recibo.fechaFinal).getFullYear();
          return (
            <section key={recibo.codigoEmpleado} className={`space-y-6 border-b border-dashed border-slate-400 pb-6 text-sm ${indice < todos.length - 1 ? "salto" : ""}`}>
              <div><p className="text-xs uppercase">Departamento de Gestión Humana</p><h2 className="text-base font-bold">RECIBO DE DESCARGO DE SALARIO DE NAVIDAD AÑO {anio}</h2></div>
              <p className="leading-relaxed">{textoDescargo(recibo, anio)}</p>
              <div className="grid gap-8 pt-10 sm:grid-cols-2">
                <div className="space-y-6"><p>Empleado:________________________________</p><p>Cédula:__________________________________</p></div>
                <p className="self-end text-center"><span className="block border-t border-slate-500 pt-1">Gestión Humana</span></p>
              </div>
            </section>
          );
        })}
      </div>
    </Hoja>
  );
}

function Carta({ tipo }: { tipo: "renuncia" | "despido" }) {
  const [params] = useSearchParams();
  const codigo = entero(params.get("codigoEmpleado"));
  const cargar = useCallback((signal: AbortSignal) => rrhhApi.salidas({ codigoEmpleado: codigo }, signal), [codigo]);
  const { datos, cargando, error, recargar } = useCarga(codigo ? cargar : null);
  const empleado: SalidaEmpleado | undefined = datos?.[0];
  const fecha = formatoFecha(empleado?.fechaSalida ?? new Date().toISOString());
  return (
    <Hoja titulo={tipo === "renuncia" ? "Carta de renuncia" : "Carta de despido"} listo={Boolean(empleado)} encabezado={false}>
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} mensajeVacio="Empleado no encontrado." />
      {empleado ? (
        <div className="space-y-6 text-sm leading-relaxed">
          <p className="text-right">Fecha: {fecha}</p>
          {tipo === "renuncia" ? (
            <>
              <p>{textoCartaRenuncia}</p>
              <p className="pt-6">ATENTAMENTE.<br />{empleado.nombreEmpleado}</p>
              <div className="grid gap-12 pt-16 sm:grid-cols-2">
                <p className="text-center"><span className="block border-t border-slate-500 pt-1">NOMBRE Y FIRMA</span></p>
                <p className="text-center"><span className="block border-t border-slate-500 pt-1">NOMBRE Y FIRMA</span></p>
              </div>
            </>
          ) : (
            <>
              <p>Sr/a. {empleado.nombreEmpleado.toUpperCase()}<br />{empleado.cargo.toUpperCase()}</p>
              <p>Estimado empleado</p>
              {textoCartaDespido.map((parrafo) => <p key={parrafo}>{parrafo}</p>)}
              <p className="pt-6">ATENTAMENTE.<br />Dpto. Recursos Humanos</p>
              <div className="grid gap-12 pt-16 sm:grid-cols-2">
                <p className="text-center"><span className="block border-t border-slate-500 pt-1">Gerente Recursos Humanos.</span></p>
                <p className="text-center"><span className="block border-t border-slate-500 pt-1">Empleado</span></p>
              </div>
            </>
          )}
        </div>
      ) : null}
    </Hoja>
  );
}

function ReporteSalidas() {
  const [params] = useSearchParams();
  const desde = params.get("desde") ?? undefined;
  const hasta = params.get("hasta") ?? undefined;
  const cargar = useCallback((signal: AbortSignal) => rrhhApi.salidas({ desde, hasta }, signal), [desde, hasta]);
  const { datos, cargando, error, recargar } = useCarga(cargar);
  return (
    <Hoja titulo="Listado de salidas de empleados" subtitulo={desde || hasta ? `Desde ${formatoFecha(desde)} hasta ${formatoFecha(hasta)}` : undefined} listo={Boolean(datos)}>
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} mensajeVacio="No hay salidas en el período." />
      {datos?.length ? (
        <table className={tabla}>
          <thead><tr><th>Código</th><th>Empleado</th><th>Cédula</th><th>Cargo</th><th>Departamento</th><th>Ingreso</th><th>Salida</th><th>Motivo</th></tr></thead>
          <tbody>
            {datos.map((salida) => (
              <tr key={salida.codigoEmpleado}>
                <td>{String(salida.codigoEmpleado).padStart(5, "0")}</td><td>{salida.nombreEmpleado}</td><td>{salida.cedula}</td><td>{salida.cargo}</td>
                <td>{salida.departamento}</td><td>{formatoFecha(salida.fechaIngreso)}</td><td>{formatoFecha(salida.fechaSalida)}</td><td>{salida.motivo}</td>
              </tr>
            ))}
          </tbody>
          <tfoot><tr className="font-bold"><td colSpan={8}>Cantidad de empleados: {datos.length}</td></tr></tfoot>
        </table>
      ) : null}
    </Hoja>
  );
}
