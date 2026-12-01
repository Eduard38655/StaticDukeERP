import { useCallback, useEffect, useState } from "react";
import { FiPrinter } from "react-icons/fi";
import { Link } from "react-router-dom";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { nominaApi, type Catalogo, type NominaResumen } from "./nominaApi";
import { esCancelacion, formatoFecha, formatoMonto } from "./nominaLogic";
import { Aviso, Campo, EstadoCarga, Interruptor, Seccion, botonSecundario, inputClass, tableClass } from "./NominaUi";
import { rrhhApi } from "./rrhhApi";
import { useCarga } from "./useCarga";

/** Salario de Navidad (regalía): cálculo 1/12 del sueldo devengado y recibos de descargo (view_nom_regalia, nomrepnomina009). 551. */
export default function RegaliaNomina() {
  const [anio, setAnio] = useState(new Date().getFullYear());
  const [tipoNomina, setTipoNomina] = useState("");
  const [incluirInactivos, setIncluirInactivos] = useState(false);
  const [tipos, setTipos] = useState<Catalogo[]>([]);
  const [nominas, setNominas] = useState<NominaResumen[]>([]);
  const [numero, setNumero] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    nominaApi.catalogo("payroll-types", controller.signal).then(setTipos).catch((error: unknown) => { if (!esCancelacion(error)) setTipos([]); });
    return () => controller.abort();
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    nominaApi.nominas({ desde: `${anio}-01-01`, hasta: `${anio}-12-31` }, controller.signal).then(setNominas).catch((error: unknown) => { if (!esCancelacion(error)) setNominas([]); });
    return () => controller.abort();
  }, [anio]);

  const anioValido = anio >= 1950 && anio <= 2100;
  const cargar = useCallback(
    (signal: AbortSignal) => rrhhApi.regalia({ anio, tipoNomina: Number(tipoNomina) || undefined, incluirInactivos }, signal),
    [anio, tipoNomina, incluirInactivos],
  );
  const { datos, cargando, error, recargar } = useCarga(anioValido ? cargar : null);
  const total = (datos ?? []).reduce((suma, fila) => ({ devengado: suma.devengado + fila.devengado, regalia: suma.regalia + fila.regalia }), { devengado: 0, regalia: 0 });
  const filtro = new URLSearchParams({ anio: String(anio), ...(tipoNomina ? { tipoNomina } : {}), incluirInactivos: String(incluirInactivos) }).toString();

  return (
    <div className="space-y-4">
      <Seccion
        titulo="Salario de Navidad (regalía)"
        descripcion="1/12 del salario ordinario (tipo 1 SUELDO) pagado en las nóminas no anuladas del año. Cálculo de referencia: no genera nómina."
        accion={<Link className={botonSecundario} to={`/nomina/imprimir/rrhh-regalia?${filtro}`}><FiPrinter aria-hidden="true" /> Imprimir</Link>}
      >
        <div className="grid gap-3 sm:grid-cols-3">
          <Campo etiqueta="Año"><input className={inputClass} type="number" inputMode="numeric" min={1950} max={2100} value={anio} onChange={(event) => setAnio(Number(event.target.value) || 0)} /></Campo>
          <div className="space-y-1.5"><span className="text-sm font-medium">Tipo de nómina</span>
            <SearchableSelect label="Tipo de nómina" placeholder="Todos" value={tipoNomina} options={[{ value: "", text: "Todos" }, ...tipos.map((tipo) => ({ value: String(tipo.codigo), text: tipo.descripcion }))]} onChange={setTipoNomina} />
          </div>
          <div className="flex items-end"><Interruptor etiqueta="Incluir inactivos" valor={incluirInactivos} onChange={setIncluirInactivos} /></div>
        </div>
        {!anioValido ? <Aviso tono="warning">Indique un año válido.</Aviso> : null}
        <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} />
        {datos?.length ? (
          <div className="overflow-x-auto">
            <table className={`${tableClass} min-w-[760px]`}>
              <thead><tr><th>Empleado</th><th>Departamento</th><th>Ingreso</th><th className="text-right">Sueldo actual</th><th className="text-right">Nóminas</th><th className="text-right">Devengado</th><th className="text-right">Regalía</th></tr></thead>
              <tbody>
                {datos.map((fila) => (
                  <tr key={fila.codigoEmpleado} className={fila.nulo ? "opacity-60" : undefined}>
                    <td>{fila.codigoEmpleado} · {fila.nombreEmpleado}</td>
                    <td>{fila.departamento}</td>
                    <td className="whitespace-nowrap">{formatoFecha(fila.fechaIngreso)}</td>
                    <td className="text-right tabular-nums">{formatoMonto(fila.sueldoActual)}</td>
                    <td className="text-right tabular-nums">{fila.nominas}</td>
                    <td className="text-right tabular-nums">{formatoMonto(fila.devengado)}</td>
                    <td className="text-right tabular-nums font-semibold">{formatoMonto(fila.regalia)}</td>
                  </tr>
                ))}
              </tbody>
              <tfoot><tr className="font-semibold"><td colSpan={5}>Totales</td><td className="text-right tabular-nums">{formatoMonto(total.devengado)}</td><td className="text-right tabular-nums">{formatoMonto(total.regalia)}</td></tr></tfoot>
            </table>
          </div>
        ) : null}
      </Seccion>

      <Seccion titulo="Recibos de descargo de salario de Navidad" descripcion="Formato nomrepnomina009: un recibo por empleado con el neto de la nómina seleccionada (view_nom_regalia).">
        <div className="grid items-end gap-2 sm:grid-cols-[1fr_auto]">
          <div className="space-y-1.5"><span className="text-sm font-medium">Nómina</span>
            <SearchableSelect label="Nómina" placeholder="Seleccionar nómina" value={numero}
              options={nominas.map((nomina) => ({ value: String(nomina.numero), text: `${nomina.numero} · ${formatoFecha(nomina.fechaInicial)} – ${formatoFecha(nomina.fechaFinal)} · ${formatoMonto(nomina.total)}` }))}
              onChange={setNumero} />
          </div>
          {numero ? <Link className={botonSecundario} to={`/nomina/imprimir/rrhh-regalia-recibos?numero=${numero}`}><FiPrinter aria-hidden="true" /> Recibos</Link> : null}
        </div>
      </Seccion>
    </div>
  );
}
