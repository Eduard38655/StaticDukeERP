import { useCallback, useState, type FormEvent } from "react";
import { FiEdit2, FiPlus } from "react-icons/fi";
import { sileo } from "sileo";
import { AppDialog } from "@/components/ui/AppDialog";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import { fechaIso, formatoFecha, mensajeError } from "./nominaLogic";
import { Campo, EstadoCarga, Seccion, botonPrimario, botonSecundario, inputClass, tableClass } from "./NominaUi";
import { rrhhApi, tiposNovedad, type Novedad, type NovedadInput, type TipoNovedad } from "./rrhhApi";
import { diasCalendario, disponible, errorNovedad, etiquetasNovedad, opcionesMedioDia, opcionesTipoNovedad, procesoPorNovedad, textoOpcion } from "./rrhhLogic";
import { AvisoNoDisponible } from "./RrhhUi";
import { useDisponibilidadRrhh } from "./useDisponibilidadRrhh";
import { SelectorEmpleado } from "./SelectorEmpleado";
import { useCarga } from "./useCarga";

const hoy = () => fechaIso(new Date());

const vacia = (codigoEmpleado: number, tipo: TipoNovedad): NovedadInput => ({
  codigoEmpleado,
  descripcion: "",
  fechaInicio: hoy(),
  fechaFinal: hoy(),
  dias: 1,
  horas: 0,
  centroEstudios: "",
  idTipo: opcionesTipoNovedad[tipo][0].valor,
  fechaAusencia: hoy(),
  medioDia: 1,
  notificadoPor: "",
  nota: "",
});

/** Licencias, permisos, ausencias y capacitación (pa_nom_empleados_licencia/permisos/ausencia/capacitacion). Código padre 500. */
export default function NovedadesNomina({ empleadoFijo }: { empleadoFijo?: number }) {
  const disponibilidad = useDisponibilidadRrhh();
  const puedeCrear = useAccess(500, "create");
  const puedeModificar = useAccess(500, "modify");
  const [tipo, setTipo] = useState<TipoNovedad>("licencias");
  const [empleado, setEmpleado] = useState<number | null>(empleadoFijo ?? null);
  const [edicion, setEdicion] = useState<{ registro: number | null; valores: NovedadInput } | null>(null);
  const codigo = empleadoFijo ?? empleado ?? undefined;
  const cargar = useCallback((signal: AbortSignal) => rrhhApi.novedades(tipo, { codigoEmpleado: codigo }, signal), [tipo, codigo]);
  const { datos, cargando, error, recargar } = useCarga(cargar);
  const habilitado = disponible(disponibilidad.datos, procesoPorNovedad[tipo]) === true;
  const etiqueta = etiquetasNovedad[tipo];

  return (
    <Seccion
      titulo="Licencias, permisos, ausencias y capacitación"
      descripcion="Historial por empleado. Los tipos no tienen catálogo en la base (identificadores inferidos)."
      accion={puedeCrear ? <button type="button" className={botonPrimario} disabled={!habilitado} onClick={() => setEdicion({ registro: null, valores: vacia(codigo ?? 0, tipo) })}><FiPlus aria-hidden="true" /> Nueva {etiqueta.singular}</button> : null}
    >
      <div role="tablist" aria-label="Tipo de novedad" className="flex gap-1 overflow-x-auto rounded-xl border border-border p-1">
        {tiposNovedad.map((item) => (
          <button key={item} type="button" role="tab" aria-selected={tipo === item} onClick={() => setTipo(item)}
            className={`inline-flex min-h-11 shrink-0 items-center rounded-lg px-4 text-sm font-semibold ${tipo === item ? "bg-primary text-primary-foreground" : "text-muted-foreground hover:bg-muted"}`}>
            {etiquetasNovedad[item].plural}
          </button>
        ))}
      </div>
      <AvisoNoDisponible lista={disponibilidad.datos} proceso={procesoPorNovedad[tipo]} />
      {empleadoFijo ? null : <SelectorEmpleado valor={empleado} incluirInactivos onChange={(valor) => setEmpleado(valor)} />}
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.registros.length === 0} onReintentar={recargar} mensajeVacio="No hay registros." />
      {datos?.registros.length ? (
        <div className="overflow-x-auto">
          <table className={`${tableClass} min-w-[760px]`}>
            <thead>
              <tr>
                <th>N.º</th><th>Empleado</th><th>Tipo</th><th>{tipo === "ausencias" ? "Momento" : "Descripción"}</th><th>Desde</th><th>Hasta</th>
                <th className="text-right">{tipo === "capacitaciones" ? "Horas" : "Días"}</th><th>{tipo === "capacitaciones" ? "Centro" : tipo === "ausencias" ? "Notificado por" : ""}</th>
                <th className="w-12"><span className="sr-only">Acciones</span></th>
              </tr>
            </thead>
            <tbody>
              {datos.registros.map((novedad: Novedad) => (
                <tr key={novedad.registro} className={novedad.nulo ? "opacity-60" : undefined}>
                  <td className="tabular-nums">{novedad.registro}</td>
                  <td>{novedad.codigoEmpleado} · {novedad.nombreEmpleado}</td>
                  <td>{textoOpcion(opcionesTipoNovedad[tipo], novedad.idTipo)}</td>
                  <td>{tipo === "ausencias" ? textoOpcion(opcionesMedioDia, novedad.medioDia) : novedad.descripcion}</td>
                  <td className="whitespace-nowrap">{formatoFecha(novedad.fechaInicio)}</td>
                  <td className="whitespace-nowrap">{formatoFecha(novedad.fechaFinal)}</td>
                  <td className="text-right tabular-nums">{tipo === "capacitaciones" ? novedad.horas : novedad.dias}</td>
                  <td>{tipo === "capacitaciones" ? novedad.centroEstudios : tipo === "ausencias" ? novedad.notificadoPor : ""}</td>
                  <td>
                    {puedeModificar && !novedad.nulo && habilitado ? (
                      <button type="button" aria-label={`Editar ${etiqueta.singular} ${novedad.registro}`} className="inline-flex size-11 items-center justify-center rounded-xl hover:bg-muted"
                        onClick={() => setEdicion({ registro: novedad.registro, valores: { codigoEmpleado: novedad.codigoEmpleado, descripcion: novedad.descripcion, fechaInicio: novedad.fechaInicio.slice(0, 10), fechaFinal: novedad.fechaFinal.slice(0, 10), dias: novedad.dias, horas: novedad.horas, centroEstudios: novedad.centroEstudios, idTipo: novedad.idTipo, fechaAusencia: novedad.fechaAusencia?.slice(0, 10) ?? null, medioDia: novedad.medioDia, notificadoPor: novedad.notificadoPor, nota: novedad.nota } })}>
                        <FiEdit2 aria-hidden="true" />
                      </button>
                    ) : null}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}
      {edicion ? <DialogoNovedad tipo={tipo} edicion={edicion} empleadoFijo={empleadoFijo} onClose={() => setEdicion(null)} onSaved={() => { setEdicion(null); recargar(); }} /> : null}
    </Seccion>
  );
}

function DialogoNovedad({ tipo, edicion, empleadoFijo, onClose, onSaved }: {
  tipo: TipoNovedad;
  edicion: { registro: number | null; valores: NovedadInput };
  empleadoFijo?: number;
  onClose: () => void;
  onSaved: () => void;
}) {
  const [valores, setValores] = useState(edicion.valores);
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const etiqueta = etiquetasNovedad[tipo];
  const cambiarFechas = (cambio: Partial<NovedadInput>) => {
    const siguiente = { ...valores, ...cambio };
    setValores({ ...siguiente, dias: Math.max(1, diasCalendario(siguiente.fechaInicio, siguiente.fechaFinal)) });
  };

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (guardando) return;
    const problema = errorNovedad(tipo, valores);
    if (problema) return setError(problema);
    setGuardando(true);
    setError(null);
    try {
      const respuesta = await rrhhApi.guardarNovedad(tipo, edicion.registro, { ...valores, descripcion: valores.descripcion.trim(), centroEstudios: valores.centroEstudios.trim(), notificadoPor: valores.notificadoPor.trim(), nota: valores.nota.trim() });
      sileo.success({ title: `${etiqueta.plural}: registro guardado`, description: `Registro ${respuesta.registro}` });
      onSaved();
    } catch (problemaApi) {
      setError(mensajeError(problemaApi, "No se pudo guardar el registro."));
    } finally {
      setGuardando(false);
    }
  };

  return (
    <AppDialog open title={edicion.registro ? `Modificar ${etiqueta.singular} ${edicion.registro}` : `Nueva ${etiqueta.singular}`} onClose={() => !guardando && onClose()} closeDisabled={guardando} size="md">
      <form className="space-y-4" onSubmit={guardar}>
        <SelectorEmpleado valor={valores.codigoEmpleado || null} disabled={Boolean(empleadoFijo) || Boolean(edicion.registro)} onChange={(codigo) => setValores({ ...valores, codigoEmpleado: codigo ?? 0 })} />
        <div className="grid gap-3 sm:grid-cols-2">
          <div className="space-y-1.5"><span className="text-sm font-medium">Tipo</span>
            <SearchableSelect label="Tipo" placeholder="Tipo" value={String(valores.idTipo || "")} options={opcionesTipoNovedad[tipo].map((opcion) => ({ value: String(opcion.valor), text: opcion.texto }))} onChange={(valor) => setValores({ ...valores, idTipo: Number(valor) || 0 })} />
          </div>
          {tipo === "ausencias" ? (
            <div className="space-y-1.5"><span className="text-sm font-medium">Momento del día</span>
              <SearchableSelect label="Momento del día" placeholder="Momento" value={String(valores.medioDia || "")} options={opcionesMedioDia.map((opcion) => ({ value: String(opcion.valor), text: opcion.texto }))} onChange={(valor) => setValores({ ...valores, medioDia: Number(valor) || 0 })} />
            </div>
          ) : (
            <Campo etiqueta="Descripción"><input className={inputClass} maxLength={100} required value={valores.descripcion} onChange={(event) => setValores({ ...valores, descripcion: event.target.value })} /></Campo>
          )}
          <Campo etiqueta="Desde"><input className={inputClass} type="date" required value={valores.fechaInicio} onChange={(event) => cambiarFechas({ fechaInicio: event.target.value })} /></Campo>
          <Campo etiqueta="Hasta"><input className={inputClass} type="date" required value={valores.fechaFinal} onChange={(event) => cambiarFechas({ fechaFinal: event.target.value })} /></Campo>
          {tipo === "licencias" || tipo === "permisos" ? (
            <Campo etiqueta="Días"><input className={inputClass} type="number" inputMode="numeric" min={1} value={valores.dias} onChange={(event) => setValores({ ...valores, dias: Number(event.target.value) || 0 })} /></Campo>
          ) : null}
          {tipo === "capacitaciones" ? (
            <>
              <Campo etiqueta="Horas"><input className={inputClass} type="number" inputMode="numeric" min={1} value={valores.horas} onChange={(event) => setValores({ ...valores, horas: Number(event.target.value) || 0 })} /></Campo>
              <Campo etiqueta="Centro de estudios"><input className={inputClass} maxLength={100} value={valores.centroEstudios} onChange={(event) => setValores({ ...valores, centroEstudios: event.target.value })} /></Campo>
            </>
          ) : null}
          {tipo === "ausencias" ? (
            <>
              <Campo etiqueta="Fecha de la ausencia" ayuda="Al modificar, el SP legacy no actualiza esta fecha (defecto heredado)."><input className={inputClass} type="date" value={valores.fechaAusencia ?? ""} onChange={(event) => setValores({ ...valores, fechaAusencia: event.target.value || null })} /></Campo>
              <Campo etiqueta="Notificado por"><input className={inputClass} maxLength={100} value={valores.notificadoPor} onChange={(event) => setValores({ ...valores, notificadoPor: event.target.value })} /></Campo>
            </>
          ) : null}
        </div>
        {tipo === "ausencias" ? <Campo etiqueta="Nota"><input className={inputClass} maxLength={100} value={valores.nota} onChange={(event) => setValores({ ...valores, nota: event.target.value })} /></Campo> : null}
        {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
        <div className="flex justify-end gap-2">
          <button type="button" className={botonSecundario} disabled={guardando} onClick={onClose}>Cancelar</button>
          <button type="submit" className={botonPrimario} disabled={guardando}>{guardando ? "Guardando…" : "Guardar"}</button>
        </div>
      </form>
    </AppDialog>
  );
}
