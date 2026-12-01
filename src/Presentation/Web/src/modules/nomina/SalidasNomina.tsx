import { useCallback, useState, type FormEvent } from "react";
import { FiLogOut, FiPrinter, FiTrendingUp } from "react-icons/fi";
import { Link } from "react-router-dom";
import { sileo } from "sileo";
import { AppDialog } from "@/components/ui/AppDialog";
import { useAccess } from "@/modules/security/useAccess";
import { fechaIso, formatoFecha, formatoMonto, mensajeError } from "./nominaLogic";
import { Aviso, Campo, EstadoCarga, Interruptor, Seccion, botonPrimario, botonSecundario, inputClass, tableClass } from "./NominaUi";
import { rrhhApi } from "./rrhhApi";
import { disponible } from "./rrhhLogic";
import { AvisoNoDisponible } from "./RrhhUi";
import { useDisponibilidadRrhh } from "./useDisponibilidadRrhh";
import { SelectorEmpleado } from "./SelectorEmpleado";
import { useCarga } from "./useCarga";

const hoy = () => fechaIso(new Date());

/** Cambio de sueldo (pa_nom_empleados_cambio_sueldo) y salidas/despidos (fecsal, motsal; FRX nomrepdespidos001-002). */
export default function SalidasNomina({ empleadoFijo }: { empleadoFijo?: number }) {
  return (
    <div className="space-y-4">
      <CambiosSueldo empleadoFijo={empleadoFijo} />
      <Salidas empleadoFijo={empleadoFijo} />
    </div>
  );
}

export function CambiosSueldo({ empleadoFijo }: { empleadoFijo?: number }) {
  const disponibilidad = useDisponibilidadRrhh();
  const puedeModificar = useAccess(500, "modify");
  const [empleado, setEmpleado] = useState<number | null>(empleadoFijo ?? null);
  const [abierto, setAbierto] = useState(false);
  const codigo = empleadoFijo ?? empleado ?? undefined;
  const cargar = useCallback((signal: AbortSignal) => rrhhApi.cambiosSueldo({ codigoEmpleado: codigo }, signal), [codigo]);
  const { datos, cargando, error, recargar } = useCarga(cargar);
  const habilitado = disponible(disponibilidad.datos, "Cambio de sueldo") === true;

  return (
    <Seccion
      titulo="Cambios de sueldo"
      descripcion="Historial de sueldos. El procedimiento registra el cambio y actualiza el sueldo de la ficha."
      accion={puedeModificar ? <button type="button" className={botonPrimario} disabled={!habilitado} onClick={() => setAbierto(true)}><FiTrendingUp aria-hidden="true" /> Cambiar sueldo</button> : null}
    >
      <AvisoNoDisponible lista={disponibilidad.datos} proceso="Cambio de sueldo" />
      {disponibilidad.datos && !habilitado ? <Aviso>Mientras tanto, el sueldo puede modificarse desde la ficha del empleado (sin historial).</Aviso> : null}
      {empleadoFijo ? null : <SelectorEmpleado valor={empleado} incluirInactivos onChange={(valor) => setEmpleado(valor)} />}
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.registros.length === 0} onReintentar={recargar} mensajeVacio="No hay cambios de sueldo registrados." />
      {datos?.registros.length ? (
        <div className="overflow-x-auto">
          <table className={`${tableClass} min-w-[680px]`}>
            <thead><tr><th>N.º</th><th>Fecha</th><th>Empleado</th><th className="text-right">Sueldo anterior</th><th className="text-right">Nuevo sueldo</th><th>Autorizó</th><th>Motivo</th></tr></thead>
            <tbody>
              {datos.registros.map((cambio) => (
                <tr key={cambio.registro} className={cambio.nulo ? "opacity-60" : undefined}>
                  <td className="tabular-nums">{cambio.registro}</td>
                  <td className="whitespace-nowrap">{formatoFecha(cambio.fechaRegistro)}</td>
                  <td>{cambio.codigoEmpleado} · {cambio.nombreEmpleado}</td>
                  <td className="text-right tabular-nums">{formatoMonto(cambio.sueldoActual)}</td>
                  <td className="text-right tabular-nums">{formatoMonto(cambio.nuevoSueldo)}</td>
                  <td className="tabular-nums">{cambio.autorizadoPor}</td>
                  <td>{cambio.motivo}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}
      {abierto ? <DialogoCambioSueldo empleadoFijo={codigo} onClose={() => setAbierto(false)} onSaved={() => { setAbierto(false); recargar(); }} /> : null}
    </Seccion>
  );
}

function DialogoCambioSueldo({ empleadoFijo, onClose, onSaved }: { empleadoFijo?: number; onClose: () => void; onSaved: () => void }) {
  const [valores, setValores] = useState({ codigoEmpleado: empleadoFijo ?? 0, nuevoSueldo: 0, autorizadoPor: 0, motivo: "" });
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (guardando) return;
    if (!valores.codigoEmpleado) return setError("Seleccione el empleado.");
    if (!(valores.nuevoSueldo > 0)) return setError("El nuevo sueldo debe ser mayor que cero.");
    if (!valores.autorizadoPor) return setError("Seleccione quién autoriza el cambio.");
    if (!valores.motivo.trim()) return setError("El motivo es obligatorio.");
    setGuardando(true);
    setError(null);
    try {
      await rrhhApi.cambiarSueldo({ ...valores, motivo: valores.motivo.trim() });
      sileo.success({ title: "Sueldo actualizado" });
      onSaved();
    } catch (problema) {
      setError(mensajeError(problema, "No se pudo registrar el cambio de sueldo."));
    } finally {
      setGuardando(false);
    }
  };

  return (
    <AppDialog open title="Cambio de sueldo" onClose={() => !guardando && onClose()} closeDisabled={guardando} size="md">
      <form className="space-y-4" onSubmit={guardar}>
        <SelectorEmpleado valor={valores.codigoEmpleado || null} disabled={Boolean(empleadoFijo)} onChange={(codigo) => setValores({ ...valores, codigoEmpleado: codigo ?? 0 })} />
        <Campo etiqueta="Nuevo sueldo mensual"><input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01" value={valores.nuevoSueldo} onChange={(event) => setValores({ ...valores, nuevoSueldo: Number(event.target.value) || 0 })} /></Campo>
        <SelectorEmpleado etiqueta="Autorizado por" valor={valores.autorizadoPor || null} onChange={(codigo) => setValores({ ...valores, autorizadoPor: codigo ?? 0 })} />
        <Campo etiqueta="Motivo"><input className={inputClass} maxLength={100} value={valores.motivo} onChange={(event) => setValores({ ...valores, motivo: event.target.value })} /></Campo>
        {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
        <div className="flex justify-end gap-2">
          <button type="button" className={botonSecundario} disabled={guardando} onClick={onClose}>Cancelar</button>
          <button type="submit" className={botonPrimario} disabled={guardando}>{guardando ? "Guardando…" : "Guardar"}</button>
        </div>
      </form>
    </AppDialog>
  );
}

export function Salidas({ empleadoFijo }: { empleadoFijo?: number }) {
  const puedeModificar = useAccess(500, "modify");
  const puedeImprimir = useAccess(550, "print");
  const [desde, setDesde] = useState(`${new Date().getFullYear()}-01-01`);
  const [hasta, setHasta] = useState(hoy());
  const [registrando, setRegistrando] = useState<number | null | "nuevo">(null);
  const cargar = useCallback(
    (signal: AbortSignal) => rrhhApi.salidas(empleadoFijo ? { codigoEmpleado: empleadoFijo } : { desde, hasta }, signal),
    [empleadoFijo, desde, hasta],
  );
  const { datos, cargando, error, recargar } = useCarga(cargar);
  const filas = (datos ?? []).filter((salida) => !empleadoFijo || salida.fechaSalida);

  return (
    <Seccion
      titulo="Salidas y despidos"
      descripcion="Registra fecha y motivo de salida (fecsal, motsal) e inactiva al empleado. Cartas de renuncia y despido (nomrepdespidos001-002)."
      accion={puedeModificar ? <button type="button" className={botonPrimario} onClick={() => setRegistrando(empleadoFijo ?? "nuevo")}><FiLogOut aria-hidden="true" /> Registrar salida</button> : null}
    >
      {empleadoFijo ? null : (
        <div className="grid gap-3 sm:grid-cols-2">
          <Campo etiqueta="Desde"><input className={inputClass} type="date" value={desde} onChange={(event) => setDesde(event.target.value)} /></Campo>
          <Campo etiqueta="Hasta"><input className={inputClass} type="date" value={hasta} onChange={(event) => setHasta(event.target.value)} /></Campo>
        </div>
      )}
      <EstadoCarga cargando={cargando} error={error} vacio={datos !== null && filas.length === 0} onReintentar={recargar} mensajeVacio={empleadoFijo ? "El empleado no tiene salida registrada." : "No hay salidas en el período."} />
      {filas.length ? (
        <div className="overflow-x-auto">
          <table className={`${tableClass} min-w-[760px]`}>
            <thead><tr><th>Empleado</th><th>Cargo</th><th>Ingreso</th><th>Salida</th><th>Motivo</th><th>Estado</th><th className="w-48"><span className="sr-only">Cartas</span></th></tr></thead>
            <tbody>
              {filas.map((salida) => (
                <tr key={salida.codigoEmpleado}>
                  <td>{salida.codigoEmpleado} · {salida.nombreEmpleado}</td>
                  <td>{salida.cargo}</td>
                  <td className="whitespace-nowrap">{formatoFecha(salida.fechaIngreso)}</td>
                  <td className="whitespace-nowrap">{formatoFecha(salida.fechaSalida)}</td>
                  <td>{salida.motivo}</td>
                  <td>{salida.nulo ? "Inactivo" : "Activo"}</td>
                  <td>
                    {puedeImprimir ? (
                      <div className="flex flex-wrap justify-end gap-1">
                        <Link className={botonSecundario} to={`/nomina/imprimir/rrhh-carta-renuncia?codigoEmpleado=${salida.codigoEmpleado}`}><FiPrinter aria-hidden="true" /> Renuncia</Link>
                        <Link className={botonSecundario} to={`/nomina/imprimir/rrhh-carta-despido?codigoEmpleado=${salida.codigoEmpleado}`}><FiPrinter aria-hidden="true" /> Despido</Link>
                      </div>
                    ) : null}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}
      {puedeImprimir && !empleadoFijo ? <Link className={botonSecundario} to={`/nomina/imprimir/rrhh-salidas?desde=${desde}&hasta=${hasta}`}><FiPrinter aria-hidden="true" /> Listado de salidas</Link> : null}
      {registrando !== null ? (
        <DialogoSalida empleado={registrando === "nuevo" ? null : registrando} onClose={() => setRegistrando(null)} onSaved={() => { setRegistrando(null); recargar(); }} />
      ) : null}
    </Seccion>
  );
}

function DialogoSalida({ empleado, onClose, onSaved }: { empleado: number | null; onClose: () => void; onSaved: () => void }) {
  const [codigo, setCodigo] = useState<number | null>(empleado);
  const [valores, setValores] = useState({ fechaSalida: hoy(), motivo: "", inactivar: true });
  const [confirmar, setConfirmar] = useState(false);
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (guardando) return;
    if (!codigo) return setError("Seleccione el empleado.");
    if (!valores.fechaSalida) return setError("La fecha de salida es obligatoria.");
    if (!valores.motivo.trim()) return setError("El motivo es obligatorio.");
    if (!confirmar) return setError("Confirme que desea registrar la salida.");
    setGuardando(true);
    setError(null);
    try {
      await rrhhApi.registrarSalida(codigo, { ...valores, motivo: valores.motivo.trim() });
      sileo.success({ title: "Salida registrada", description: valores.inactivar ? "El empleado quedó inactivo." : undefined });
      onSaved();
    } catch (problema) {
      setError(mensajeError(problema, "No se pudo registrar la salida."));
    } finally {
      setGuardando(false);
    }
  };

  return (
    <AppDialog open title="Registrar salida del empleado" tone="danger" onClose={() => !guardando && onClose()} closeDisabled={guardando} size="md">
      <form className="space-y-4" onSubmit={guardar}>
        <SelectorEmpleado valor={codigo} disabled={Boolean(empleado)} onChange={(valor) => setCodigo(valor)} />
        <Campo etiqueta="Fecha de salida"><input className={inputClass} type="date" required value={valores.fechaSalida} onChange={(event) => setValores({ ...valores, fechaSalida: event.target.value })} /></Campo>
        <Campo etiqueta="Motivo" ayuda="Renuncia, despido, desahucio, fin de contrato… (máx. 200)"><input className={inputClass} maxLength={200} value={valores.motivo} onChange={(event) => setValores({ ...valores, motivo: event.target.value })} /></Campo>
        <Interruptor etiqueta="Inactivar al empleado (no se incluirá en nóminas)" valor={valores.inactivar} onChange={(inactivar) => setValores({ ...valores, inactivar })} />
        <Interruptor etiqueta="Confirmo el registro de la salida" valor={confirmar} onChange={setConfirmar} />
        {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
        <div className="flex justify-end gap-2">
          <button type="button" className={botonSecundario} disabled={guardando} onClick={onClose}>Cancelar</button>
          <button type="submit" className={botonPrimario} disabled={guardando || !confirmar}>{guardando ? "Guardando…" : "Registrar salida"}</button>
        </div>
      </form>
    </AppDialog>
  );
}
