import { useCallback, useState, type FormEvent } from "react";
import { FiCheck, FiDollarSign, FiEdit2, FiPlus } from "react-icons/fi";
import { sileo } from "sileo";
import { AppDialog } from "@/components/ui/AppDialog";
import { useAccess } from "@/modules/security/useAccess";
import { fechaIso, formatoFecha, formatoMonto, mensajeError } from "./nominaLogic";
import { Aviso, Campo, EstadoCarga, Interruptor, Seccion, botonPrimario, botonSecundario, inputClass, tableClass } from "./NominaUi";
import { rrhhApi, type RegistroVacacionesInput, type SolicitudInput, type SolicitudVacaciones } from "./rrhhApi";
import { diasLaborables, disponible, errorSolicitud } from "./rrhhLogic";
import { AvisoNoDisponible } from "./RrhhUi";
import { useDisponibilidadRrhh } from "./useDisponibilidadRrhh";
import { SelectorEmpleado } from "./SelectorEmpleado";
import { useCarga } from "./useCarga";

const hoy = () => fechaIso(new Date());

/**
 * Vacaciones: solicitud (pa_nom_empleados_solicitud_vacaciones) → aprobación (pa_nom_empleados_aprobacion_vacaciones)
 * → registro/pago (pa_nom_empleados_registro_vacaciones). Sin código propio: 500 (solicitud/aprobación) y 525 (pago).
 */
export default function VacacionesNomina({ empleadoFijo }: { empleadoFijo?: number }) {
  const disponibilidad = useDisponibilidadRrhh();
  const puedeCrear = useAccess(500, "create");
  const puedeModificar = useAccess(500, "modify");
  const consultaNomina = useAccess(525);
  const consultaEmpleados = useAccess(500);
  const puedeVerPagos = consultaNomina || consultaEmpleados;
  const puedeRegistrarPago = useAccess(525, "create");
  const [empleado, setEmpleado] = useState<number | null>(empleadoFijo ?? null);
  const [soloPendientes, setSoloPendientes] = useState(false);
  const [edicion, setEdicion] = useState<{ registro: number | null; valores: SolicitudInput } | null>(null);
  const [aprobando, setAprobando] = useState<SolicitudVacaciones | null>(null);
  const [pagando, setPagando] = useState<SolicitudVacaciones | null>(null);
  const codigo = empleadoFijo ?? empleado ?? undefined;

  const cargarSolicitudes = useCallback((signal: AbortSignal) => rrhhApi.solicitudes({ codigoEmpleado: codigo, soloPendientes }, signal), [codigo, soloPendientes]);
  const solicitudes = useCarga(cargarSolicitudes);
  const cargarRegistros = useCallback((signal: AbortSignal) => rrhhApi.registrosVacaciones({ codigoEmpleado: codigo }, signal), [codigo]);
  const registros = useCarga(puedeVerPagos ? cargarRegistros : null);
  const solicitudDisponible = disponible(disponibilidad.datos, "Solicitud de vacaciones") === true;
  const aprobacionDisponible = disponible(disponibilidad.datos, "Aprobación de vacaciones") === true;
  const registroDisponible = disponible(disponibilidad.datos, "Registro de vacaciones") === true;
  const pagadas = new Set((registros.datos?.registros ?? []).filter((registro) => !registro.nulo).map((registro) => registro.numeroSolicitud));

  const nueva = () => setEdicion({
    registro: null,
    valores: { fechaSolicitud: hoy(), codigoEmpleado: codigo ?? 0, anoVacaciones: new Date().getFullYear(), fechaInicio: hoy(), fechaFinal: hoy(), diasSolicitados: 1, trabajaVacaciones: "", observaciones: "" },
  });

  return (
    <div className="space-y-4">
      <DerechoVacaciones empleadoFijo={empleadoFijo} />

      <Seccion
        titulo="Solicitudes de vacaciones"
        descripcion="Solicitud → aprobación → registro del pago. La aprobación marca la solicitud como aprobada."
        accion={puedeCrear ? <button type="button" className={botonPrimario} disabled={!solicitudDisponible} onClick={nueva}><FiPlus aria-hidden="true" /> Nueva solicitud</button> : null}
      >
        <AvisoNoDisponible lista={disponibilidad.datos} proceso="Solicitud de vacaciones" />
        <AvisoNoDisponible lista={disponibilidad.datos} proceso="Aprobación de vacaciones" />
        <div className="grid gap-3 sm:grid-cols-[1fr_auto]">
          {empleadoFijo ? <span /> : <SelectorEmpleado valor={empleado} incluirInactivos onChange={(valor) => setEmpleado(valor)} />}
          <div className="flex items-end"><Interruptor etiqueta="Solo pendientes de aprobar" valor={soloPendientes} onChange={setSoloPendientes} /></div>
        </div>
        <EstadoCarga cargando={solicitudes.cargando} error={solicitudes.error} vacio={solicitudes.datos?.registros.length === 0} onReintentar={solicitudes.recargar} mensajeVacio="No hay solicitudes de vacaciones." />
        {solicitudes.datos?.registros.length ? (
          <div className="overflow-x-auto">
            <table className={`${tableClass} min-w-[820px]`}>
              <thead><tr><th>N.º</th><th>Solicitud</th><th>Empleado</th><th>Año</th><th>Desde</th><th>Hasta</th><th className="text-right">Días</th><th>Estado</th><th className="w-36"><span className="sr-only">Acciones</span></th></tr></thead>
              <tbody>
                {solicitudes.datos.registros.map((solicitud) => (
                  <tr key={solicitud.registro} className={solicitud.nulo ? "opacity-60" : undefined}>
                    <td className="tabular-nums">{solicitud.registro}</td>
                    <td className="whitespace-nowrap">{formatoFecha(solicitud.fechaSolicitud)}</td>
                    <td>{solicitud.codigoEmpleado} · {solicitud.nombreEmpleado}</td>
                    <td>{solicitud.anoVacaciones}</td>
                    <td className="whitespace-nowrap">{formatoFecha(solicitud.fechaInicio)}</td>
                    <td className="whitespace-nowrap">{formatoFecha(solicitud.fechaFinal)}</td>
                    <td className="text-right tabular-nums">{solicitud.diasSolicitados}</td>
                    <td>{solicitud.nulo ? "Nula" : pagadas.has(solicitud.registro) ? "Pagada" : solicitud.aprobada ? "Aprobada" : "Pendiente"}</td>
                    <td>
                      <div className="flex justify-end gap-1">
                        {puedeModificar && !solicitud.nulo && !solicitud.aprobada ? (
                          <>
                            <button type="button" aria-label={`Editar solicitud ${solicitud.registro}`} className="inline-flex size-11 items-center justify-center rounded-xl hover:bg-muted"
                              onClick={() => setEdicion({ registro: solicitud.registro, valores: { fechaSolicitud: solicitud.fechaSolicitud.slice(0, 10), codigoEmpleado: solicitud.codigoEmpleado, anoVacaciones: solicitud.anoVacaciones, fechaInicio: solicitud.fechaInicio.slice(0, 10), fechaFinal: solicitud.fechaFinal.slice(0, 10), diasSolicitados: solicitud.diasSolicitados, trabajaVacaciones: solicitud.trabajaVacaciones, observaciones: solicitud.observaciones } })}><FiEdit2 aria-hidden="true" /></button>
                            <button type="button" aria-label={`Aprobar solicitud ${solicitud.registro}`} disabled={!aprobacionDisponible} className="inline-flex size-11 items-center justify-center rounded-xl hover:bg-muted disabled:opacity-40" onClick={() => setAprobando(solicitud)}><FiCheck aria-hidden="true" /></button>
                          </>
                        ) : null}
                        {puedeRegistrarPago && solicitud.aprobada && !solicitud.nulo && !pagadas.has(solicitud.registro) ? (
                          <button type="button" aria-label={`Registrar pago de la solicitud ${solicitud.registro}`} disabled={!registroDisponible} className="inline-flex size-11 items-center justify-center rounded-xl hover:bg-muted disabled:opacity-40" onClick={() => setPagando(solicitud)}><FiDollarSign aria-hidden="true" /></button>
                        ) : null}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : null}
      </Seccion>

      {puedeVerPagos ? (
        <Seccion titulo="Registro (pago) de vacaciones" descripcion="Calculado por la API: sueldo diario = sueldo mensual / 23.83; monto = días solicitados × sueldo diario.">
          <AvisoNoDisponible lista={disponibilidad.datos} proceso="Registro de vacaciones" />
          <EstadoCarga cargando={registros.cargando} error={registros.error} vacio={registros.datos?.registros.length === 0} onReintentar={registros.recargar} mensajeVacio="No hay vacaciones registradas." />
          {registros.datos?.registros.length ? (
            <div className="overflow-x-auto">
              <table className={`${tableClass} min-w-[820px]`}>
                <thead><tr><th>N.º</th><th>Fecha</th><th>Solicitud</th><th>Empleado</th><th>Período devengado</th><th className="text-right">Días</th><th className="text-right">Sueldo diario</th><th className="text-right">Monto</th><th>Pago</th></tr></thead>
                <tbody>
                  {registros.datos.registros.map((registro) => (
                    <tr key={registro.registro} className={registro.nulo ? "opacity-60" : undefined}>
                      <td className="tabular-nums">{registro.registro}</td>
                      <td className="whitespace-nowrap">{formatoFecha(registro.fecha)}</td>
                      <td className="tabular-nums">{registro.numeroSolicitud}</td>
                      <td>{registro.codigoEmpleado} · {registro.nombreEmpleado}</td>
                      <td className="whitespace-nowrap">{formatoFecha(registro.inicioDevengado)} – {formatoFecha(registro.finalDevengado)}</td>
                      <td className="text-right tabular-nums">{registro.diasVacaciones}</td>
                      <td className="text-right tabular-nums">{formatoMonto(registro.sueldoDiario)}</td>
                      <td className="text-right tabular-nums">{formatoMonto(registro.montoVacaciones)}</td>
                      <td className="whitespace-nowrap">{formatoFecha(registro.fechaPago)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : null}
        </Seccion>
      ) : null}

      {edicion ? <DialogoSolicitud edicion={edicion} empleadoFijo={empleadoFijo} onClose={() => setEdicion(null)} onSaved={() => { setEdicion(null); solicitudes.recargar(); }} /> : null}
      {aprobando ? <DialogoAprobacion solicitud={aprobando} onClose={() => setAprobando(null)} onSaved={() => { setAprobando(null); solicitudes.recargar(); }} /> : null}
      {pagando ? <DialogoPago solicitud={pagando} onClose={() => setPagando(null)} onSaved={() => { setPagando(null); solicitudes.recargar(); registros.recargar(); }} /> : null}
    </div>
  );
}

export function DerechoVacaciones({ empleadoFijo }: { empleadoFijo?: number }) {
  const [empleado, setEmpleado] = useState<number | null>(empleadoFijo ?? null);
  const [aLaFecha, setALaFecha] = useState(hoy());
  const codigo = empleadoFijo ?? empleado;
  const cargar = useCallback((signal: AbortSignal) => rrhhApi.derecho(codigo ?? 0, aLaFecha, signal), [codigo, aLaFecha]);
  const { datos, cargando, error, recargar } = useCarga(codigo && aLaFecha ? cargar : null);
  return (
    <Seccion titulo="Derecho de vacaciones" descripcion="Según fecha de ingreso: 14 días laborables tras 1 año, 18 tras 5 años; proporcional (6–12 días) entre 5 y 11 meses.">
      <div className="grid gap-3 sm:grid-cols-[1fr_200px]">
        {empleadoFijo ? <span /> : <SelectorEmpleado valor={empleado} onChange={(valor) => setEmpleado(valor)} />}
        <Campo etiqueta="A la fecha"><input className={inputClass} type="date" value={aLaFecha} onChange={(event) => setALaFecha(event.target.value)} /></Campo>
      </div>
      <EstadoCarga cargando={cargando} error={error} onReintentar={recargar} />
      {datos ? (
        <dl className="grid gap-3 text-sm sm:grid-cols-2 lg:grid-cols-4">
          <Dato titulo="Ingreso" valor={formatoFecha(datos.fechaIngreso)} />
          <Dato titulo="Servicio" valor={`${datos.aniosServicio} años (${datos.mesesServicio} meses)`} />
          <Dato titulo="Días correspondientes" valor={String(datos.diasCorrespondientes)} detalle={datos.regla} />
          <Dato titulo="Período devengado" valor={`${formatoFecha(datos.inicioDevengado)} – ${formatoFecha(datos.finalDevengado)}`} />
          <Dato titulo="Sueldo mensual" valor={formatoMonto(datos.sueldoMensual)} />
          <Dato titulo="Sueldo diario" valor={formatoMonto(datos.sueldoDiario)} />
          <Dato titulo="Monto estimado" valor={formatoMonto(datos.montoEstimado)} />
          <Dato titulo="Año de vacaciones" valor={String(datos.anoVacaciones)} />
        </dl>
      ) : !codigo ? <p className="text-sm text-muted-foreground">Seleccione un empleado para calcular su derecho.</p> : null}
    </Seccion>
  );
}

function Dato({ titulo, valor, detalle }: { titulo: string; valor: string; detalle?: string }) {
  return (
    <div className="rounded-xl border border-border p-3">
      <dt className="text-xs uppercase tracking-wide text-muted-foreground">{titulo}</dt>
      <dd className="mt-1 font-semibold tabular-nums">{valor}</dd>
      {detalle ? <dd className="mt-1 text-xs text-muted-foreground">{detalle}</dd> : null}
    </div>
  );
}

function DialogoSolicitud({ edicion, empleadoFijo, onClose, onSaved }: { edicion: { registro: number | null; valores: SolicitudInput }; empleadoFijo?: number; onClose: () => void; onSaved: () => void }) {
  const [valores, setValores] = useState(edicion.valores);
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const cambiarFechas = (cambio: Partial<SolicitudInput>) => {
    const siguiente = { ...valores, ...cambio };
    setValores({ ...siguiente, diasSolicitados: Math.max(1, diasLaborables(siguiente.fechaInicio, siguiente.fechaFinal)) });
  };

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (guardando) return;
    const problema = errorSolicitud(valores);
    if (problema) return setError(problema);
    setGuardando(true);
    setError(null);
    try {
      const respuesta = await rrhhApi.guardarSolicitud(edicion.registro, { ...valores, observaciones: valores.observaciones.trim(), trabajaVacaciones: valores.trabajaVacaciones.trim() });
      sileo.success({ title: "Solicitud guardada", description: `Solicitud ${respuesta.registro}` });
      onSaved();
    } catch (problemaApi) {
      setError(mensajeError(problemaApi, "No se pudo guardar la solicitud."));
    } finally {
      setGuardando(false);
    }
  };

  return (
    <AppDialog open title={edicion.registro ? `Modificar solicitud ${edicion.registro}` : "Nueva solicitud de vacaciones"} onClose={() => !guardando && onClose()} closeDisabled={guardando} size="md">
      <form className="space-y-4" onSubmit={guardar}>
        <SelectorEmpleado valor={valores.codigoEmpleado || null} disabled={Boolean(empleadoFijo)} onChange={(codigo) => setValores({ ...valores, codigoEmpleado: codigo ?? 0 })} />
        <div className="grid gap-3 sm:grid-cols-2">
          <Campo etiqueta="Fecha de solicitud"><input className={inputClass} type="date" required value={valores.fechaSolicitud} onChange={(event) => setValores({ ...valores, fechaSolicitud: event.target.value })} /></Campo>
          <Campo etiqueta="Año de vacaciones"><input className={inputClass} type="number" inputMode="numeric" min={1950} max={2100} value={valores.anoVacaciones} onChange={(event) => setValores({ ...valores, anoVacaciones: Number(event.target.value) || 0 })} /></Campo>
          <Campo etiqueta="Desde"><input className={inputClass} type="date" required value={valores.fechaInicio} onChange={(event) => cambiarFechas({ fechaInicio: event.target.value })} /></Campo>
          <Campo etiqueta="Hasta"><input className={inputClass} type="date" required value={valores.fechaFinal} onChange={(event) => cambiarFechas({ fechaFinal: event.target.value })} /></Campo>
          <Campo etiqueta="Días solicitados" ayuda="Se sugieren los días laborables (lunes a viernes); puede ajustarlos."><input className={inputClass} type="number" inputMode="numeric" min={1} value={valores.diasSolicitados} onChange={(event) => setValores({ ...valores, diasSolicitados: Number(event.target.value) || 0 })} /></Campo>
          <Campo etiqueta="Trabaja en vacaciones"><input className={inputClass} maxLength={100} value={valores.trabajaVacaciones} onChange={(event) => setValores({ ...valores, trabajaVacaciones: event.target.value })} /></Campo>
        </div>
        <Campo etiqueta="Observaciones"><input className={inputClass} maxLength={100} value={valores.observaciones} onChange={(event) => setValores({ ...valores, observaciones: event.target.value })} /></Campo>
        {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
        <div className="flex justify-end gap-2">
          <button type="button" className={botonSecundario} disabled={guardando} onClick={onClose}>Cancelar</button>
          <button type="submit" className={botonPrimario} disabled={guardando}>{guardando ? "Guardando…" : "Guardar"}</button>
        </div>
      </form>
    </AppDialog>
  );
}

function DialogoAprobacion({ solicitud, onClose, onSaved }: { solicitud: SolicitudVacaciones; onClose: () => void; onSaved: () => void }) {
  const [valores, setValores] = useState({ fechaAprobacion: hoy(), autorizadoPor: 0, observaciones: "" });
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (guardando) return;
    if (!valores.autorizadoPor) return setError("Seleccione el empleado que autoriza.");
    if (!valores.fechaAprobacion) return setError("La fecha de aprobación es obligatoria.");
    setGuardando(true);
    setError(null);
    try {
      await rrhhApi.aprobar(solicitud.registro, { ...valores, observaciones: valores.observaciones.trim() });
      sileo.success({ title: "Solicitud aprobada", description: `Solicitud ${solicitud.registro}` });
      onSaved();
    } catch (problema) {
      setError(mensajeError(problema, "No se pudo aprobar la solicitud."));
    } finally {
      setGuardando(false);
    }
  };

  return (
    <AppDialog open title={`Aprobar solicitud ${solicitud.registro}`} description={`${solicitud.nombreEmpleado} · ${formatoFecha(solicitud.fechaInicio)} – ${formatoFecha(solicitud.fechaFinal)} · ${solicitud.diasSolicitados} días`} onClose={() => !guardando && onClose()} closeDisabled={guardando} size="md">
      <form className="space-y-4" onSubmit={guardar}>
        <SelectorEmpleado etiqueta="Autorizado por" valor={valores.autorizadoPor || null} onChange={(codigo) => setValores({ ...valores, autorizadoPor: codigo ?? 0 })} />
        <Campo etiqueta="Fecha de aprobación"><input className={inputClass} type="date" required value={valores.fechaAprobacion} onChange={(event) => setValores({ ...valores, fechaAprobacion: event.target.value })} /></Campo>
        <Campo etiqueta="Observaciones"><input className={inputClass} maxLength={100} value={valores.observaciones} onChange={(event) => setValores({ ...valores, observaciones: event.target.value })} /></Campo>
        {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
        <div className="flex justify-end gap-2">
          <button type="button" className={botonSecundario} disabled={guardando} onClick={onClose}>Cancelar</button>
          <button type="submit" className={botonPrimario} disabled={guardando}>{guardando ? "Aprobando…" : "Aprobar"}</button>
        </div>
      </form>
    </AppDialog>
  );
}

function DialogoPago({ solicitud, onClose, onSaved }: { solicitud: SolicitudVacaciones; onClose: () => void; onSaved: () => void }) {
  const [valores, setValores] = useState<RegistroVacacionesInput>({ fecha: hoy(), numeroSolicitud: solicitud.registro, fechaPago: hoy(), diasPrevios: 0, diasPosterior: 0 });
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const cargar = useCallback((signal: AbortSignal) => rrhhApi.derecho(solicitud.codigoEmpleado, solicitud.fechaInicio.slice(0, 10), signal), [solicitud]);
  const derecho = useCarga(cargar);

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (guardando) return;
    if (!valores.fecha || !valores.fechaPago) return setError("Complete las fechas.");
    if (valores.diasPrevios < 0 || valores.diasPosterior < 0) return setError("Los días previos y posteriores no pueden ser negativos.");
    setGuardando(true);
    setError(null);
    try {
      const respuesta = await rrhhApi.guardarRegistroVacaciones(null, valores);
      sileo.success({ title: "Vacaciones registradas", description: `Registro ${respuesta.registro}` });
      onSaved();
    } catch (problema) {
      setError(mensajeError(problema, "No se pudo registrar el pago de vacaciones."));
    } finally {
      setGuardando(false);
    }
  };

  const estimado = derecho.datos ? derecho.datos.sueldoDiario * solicitud.diasSolicitados : null;
  return (
    <AppDialog open title={`Registrar pago · solicitud ${solicitud.registro}`} description={`${solicitud.nombreEmpleado} · ${solicitud.diasSolicitados} días`} onClose={() => !guardando && onClose()} closeDisabled={guardando} size="md">
      <form className="space-y-4" onSubmit={guardar}>
        <EstadoCarga cargando={derecho.cargando} error={derecho.error} onReintentar={derecho.recargar} />
        {derecho.datos && estimado !== null ? (
          <Aviso>Sueldo mensual {formatoMonto(derecho.datos.sueldoMensual)} · diario {formatoMonto(derecho.datos.sueldoDiario)} · monto estimado <strong>{formatoMonto(estimado)}</strong>. La API recalcula al guardar.</Aviso>
        ) : null}
        <div className="grid gap-3 sm:grid-cols-2">
          <Campo etiqueta="Fecha del registro"><input className={inputClass} type="date" required value={valores.fecha} onChange={(event) => setValores({ ...valores, fecha: event.target.value })} /></Campo>
          <Campo etiqueta="Fecha de pago"><input className={inputClass} type="date" required value={valores.fechaPago} onChange={(event) => setValores({ ...valores, fechaPago: event.target.value })} /></Campo>
          <Campo etiqueta="Días previos" ayuda="Semántica legacy pendiente; por defecto 0."><input className={inputClass} type="number" inputMode="decimal" min={0} step="0.5" value={valores.diasPrevios} onChange={(event) => setValores({ ...valores, diasPrevios: Number(event.target.value) || 0 })} /></Campo>
          <Campo etiqueta="Días posteriores" ayuda="Semántica legacy pendiente; por defecto 0."><input className={inputClass} type="number" inputMode="decimal" min={0} step="0.5" value={valores.diasPosterior} onChange={(event) => setValores({ ...valores, diasPosterior: Number(event.target.value) || 0 })} /></Campo>
        </div>
        {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
        <div className="flex justify-end gap-2">
          <button type="button" className={botonSecundario} disabled={guardando} onClick={onClose}>Cancelar</button>
          <button type="submit" className={botonPrimario} disabled={guardando}>{guardando ? "Registrando…" : "Registrar pago"}</button>
        </div>
      </form>
    </AppDialog>
  );
}
