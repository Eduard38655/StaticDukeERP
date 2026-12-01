import { Fragment, useCallback, useEffect, useMemo, useState } from "react";
import { FiCheckCircle, FiChevronDown, FiChevronUp, FiEdit2, FiLock, FiPlus, FiPrinter, FiRefreshCw, FiSave, FiX } from "react-icons/fi";
import { Link } from "react-router-dom";
import { sileo } from "sileo";
import { AppDialog } from "@/components/ui/AppDialog";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import {
  nominaApi,
  type AjusteNomina,
  type CalcularNominaInput,
  type Catalogo,
  type CierrePreview,
  type CuentaContable,
  type NominaCalculada,
  type NominaResumen,
  type TipoIngresoDeduccion,
} from "./nominaApi";
import {
  TIPO_AFP,
  TIPO_ISR,
  TIPO_PRESTAMO,
  TIPO_SFS,
  TIPO_SUELDO,
  aplicarAjuste,
  columnasNomina,
  esCancelacion,
  etiquetaEstadoNomina,
  formasPago,
  formatoFecha,
  formatoMonto,
  mensajeError,
  quincena,
  sumarColumnas,
  tiposPago,
  valorDesglose,
} from "./nominaLogic";
import { Aviso, Campo, EstadoCarga, Interruptor, Seccion, botonPrimario, botonSecundario, inputClass, tableClass } from "./NominaUi";
import { useCarga } from "./useCarga";

const nuevaSolicitud = (): CalcularNominaInput => {
  const periodo = quincena(new Date());
  return { fechaInicial: periodo.desde, fechaFinal: periodo.hasta, tipoPago: 2, tipoNomina: 0, descontarPrestamos: true, ajustes: [], empleadosExcluidos: [], nota: "" };
};

/** 525 Crear/modificar nómina (cálculo en la API + pa_nom_nomina) y 528 Cierre (pa_nom_nomina_cierre). */
export default function ProcesoNomina() {
  const puedeConsultar = useAccess(525) || false;
  const puedeConsultarCierre = useAccess(528);
  const puedeCrear = useAccess(525, "create");
  const puedeModificar = useAccess(525, "modify");
  const puedeCerrar = useAccess(528, "create");
  const puedeImprimir = useAccess(551, "print");
  const [anio, setAnio] = useState(new Date().getFullYear());
  const [editor, setEditor] = useState<{ numero: number | null; solicitud: CalcularNominaInput } | null>(null);
  const [cierre, setCierre] = useState<NominaResumen | null>(null);
  const [abriendo, setAbriendo] = useState(false);

  const cargar = useCallback((signal: AbortSignal) => nominaApi.nominas({ desde: `${anio}-01-01`, hasta: `${anio}-12-31` }, signal), [anio]);
  const { datos, cargando, error, recargar } = useCarga(puedeConsultar || puedeConsultarCierre ? cargar : null);

  const abrirModificacion = async (nomina: NominaResumen) => {
    if (abriendo) return;
    setAbriendo(true);
    try {
      const detalle = await nominaApi.nomina(nomina.numero);
      // Los valores no recalculables (ISR digitado, otros tipos) se conservan como ajustes; sueldo, préstamos, AFP y SFS se recalculan.
      const ajustes: AjusteNomina[] = detalle.empleados.flatMap((empleado) =>
        empleado.desglose
          .filter((linea) => ![TIPO_SUELDO, TIPO_PRESTAMO, TIPO_AFP, TIPO_SFS].includes(linea.codigoTipo))
          .map((linea) => ({ codigoEmpleado: empleado.codigoEmpleado, codigoTipo: linea.codigoTipo, valor: linea.valor })),
      );
      setEditor({
        numero: nomina.numero,
        solicitud: { fechaInicial: nomina.fechaInicial.slice(0, 10), fechaFinal: nomina.fechaFinal.slice(0, 10), tipoPago: 2, tipoNomina: nomina.tipoNomina, descontarPrestamos: true, ajustes, empleadosExcluidos: [], nota: nomina.nota },
      });
    } catch (problema) {
      sileo.error({ title: "No se pudo abrir la nómina", description: mensajeError(problema, "Intente de nuevo.") });
    } finally {
      setAbriendo(false);
    }
  };

  if (editor) {
    return <EditorNomina numero={editor.numero} inicial={editor.solicitud} onCancel={() => setEditor(null)} onSaved={() => { setEditor(null); recargar(); }} />;
  }

  return (
    <Seccion
      titulo="Nóminas"
      descripcion="Crear calcula sueldos, AFP, SFS, préstamos e ingresos/deducciones en el servidor; el ISR se digita por empleado. Cerrar marca la forma de pago, descuenta préstamos y, opcionalmente, genera el asiento."
      accion={puedeCrear ? <button type="button" className={botonPrimario} onClick={() => setEditor({ numero: null, solicitud: nuevaSolicitud() })}><FiPlus aria-hidden="true" /> Crear nómina</button> : null}
    >
      <div className="max-w-40"><Campo etiqueta="Año"><input className={inputClass} type="number" min={2000} max={2100} value={anio} onChange={(event) => setAnio(Number(event.target.value) || new Date().getFullYear())} /></Campo></div>
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} mensajeVacio="No hay nóminas en el año." />
      {datos?.length ? (
        <div className="overflow-x-auto">
          <table className={`${tableClass} min-w-[760px]`}>
            <thead><tr><th>Nómina</th><th>Desde</th><th>Hasta</th><th className="text-right">Empleados</th><th className="text-right">Total</th><th>Estado</th><th>Entrada</th><th><span className="sr-only">Acciones</span></th></tr></thead>
            <tbody>
              {datos.map((nomina) => {
                const abierta = nomina.estado === 0 && nomina.nulo === 0;
                return (
                  <tr key={nomina.numero}>
                    <td className="tabular-nums">{nomina.numero}</td>
                    <td>{formatoFecha(nomina.fechaInicial)}</td>
                    <td>{formatoFecha(nomina.fechaFinal)}</td>
                    <td className="text-right tabular-nums">{nomina.cantidadEmpleados}</td>
                    <td className="text-right tabular-nums">{formatoMonto(nomina.total)}</td>
                    <td>{etiquetaEstadoNomina(nomina.estado, nomina.nulo)}</td>
                    <td className="font-mono text-xs">{nomina.transaccion || "—"}</td>
                    <td className="whitespace-nowrap">
                      {abierta && puedeModificar ? <button type="button" className={botonSecundario} disabled={abriendo} onClick={() => void abrirModificacion(nomina)}><FiEdit2 aria-hidden="true" /> Modificar</button> : null}
                      {abierta && puedeCerrar ? <button type="button" className={`${botonPrimario} ml-2`} onClick={() => setCierre(nomina)}><FiLock aria-hidden="true" /> Cerrar</button> : null}
                      {puedeImprimir ? <Link className={`${botonSecundario} ml-2`} to={`/nomina/imprimir/nomina?numero=${nomina.numero}`}><FiPrinter aria-hidden="true" /> Imprimir</Link> : null}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      ) : null}
      {cierre ? <DialogoCierre nomina={cierre} onClose={() => setCierre(null)} onClosed={() => { setCierre(null); recargar(); }} /> : null}
    </Seccion>
  );
}

function EditorNomina({ numero, inicial, onCancel, onSaved }: { numero: number | null; inicial: CalcularNominaInput; onCancel: () => void; onSaved: () => void }) {
  const [solicitud, setSolicitud] = useState(inicial);
  const [calculo, setCalculo] = useState<NominaCalculada | null>(null);
  const [calculando, setCalculando] = useState(false);
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [tiposNomina, setTiposNomina] = useState<Catalogo[]>([]);
  const [tipos, setTipos] = useState<TipoIngresoDeduccion[]>([]);
  const [abierto, setAbierto] = useState<number | null>(null);
  const [pendiente, setPendiente] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    nominaApi.catalogo("payroll-types", controller.signal).then(setTiposNomina).catch((problema: unknown) => { if (!esCancelacion(problema)) setTiposNomina([]); });
    nominaApi.tipos(controller.signal).then(setTipos).catch((problema: unknown) => { if (!esCancelacion(problema)) setTipos([]); });
    return () => controller.abort();
  }, []);

  const calcular = async (datos = solicitud) => {
    if (calculando) return;
    if (!datos.fechaInicial || !datos.fechaFinal) return setError("Indique el período de la nómina.");
    setCalculando(true);
    setError(null);
    try {
      setCalculo(await nominaApi.calcular(datos));
      setPendiente(false);
    } catch (problema) {
      if (!esCancelacion(problema)) setError(mensajeError(problema, "No se pudo calcular la nómina."));
    } finally {
      setCalculando(false);
    }
  };

  const cambiar = (cambios: Partial<CalcularNominaInput>) => {
    setSolicitud((actual) => ({ ...actual, ...cambios }));
    setPendiente(true);
  };

  const guardar = async () => {
    if (guardando || !calculo || pendiente) return;
    setGuardando(true);
    setError(null);
    try {
      const respuesta = await nominaApi.guardarNomina(numero, solicitud);
      sileo.success({ title: numero ? "Nómina modificada" : "Nómina creada", description: `Nómina ${respuesta.numero} · total ${formatoMonto(calculo.total)}` });
      onSaved();
    } catch (problema) {
      setError(mensajeError(problema, "No se pudo guardar la nómina."));
    } finally {
      setGuardando(false);
    }
  };

  const filas = useMemo(() => (calculo?.empleados ?? []).map((empleado) => ({ empleado, columnas: columnasNomina(empleado.desglose) })), [calculo]);
  const totales = useMemo(() => sumarColumnas(filas.map((fila) => fila.columnas)), [filas]);
  const editables = tipos.filter((tipo) => tipo.nulo === 0 && ![TIPO_AFP, TIPO_SFS].includes(tipo.codigo));
  const ajusteDe = (empleado: number, tipo: number) => solicitud.ajustes.find((ajuste) => ajuste.codigoEmpleado === empleado && ajuste.codigoTipo === tipo);

  return (
    <Seccion
      titulo={numero ? `Modificar nómina ${numero}` : "Crear nómina"}
      descripcion="Ajuste período y filtros, calcule y revise cada empleado. Los cambios manuales reemplazan el valor calculado; recalcule antes de guardar."
      accion={<button type="button" className={botonSecundario} disabled={guardando} onClick={onCancel}><FiX aria-hidden="true" /> Volver</button>}
    >
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-5">
        <Campo etiqueta="Desde"><input className={inputClass} type="date" value={solicitud.fechaInicial} onChange={(event) => cambiar({ fechaInicial: event.target.value })} /></Campo>
        <Campo etiqueta="Hasta"><input className={inputClass} type="date" value={solicitud.fechaFinal} onChange={(event) => cambiar({ fechaFinal: event.target.value })} /></Campo>
        <div className="space-y-1.5"><span className="text-sm font-medium">Tipo de pago</span>
          <SearchableSelect label="Tipo de pago" placeholder="Tipo de pago" value={String(solicitud.tipoPago)} options={tiposPago.map((tipo) => ({ value: String(tipo.value), text: tipo.label }))} onChange={(valor) => cambiar({ tipoPago: Number(valor) || 2 })} />
        </div>
        <div className="space-y-1.5"><span className="text-sm font-medium">Tipo de nómina</span>
          <SearchableSelect label="Tipo de nómina" placeholder="Todos" value={String(solicitud.tipoNomina)}
            options={[{ value: "0", text: "Todos los tipos" }, ...tiposNomina.filter((tipo) => tipo.nulo === 0).map((tipo) => ({ value: String(tipo.codigo), text: tipo.descripcion }))]}
            onChange={(valor) => cambiar({ tipoNomina: Number(valor) || 0 })} />
        </div>
        <div className="flex items-end"><Interruptor etiqueta="Descontar préstamos" valor={solicitud.descontarPrestamos} onChange={(valor) => cambiar({ descontarPrestamos: valor })} /></div>
        <div className="sm:col-span-2 xl:col-span-5"><Campo etiqueta="Nota"><input className={inputClass} maxLength={200} value={solicitud.nota} onChange={(event) => setSolicitud({ ...solicitud, nota: event.target.value })} /></Campo></div>
      </div>
      <div className="flex flex-wrap gap-2">
        <button type="button" className={botonPrimario} disabled={calculando || guardando} onClick={() => void calcular()}><FiRefreshCw aria-hidden="true" /> {calculando ? "Calculando…" : calculo ? "Recalcular" : "Calcular"}</button>
        {calculo ? <button type="button" className={botonPrimario} disabled={guardando || calculando || pendiente} onClick={() => void guardar()}><FiSave aria-hidden="true" /> {guardando ? "Guardando…" : numero ? "Guardar cambios" : "Guardar nómina"}</button> : null}
      </div>
      {pendiente && calculo ? <Aviso tono="warning">Hay cambios sin recalcular. Recalcule para revisar los totales antes de guardar.</Aviso> : null}
      {error ? <Aviso tono="danger">{error}</Aviso> : null}
      {calculo?.advertencias.length ? <Aviso tono="warning"><ul className="list-disc pl-5">{calculo.advertencias.map((texto, indice) => <li key={indice}>{texto}</li>)}</ul></Aviso> : null}
      {solicitud.empleadosExcluidos.length ? (
        <Aviso>Excluidos: {solicitud.empleadosExcluidos.join(", ")} <button type="button" className="ml-2 underline" onClick={() => cambiar({ empleadosExcluidos: [] })}>Incluir todos</button></Aviso>
      ) : null}

      {calculo ? (
        <div className="overflow-x-auto">
          <table className={`${tableClass} min-w-[980px]`}>
            <thead><tr><th>Empleado</th><th className="text-right">Sueldo</th><th className="text-right">Extras</th><th className="text-right">AFP</th><th className="text-right">SFS</th><th className="text-right">ISR</th><th className="text-right">Préstamo</th><th className="text-right">Otros</th><th className="text-right">Neto</th><th><span className="sr-only">Detalle</span></th></tr></thead>
            <tbody>
              {filas.map(({ empleado, columnas }) => (
                <Fragment key={empleado.codigoEmpleado}>
                  <tr>
                    <td><span className="font-medium">{empleado.nombre}</span><span className="block text-xs text-muted-foreground">{empleado.codigoEmpleado} · {empleado.cargo}</span></td>
                    <td className="text-right tabular-nums">{formatoMonto(columnas.sueldo)}</td>
                    <td className="text-right tabular-nums">{formatoMonto(columnas.extras)}</td>
                    <td className="text-right tabular-nums">{formatoMonto(columnas.afp)}</td>
                    <td className="text-right tabular-nums">{formatoMonto(columnas.sfs)}</td>
                    <td className="text-right">
                      <input aria-label={`ISR de ${empleado.nombre}`} className={`${inputClass} h-10 w-28 text-right`} type="number" inputMode="decimal" min={0} step="0.01"
                        value={ajusteDe(empleado.codigoEmpleado, TIPO_ISR)?.valor ?? valorDesglose(empleado.desglose, TIPO_ISR)}
                        onChange={(event) => cambiar({ ajustes: aplicarAjuste(solicitud.ajustes, empleado.codigoEmpleado, TIPO_ISR, event.target.value === "" ? null : Number(event.target.value)) })} />
                    </td>
                    <td className="text-right tabular-nums">{formatoMonto(columnas.prestamos)}</td>
                    <td className="text-right tabular-nums">{formatoMonto(columnas.otros)}</td>
                    <td className="text-right font-semibold tabular-nums">{formatoMonto(columnas.neto)}</td>
                    <td><button type="button" aria-expanded={abierto === empleado.codigoEmpleado} aria-label={`Detalle de ${empleado.nombre}`} className="inline-flex size-11 items-center justify-center rounded-xl hover:bg-muted" onClick={() => setAbierto(abierto === empleado.codigoEmpleado ? null : empleado.codigoEmpleado)}>{abierto === empleado.codigoEmpleado ? <FiChevronUp aria-hidden="true" /> : <FiChevronDown aria-hidden="true" />}</button></td>
                  </tr>
                  {abierto === empleado.codigoEmpleado ? (
                    <tr>
                      <td colSpan={10} className="bg-muted/30">
                        <div className="grid gap-2 py-2 sm:grid-cols-2 lg:grid-cols-4">
                          {editables.map((tipo) => {
                            const ajuste = ajusteDe(empleado.codigoEmpleado, tipo.codigo);
                            return (
                              <Campo key={tipo.codigo} etiqueta={`${tipo.descripcion} (${tipo.funcion === 1 ? "+" : "−"})${ajuste ? " · manual" : ""}`}>
                                <input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01"
                                  value={ajuste?.valor ?? valorDesglose(empleado.desglose, tipo.codigo)}
                                  onChange={(event) => cambiar({ ajustes: aplicarAjuste(solicitud.ajustes, empleado.codigoEmpleado, tipo.codigo, event.target.value === "" ? null : Number(event.target.value)) })} />
                              </Campo>
                            );
                          })}
                        </div>
                        <div className="flex flex-wrap gap-2 pb-2">
                          <button type="button" className={botonSecundario} onClick={() => cambiar({ ajustes: solicitud.ajustes.filter((ajuste) => ajuste.codigoEmpleado !== empleado.codigoEmpleado) })}>Quitar ajustes manuales</button>
                          <button type="button" className={botonSecundario} onClick={() => cambiar({ empleadosExcluidos: [...solicitud.empleadosExcluidos, empleado.codigoEmpleado], ajustes: solicitud.ajustes.filter((ajuste) => ajuste.codigoEmpleado !== empleado.codigoEmpleado) })}>Excluir de esta nómina</button>
                        </div>
                      </td>
                    </tr>
                  ) : null}
                </Fragment>
              ))}
            </tbody>
            <tfoot>
              <tr className="font-semibold">
                <td>Totales · {filas.length} empleados</td>
                <td className="text-right tabular-nums">{formatoMonto(totales.sueldo)}</td>
                <td className="text-right tabular-nums">{formatoMonto(totales.extras)}</td>
                <td className="text-right tabular-nums">{formatoMonto(totales.afp)}</td>
                <td className="text-right tabular-nums">{formatoMonto(totales.sfs)}</td>
                <td className="text-right tabular-nums">{formatoMonto(totales.isr)}</td>
                <td className="text-right tabular-nums">{formatoMonto(totales.prestamos)}</td>
                <td className="text-right tabular-nums">{formatoMonto(totales.otros)}</td>
                <td className="text-right tabular-nums">{formatoMonto(calculo.total)}</td>
                <td />
              </tr>
            </tfoot>
          </table>
        </div>
      ) : null}
    </Seccion>
  );
}

function DialogoCierre({ nomina, onClose, onClosed }: { nomina: NominaResumen; onClose: () => void; onClosed: () => void }) {
  const [formaPago, setFormaPago] = useState(0);
  const [generarAsiento, setGenerarAsiento] = useState(false);
  const [cuentaPago, setCuentaPago] = useState("");
  const [cuentas, setCuentas] = useState<CuentaContable[]>([]);
  const [preview, setPreview] = useState<CierrePreview | null>(null);
  const [errorPreview, setErrorPreview] = useState<string | null>(null);
  const [cerrando, setCerrando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    nominaApi.cuentas(controller.signal).then(setCuentas).catch((problema: unknown) => { if (!esCancelacion(problema)) setCuentas([]); });
    return () => controller.abort();
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    setErrorPreview(null);
    nominaApi.previewCierre(nomina.numero, cuentaPago, controller.signal)
      .then(setPreview)
      .catch((problema: unknown) => { if (!esCancelacion(problema)) setErrorPreview(mensajeError(problema, "No se pudo preparar el cierre.")); });
    return () => controller.abort();
  }, [nomina.numero, cuentaPago]);

  const cerrar = async () => {
    if (cerrando) return;
    if (!formaPago) return setError("Seleccione la forma de pago.");
    if (generarAsiento && preview?.faltantes.length) return setError("Complete las cuentas contables antes de generar el asiento.");
    setCerrando(true);
    setError(null);
    try {
      const resultado = await nominaApi.cerrar(nomina.numero, { formaPago, generarAsiento, cuentaPago: generarAsiento ? cuentaPago : null });
      sileo.success({ title: `Nómina ${resultado.numero} cerrada`, description: resultado.transaccion ? `Entrada contable ${resultado.transaccion}` : "Sin entrada contable." });
      onClosed();
    } catch (problema) {
      setError(mensajeError(problema, "No se pudo cerrar la nómina."));
    } finally {
      setCerrando(false);
    }
  };

  return (
    <AppDialog open size="lg" tone="warning" title={`Cerrar nómina ${nomina.numero}`} description={`${formatoFecha(nomina.fechaInicial)} – ${formatoFecha(nomina.fechaFinal)} · total ${formatoMonto(nomina.total)}`} onClose={() => !cerrando && onClose()} closeDisabled={cerrando}>
      <div className="space-y-4">
        <div className="grid gap-3 sm:grid-cols-2">
          <div className="space-y-1.5"><span className="text-sm font-medium">Forma de pago</span>
            <SearchableSelect label="Forma de pago" placeholder="Seleccionar" value={formaPago ? String(formaPago) : ""} options={formasPago.map((forma) => ({ value: String(forma.value), text: forma.label }))} onChange={(valor) => setFormaPago(Number(valor) || 0)} />
          </div>
          <div className="flex items-end"><Interruptor etiqueta="Generar asiento contable (tipo NO)" valor={generarAsiento} onChange={setGenerarAsiento} /></div>
          {generarAsiento ? (
            <div className="space-y-1.5 sm:col-span-2"><span className="text-sm font-medium">Cuenta de pago (caja o banco)</span>
              <SearchableSelect label="Cuenta de pago" placeholder="Buscar cuenta" value={cuentaPago} options={cuentas.map((cuenta) => ({ value: cuenta.codigo, text: `${cuenta.codigo} · ${cuenta.descripcion}` }))} onChange={setCuentaPago} sheet={{ title: "Cuenta de pago", searchPlaceholder: "Código o descripción", touch: true }} />
            </div>
          ) : null}
        </div>
        {errorPreview ? <Aviso tono="danger">{errorPreview}</Aviso> : null}
        {preview?.prestamos.length ? (
          <Aviso tono="warning">
            Se descontarán préstamos a {preview.prestamos.length} empleado(s) por {formatoMonto(preview.prestamos.reduce((suma, prestamo) => suma + prestamo.monto, 0))}.
            Defecto heredado de pa_nom_nomina_actualiza_balance_prestamos: el cobro no envía la columna obligatoria numpre y puede fallar después de marcar la nómina como cerrada; revise los balances.
          </Aviso>
        ) : null}
        {generarAsiento && preview ? (
          <div className="space-y-2">
            {preview.faltantes.length ? <Aviso tono="danger"><ul className="list-disc pl-5">{preview.faltantes.map((texto, indice) => <li key={indice}>{texto}</li>)}</ul></Aviso> : <Aviso tono="success"><FiCheckCircle className="mr-1 inline" aria-hidden="true" />Asiento cuadrado.</Aviso>}
            <div className="overflow-x-auto"><table className={tableClass}><thead><tr><th>Cuenta</th><th>Concepto</th><th className="text-right">Débito</th><th className="text-right">Crédito</th></tr></thead>
              <tbody>{preview.lineas.map((linea) => <tr key={linea.orden}><td className="font-mono text-xs">{linea.cuenta || "—"}</td><td>{linea.descripcion}</td><td className="text-right tabular-nums">{formatoMonto(linea.debito)}</td><td className="text-right tabular-nums">{formatoMonto(linea.credito)}</td></tr>)}</tbody></table></div>
          </div>
        ) : null}
        {!generarAsiento ? <p className="text-sm text-muted-foreground">Sin asiento: como hoy en el sistema legacy (los tipos no tienen cuenta contable), el cierre solo marca la nómina y descuenta préstamos.</p> : null}
        {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
        <div className="flex justify-end gap-2">
          <button type="button" className={botonSecundario} disabled={cerrando} onClick={onClose}>Cancelar</button>
          <button type="button" className={botonPrimario} disabled={cerrando} onClick={() => void cerrar()}><FiLock aria-hidden="true" /> {cerrando ? "Cerrando…" : "Confirmar cierre"}</button>
        </div>
      </div>
    </AppDialog>
  );
}
