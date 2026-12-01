import { useCallback, useEffect, useState, type FormEvent } from "react";
import { FiEdit2, FiEye, FiPlus, FiTrash2 } from "react-icons/fi";
import { sileo } from "sileo";
import { AppDialog } from "@/components/ui/AppDialog";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import { nominaApi, type Registro, type TipoIngresoDeduccion } from "./nominaApi";
import { errorRegistro, esCancelacion, fechaIso, formatoFecha, formatoMonto, mensajeError, quincena, totalRegistro, type LineaRegistroEdicion } from "./nominaLogic";
import { Aviso, Campo, EstadoCarga, Interruptor, Seccion, botonPrimario, botonSecundario, inputClass, tableClass } from "./NominaUi";
import { useCarga } from "./useCarga";
import { SelectorEmpleado } from "./SelectorEmpleado";

interface Edicion {
  numero: number | null;
  soloLectura: boolean;
  fecha: string;
  codigoTipo: number;
  lineas: LineaRegistroEdicion[];
}

/** 527 Ingresos/deducciones variables (pa_nom_registros) y 575 consulta de los mismos registros. */
export default function RegistrosNomina() {
  const puedeCrear = useAccess(527, "create");
  const puedeModificar = useAccess(527, "modify");
  const periodo = quincena(new Date());
  const [desde, setDesde] = useState(periodo.desde);
  const [hasta, setHasta] = useState(periodo.hasta);
  const [codigoTipo, setCodigoTipo] = useState(0);
  const [incluirAnulados, setIncluirAnulados] = useState(false);
  const [tipos, setTipos] = useState<TipoIngresoDeduccion[]>([]);
  const [edicion, setEdicion] = useState<Edicion | null>(null);
  const [abriendo, setAbriendo] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    nominaApi.tipos(controller.signal).then(setTipos).catch((problema: unknown) => { if (!esCancelacion(problema)) setTipos([]); });
    return () => controller.abort();
  }, []);

  const cargar = useCallback(
    (signal: AbortSignal) => nominaApi.registros({ desde: desde || undefined, hasta: hasta || undefined, codigoTipo: codigoTipo || undefined, incluirAnulados }, signal),
    [desde, hasta, codigoTipo, incluirAnulados],
  );
  const { datos, cargando, error, recargar } = useCarga(cargar);

  const abrir = async (registro: Registro, soloLectura: boolean) => {
    if (abriendo) return;
    setAbriendo(true);
    try {
      const detalle = await nominaApi.registro(registro.numero);
      setEdicion({
        numero: registro.numero,
        soloLectura,
        fecha: detalle.encabezado.fecha.slice(0, 10),
        codigoTipo: detalle.encabezado.codigoTipo,
        lineas: detalle.lineas.map((linea) => ({ codigoEmpleado: linea.codigoEmpleado, nombre: linea.nombreEmpleado, cantidad: linea.cantidad, monto: linea.monto })),
      });
    } catch (problema) {
      sileo.error({ title: "No se pudo abrir el registro", description: mensajeError(problema, "Intente de nuevo.") });
    } finally {
      setAbriendo(false);
    }
  };

  const opcionesTipos = tipos
    .filter((tipo) => tipo.nulo === 0 && tipo.codigo > 5)
    .map((tipo) => ({ value: String(tipo.codigo), text: `${tipo.codigo} · ${tipo.descripcion} (${tipo.funcion === 1 ? "ingreso" : "deducción"})` }));

  return (
    <Seccion
      titulo="Ingresos y deducciones variables"
      descripcion="Horas extras, comisiones, días no laborados… Se suman a la nómina cuyo período contiene la fecha del registro."
      accion={puedeCrear ? <button type="button" className={botonPrimario} onClick={() => setEdicion({ numero: null, soloLectura: false, fecha: fechaIso(new Date()), codigoTipo: 0, lineas: [] })}><FiPlus aria-hidden="true" /> Nuevo registro</button> : null}
    >
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        <Campo etiqueta="Desde"><input className={inputClass} type="date" value={desde} onChange={(event) => setDesde(event.target.value)} /></Campo>
        <Campo etiqueta="Hasta"><input className={inputClass} type="date" value={hasta} onChange={(event) => setHasta(event.target.value)} /></Campo>
        <div className="space-y-1.5"><span className="text-sm font-medium">Tipo</span>
          <SearchableSelect label="Filtrar por tipo" placeholder="Todos los tipos" value={codigoTipo ? String(codigoTipo) : ""}
            options={[{ value: "", text: "Todos los tipos" }, ...tipos.map((tipo) => ({ value: String(tipo.codigo), text: `${tipo.codigo} · ${tipo.descripcion}` }))]}
            onChange={(valor) => setCodigoTipo(Number(valor) || 0)} />
        </div>
        <div className="flex items-end"><Interruptor etiqueta="Incluir anulados" valor={incluirAnulados} onChange={setIncluirAnulados} /></div>
      </div>
      <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} mensajeVacio="No hay registros en el período." />
      {datos?.length ? (
        <div className="overflow-x-auto">
          <table className={`${tableClass} min-w-[640px]`}>
            <thead><tr><th>Número</th><th>Fecha</th><th>Tipo</th><th className="text-right">Empleados</th><th className="text-right">Total</th><th>Estado</th><th className="w-24"><span className="sr-only">Acciones</span></th></tr></thead>
            <tbody>
              {datos.map((registro) => (
                <tr key={registro.numero} className={registro.nulo ? "opacity-60" : undefined}>
                  <td className="tabular-nums">{registro.numero}</td>
                  <td className="whitespace-nowrap">{formatoFecha(registro.fecha)} <span className="text-xs text-muted-foreground">{registro.hora}</span></td>
                  <td>{registro.descripcionTipo} <span className="text-xs text-muted-foreground">({registro.funcion === 1 ? "+" : "−"})</span></td>
                  <td className="text-right tabular-nums">{registro.cantidadEmpleados}</td>
                  <td className="text-right tabular-nums">{formatoMonto(registro.total)}</td>
                  <td>{registro.nulo ? "Nulo" : "Activo"}</td>
                  <td className="whitespace-nowrap">
                    <button type="button" aria-label={`Ver registro ${registro.numero}`} disabled={abriendo} className="inline-flex size-11 items-center justify-center rounded-xl hover:bg-muted" onClick={() => void abrir(registro, true)}><FiEye aria-hidden="true" /></button>
                    {puedeModificar && !registro.nulo ? <button type="button" aria-label={`Editar registro ${registro.numero}`} disabled={abriendo} className="inline-flex size-11 items-center justify-center rounded-xl hover:bg-muted" onClick={() => void abrir(registro, false)}><FiEdit2 aria-hidden="true" /></button> : null}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}
      {edicion ? <DialogoRegistro edicion={edicion} opcionesTipos={opcionesTipos} onClose={() => setEdicion(null)} onSaved={() => { setEdicion(null); recargar(); }} /> : null}
    </Seccion>
  );
}

function DialogoRegistro({ edicion, opcionesTipos, onClose, onSaved }: { edicion: Edicion; opcionesTipos: { value: string; text: string }[]; onClose: () => void; onSaved: () => void }) {
  const [valores, setValores] = useState(edicion);
  const [empleado, setEmpleado] = useState<{ codigo: number; nombre: string } | null>(null);
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const soloLectura = valores.soloLectura;

  const agregar = () => {
    if (!empleado) return;
    if (valores.lineas.some((linea) => linea.codigoEmpleado === empleado.codigo)) return setError("Ese empleado ya está en el registro.");
    setError(null);
    setValores({ ...valores, lineas: [...valores.lineas, { codigoEmpleado: empleado.codigo, nombre: empleado.nombre, cantidad: 1, monto: 0 }] });
    setEmpleado(null);
  };
  const cambiar = (indice: number, clave: "cantidad" | "monto", valor: number) =>
    setValores({ ...valores, lineas: valores.lineas.map((linea, i) => (i === indice ? { ...linea, [clave]: valor } : linea)) });

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (guardando || soloLectura) return;
    const problema = errorRegistro(valores.codigoTipo, valores.fecha, valores.lineas);
    if (problema) return setError(problema);
    setGuardando(true);
    setError(null);
    try {
      const respuesta = await nominaApi.guardarRegistro(valores.numero, {
        fecha: valores.fecha,
        codigoTipo: valores.codigoTipo,
        lineas: valores.lineas.map(({ codigoEmpleado, cantidad, monto }) => ({ codigoEmpleado, cantidad, monto })),
      });
      sileo.success({ title: "Registro guardado", description: `Número ${respuesta.numero}` });
      onSaved();
    } catch (problemaApi) {
      setError(mensajeError(problemaApi, "No se pudo guardar el registro."));
    } finally {
      setGuardando(false);
    }
  };

  return (
    <AppDialog open size="lg" title={valores.numero ? `${soloLectura ? "Registro" : "Modificar registro"} ${valores.numero}` : "Nuevo registro de ingresos/deducciones"} onClose={() => !guardando && onClose()} closeDisabled={guardando}>
      <form className="space-y-4" onSubmit={guardar}>
        <div className="grid gap-3 sm:grid-cols-2">
          <Campo etiqueta="Fecha"><input className={inputClass} type="date" disabled={soloLectura} value={valores.fecha} onChange={(event) => setValores({ ...valores, fecha: event.target.value })} /></Campo>
          <div className="space-y-1.5"><span className="text-sm font-medium">Tipo</span>
            <SearchableSelect label="Tipo de ingreso/deducción" placeholder="Seleccionar tipo" disabled={soloLectura} value={valores.codigoTipo ? String(valores.codigoTipo) : ""} options={opcionesTipos} onChange={(valor) => setValores({ ...valores, codigoTipo: Number(valor) || 0 })} />
          </div>
        </div>
        {!soloLectura ? (
          <div className="grid items-end gap-2 sm:grid-cols-[1fr_auto]">
            <SelectorEmpleado valor={empleado?.codigo ?? null} onChange={(codigo, encontrado) => setEmpleado(codigo && encontrado ? { codigo, nombre: encontrado.nombre } : null)} />
            <button type="button" className={botonSecundario} disabled={!empleado} onClick={agregar}><FiPlus aria-hidden="true" /> Agregar</button>
          </div>
        ) : null}
        <div className="space-y-2">
          {valores.lineas.map((linea, indice) => (
            <div key={linea.codigoEmpleado} className="grid grid-cols-2 items-end gap-2 rounded-xl border border-border p-3 sm:grid-cols-[1fr_7rem_9rem_7rem_auto]">
              <p className="col-span-2 text-sm font-medium sm:col-span-1">{linea.codigoEmpleado} · {linea.nombre}</p>
              <Campo etiqueta="Cantidad"><input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01" disabled={soloLectura} value={linea.cantidad} onChange={(event) => cambiar(indice, "cantidad", Number(event.target.value) || 0)} /></Campo>
              <Campo etiqueta="Monto"><input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01" disabled={soloLectura} value={linea.monto} onChange={(event) => cambiar(indice, "monto", Number(event.target.value) || 0)} /></Campo>
              <p className="text-right text-sm tabular-nums"><span className="block text-xs text-muted-foreground">Importe</span>{formatoMonto(linea.cantidad * linea.monto)}</p>
              {!soloLectura ? <button type="button" aria-label={`Quitar ${linea.nombre}`} className="inline-flex size-11 items-center justify-center rounded-xl hover:bg-muted" onClick={() => setValores({ ...valores, lineas: valores.lineas.filter((_, i) => i !== indice) })}><FiTrash2 aria-hidden="true" /></button> : null}
            </div>
          ))}
          {valores.lineas.length === 0 ? <p className="text-sm text-muted-foreground">Agregue los empleados del registro.</p> : null}
        </div>
        <p className="text-right text-base font-semibold tabular-nums">Total: {formatoMonto(totalRegistro(valores.lineas))}</p>
        {valores.numero && !soloLectura ? <Aviso>No se pueden modificar registros de un período con nómina cerrada.</Aviso> : null}
        {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
        <div className="flex justify-end gap-2">
          <button type="button" className={botonSecundario} disabled={guardando} onClick={onClose}>{soloLectura ? "Cerrar" : "Cancelar"}</button>
          {!soloLectura ? <button type="submit" className={botonPrimario} disabled={guardando}>{guardando ? "Guardando…" : "Guardar"}</button> : null}
        </div>
      </form>
    </AppDialog>
  );
}
