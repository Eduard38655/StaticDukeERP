import { useCallback, useEffect, useState, type FormEvent } from "react";
import { FiEdit2, FiPlus, FiPrinter } from "react-icons/fi";
import { Link } from "react-router-dom";
import { sileo } from "sileo";
import { AppDialog } from "@/components/ui/AppDialog";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import { nominaApi, type Catalogo, type Prestamo, type PrestamoInput } from "./nominaApi";
import { esCancelacion, estadoConAcumulado, fechaIso, formatoFecha, formatoMonto, mensajeError } from "./nominaLogic";
import { Aviso, Campo, EstadoCarga, Interruptor, Seccion, botonPrimario, botonSecundario, inputClass, tableClass } from "./NominaUi";
import { useCarga } from "./useCarga";
import { SelectorEmpleado } from "./SelectorEmpleado";

const hoy = () => fechaIso(new Date());
const inicioAnio = () => `${new Date().getFullYear()}-01-01`;

/** 526 Registro de préstamos (pa_nom_prestamos_empleados) + 576 consultas de préstamos. */
export default function PrestamosNomina() {
  const puedeConsultas = useAccess(576);
  const puedeRegistrar = useAccess(526);
  const puedeConsultar = puedeConsultas || puedeRegistrar;
  const puedeCrear = useAccess(526, "create");
  const puedeModificar = useAccess(526, "modify");
  const puedeImprimir = useAccess(551, "print");
  const [empleado, setEmpleado] = useState<number | null>(null);
  const [desde, setDesde] = useState("");
  const [hasta, setHasta] = useState("");
  const [incluirAnulados, setIncluirAnulados] = useState(false);
  const [soloConBalance, setSoloConBalance] = useState(false);
  const [edicion, setEdicion] = useState<{ numero: string | null; valores: PrestamoInput } | null>(null);
  const [tipos, setTipos] = useState<Catalogo[]>([]);

  const cargar = useCallback(
    (signal: AbortSignal) => nominaApi.prestamos({ codigoEmpleado: empleado ?? undefined, desde: desde || undefined, hasta: hasta || undefined, incluirAnulados, soloConBalance }, signal),
    [empleado, desde, hasta, incluirAnulados, soloConBalance],
  );
  const { datos, cargando, error, recargar } = useCarga(puedeConsultar ? cargar : null);

  useEffect(() => {
    const controller = new AbortController();
    nominaApi.catalogo("loan-types", controller.signal).then(setTipos).catch((problema: unknown) => { if (!esCancelacion(problema)) setTipos([]); });
    return () => controller.abort();
  }, []);

  const totales = (datos ?? []).filter((prestamo) => prestamo.nulo === 0).reduce((suma, prestamo) => ({ total: suma.total + prestamo.total, balance: suma.balance + prestamo.balance }), { total: 0, balance: 0 });
  const filtroImpresion = new URLSearchParams({ ...(empleado ? { codigoEmpleado: String(empleado) } : {}), ...(desde ? { desde } : {}), ...(hasta ? { hasta } : {}), incluirAnulados: String(incluirAnulados), soloConBalance: String(soloConBalance) }).toString();

  return (
    <div className="space-y-4">
      <Seccion
        titulo="Préstamos a empleados"
        descripcion="Al registrar o modificar un préstamo se actualiza la cuota y el balance del empleado (pa_nom_prestamos_empleados)."
        accion={
          <div className="flex flex-wrap gap-2">
            {puedeImprimir ? <Link className={botonSecundario} to={`/nomina/imprimir/prestamos?${filtroImpresion}`}><FiPrinter aria-hidden="true" /> Listado</Link> : null}
            {puedeCrear ? <button type="button" className={botonPrimario} onClick={() => setEdicion({ numero: null, valores: { fecha: hoy(), codigoEmpleado: 0, total: 0, cuota: 0, nota: "", tipo: 0 } })}><FiPlus aria-hidden="true" /> Nuevo préstamo</button> : null}
          </div>
        }
      >
        <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-5">
          <div className="sm:col-span-2"><SelectorEmpleado valor={empleado} incluirInactivos onChange={(codigo) => setEmpleado(codigo)} /></div>
          <Campo etiqueta="Desde"><input className={inputClass} type="date" value={desde} onChange={(event) => setDesde(event.target.value)} /></Campo>
          <Campo etiqueta="Hasta"><input className={inputClass} type="date" value={hasta} onChange={(event) => setHasta(event.target.value)} /></Campo>
          <div className="flex flex-col gap-2 sm:col-span-2 xl:col-span-1">
            <Interruptor etiqueta="Incluir anulados" valor={incluirAnulados} onChange={setIncluirAnulados} />
            <Interruptor etiqueta="Solo con balance" valor={soloConBalance} onChange={setSoloConBalance} />
          </div>
        </div>
        <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} mensajeVacio="No hay préstamos para estos filtros." />
        {datos?.length ? (
          <div className="overflow-x-auto">
            <table className={`${tableClass} min-w-[760px]`}>
              <thead><tr><th>Documento</th><th>Fecha</th><th>Empleado</th><th>Concepto</th><th className="text-right">Total</th><th className="text-right">Balance</th><th>Estado</th><th className="w-12"><span className="sr-only">Acciones</span></th></tr></thead>
              <tbody>
                {datos.map((prestamo: Prestamo) => (
                  <tr key={prestamo.numero} className={prestamo.nulo ? "opacity-60" : undefined}>
                    <td className="font-mono text-xs">{prestamo.numero}</td>
                    <td className="whitespace-nowrap">{formatoFecha(prestamo.fecha)}</td>
                    <td>{prestamo.codigoEmpleado} · {prestamo.nombreEmpleado}</td>
                    <td>{prestamo.nota}</td>
                    <td className="text-right tabular-nums">{formatoMonto(prestamo.total)}</td>
                    <td className="text-right tabular-nums">{formatoMonto(prestamo.balance)}</td>
                    <td>{prestamo.nulo ? "Nulo" : prestamo.balance > 0 ? "Pendiente" : "Saldado"}</td>
                    <td>{puedeModificar && !prestamo.nulo ? <button type="button" aria-label={`Editar préstamo ${prestamo.numero}`} className="inline-flex size-11 items-center justify-center rounded-xl hover:bg-muted"
                      onClick={() => setEdicion({ numero: prestamo.numero, valores: { fecha: prestamo.fecha.slice(0, 10), codigoEmpleado: prestamo.codigoEmpleado, total: prestamo.total, cuota: prestamo.cuotaEmpleado, nota: prestamo.nota, tipo: prestamo.tipo } })}><FiEdit2 aria-hidden="true" /></button> : null}</td>
                  </tr>
                ))}
              </tbody>
              <tfoot><tr className="font-semibold"><td colSpan={4}>Totales (activos)</td><td className="text-right tabular-nums">{formatoMonto(totales.total)}</td><td className="text-right tabular-nums">{formatoMonto(totales.balance)}</td><td colSpan={2} /></tr></tfoot>
            </table>
          </div>
        ) : null}
      </Seccion>

      {puedeConsultas ? <ConsultasPrestamos /> : null}

      {edicion ? <DialogoPrestamo edicion={edicion} tipos={tipos} onClose={() => setEdicion(null)} onSaved={() => { setEdicion(null); recargar(); }} /> : null}
    </div>
  );
}

function DialogoPrestamo({ edicion, tipos, onClose, onSaved }: { edicion: { numero: string | null; valores: PrestamoInput }; tipos: Catalogo[]; onClose: () => void; onSaved: () => void }) {
  const [valores, setValores] = useState(edicion.valores);
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (guardando) return;
    if (!valores.codigoEmpleado) return setError("Seleccione el empleado.");
    if (!(valores.total > 0)) return setError("El total debe ser mayor que cero.");
    if (valores.cuota < 0) return setError("La cuota no puede ser negativa.");
    setGuardando(true);
    setError(null);
    try {
      const respuesta = await nominaApi.guardarPrestamo(edicion.numero, { ...valores, nota: valores.nota.trim() });
      sileo.success({ title: "Préstamo guardado", description: `Documento ${respuesta.numero}` });
      onSaved();
    } catch (problema) {
      setError(mensajeError(problema, "No se pudo guardar el préstamo."));
    } finally {
      setGuardando(false);
    }
  };

  return (
    <AppDialog open title={edicion.numero ? `Modificar préstamo ${edicion.numero}` : "Nuevo préstamo"} onClose={() => !guardando && onClose()} closeDisabled={guardando} size="md">
      <form className="space-y-4" onSubmit={guardar}>
        <SelectorEmpleado valor={valores.codigoEmpleado || null} disabled={Boolean(edicion.numero)} onChange={(codigo) => setValores({ ...valores, codigoEmpleado: codigo ?? 0 })} />
        <div className="grid gap-3 sm:grid-cols-2">
          <Campo etiqueta="Fecha"><input className={inputClass} type="date" required value={valores.fecha} onChange={(event) => setValores({ ...valores, fecha: event.target.value })} /></Campo>
          <div className="space-y-1.5"><span className="text-sm font-medium">Tipo de préstamo</span>
            <SearchableSelect label="Tipo de préstamo" placeholder="Sin tipo" value={valores.tipo ? String(valores.tipo) : ""}
              options={tipos.filter((tipo) => tipo.nulo === 0 || tipo.codigo === valores.tipo).map((tipo) => ({ value: String(tipo.codigo), text: tipo.descripcion }))}
              onChange={(valor) => setValores({ ...valores, tipo: Number(valor) || 0 })} />
          </div>
          <Campo etiqueta="Total del préstamo"><input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01" value={valores.total} onChange={(event) => setValores({ ...valores, total: Number(event.target.value) || 0 })} /></Campo>
          <Campo etiqueta="Cuota por nómina" ayuda="Se guarda en la ficha del empleado y se descuenta en cada nómina."><input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01" value={valores.cuota} onChange={(event) => setValores({ ...valores, cuota: Number(event.target.value) || 0 })} /></Campo>
        </div>
        <Campo etiqueta="Concepto"><input className={inputClass} maxLength={70} value={valores.nota} onChange={(event) => setValores({ ...valores, nota: event.target.value })} /></Campo>
        {edicion.numero ? <Aviso>Al modificar se conserva lo ya cobrado: balance = total nuevo − cobrado.</Aviso> : null}
        {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
        <div className="flex justify-end gap-2">
          <button type="button" className={botonSecundario} disabled={guardando} onClick={onClose}>Cancelar</button>
          <button type="submit" className={botonPrimario} disabled={guardando}>{guardando ? "Guardando…" : "Guardar"}</button>
        </div>
      </form>
    </AppDialog>
  );
}

type Consulta = "balances" | "cobros" | "estado";

function ConsultasPrestamos() {
  const [consulta, setConsulta] = useState<Consulta>("balances");
  const [empleado, setEmpleado] = useState<number | null>(null);
  const [aLaFecha, setALaFecha] = useState(hoy());
  const [desde, setDesde] = useState(inicioAnio());
  const [hasta, setHasta] = useState(hoy());
  const puedeImprimir = useAccess(551, "print");

  const cargarBalances = useCallback((signal: AbortSignal) => nominaApi.balances({ aLaFecha, codigoEmpleado: empleado ?? undefined }, signal), [aLaFecha, empleado]);
  const cargarCobros = useCallback((signal: AbortSignal) => nominaApi.cobros({ codigoEmpleado: empleado ?? undefined, desde, hasta }, signal), [empleado, desde, hasta]);
  const cargarEstado = useCallback((signal: AbortSignal) => nominaApi.estadoPrestamos(empleado!, desde, hasta, signal), [empleado, desde, hasta]);
  const balances = useCarga(consulta === "balances" ? cargarBalances : null);
  const cobros = useCarga(consulta === "cobros" ? cargarCobros : null);
  const estado = useCarga(consulta === "estado" && empleado ? cargarEstado : null);
  const acumulado = estado.datos ? estadoConAcumulado(estado.datos.balanceAnterior, estado.datos.movimientos) : null;
  const opciones: { id: Consulta; texto: string }[] = [{ id: "balances", texto: "Balance a la fecha" }, { id: "cobros", texto: "Cobros" }, { id: "estado", texto: "Estado por empleado" }];
  const enlace = consulta === "balances" ? `balances?aLaFecha=${aLaFecha}${empleado ? `&codigoEmpleado=${empleado}` : ""}`
    : consulta === "cobros" ? `cobros?desde=${desde}&hasta=${hasta}${empleado ? `&codigoEmpleado=${empleado}` : ""}`
      : empleado ? `estado?codigoEmpleado=${empleado}&desde=${desde}&hasta=${hasta}` : null;

  return (
    <Seccion titulo="Consultas de préstamos" descripcion="576 · balance a la fecha (pa_nom_prestamo_balance_Fecha), cobros y estado de cuenta por empleado."
      accion={puedeImprimir && enlace ? <Link className={botonSecundario} to={`/nomina/imprimir/${enlace}`}><FiPrinter aria-hidden="true" /> Imprimir</Link> : null}>
      <div role="tablist" aria-label="Consultas de préstamos" className="inline-flex flex-wrap gap-1 rounded-xl border border-border p-1">
        {opciones.map((opcion) => (
          <button key={opcion.id} type="button" role="tab" aria-selected={consulta === opcion.id} onClick={() => setConsulta(opcion.id)}
            className={`min-h-10 rounded-lg px-3 text-sm font-semibold ${consulta === opcion.id ? "bg-primary text-primary-foreground" : "text-muted-foreground hover:bg-muted"}`}>{opcion.texto}</button>
        ))}
      </div>
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        <div className="sm:col-span-2"><SelectorEmpleado valor={empleado} incluirInactivos etiqueta={consulta === "estado" ? "Empleado (obligatorio)" : "Empleado (opcional)"} onChange={(codigo) => setEmpleado(codigo)} /></div>
        {consulta === "balances" ? <Campo etiqueta="A la fecha"><input className={inputClass} type="date" value={aLaFecha} onChange={(event) => setALaFecha(event.target.value)} /></Campo> : (
          <>
            <Campo etiqueta="Desde"><input className={inputClass} type="date" value={desde} onChange={(event) => setDesde(event.target.value)} /></Campo>
            <Campo etiqueta="Hasta"><input className={inputClass} type="date" value={hasta} onChange={(event) => setHasta(event.target.value)} /></Campo>
          </>
        )}
      </div>

      {consulta === "balances" ? (
        <>
          <EstadoCarga cargando={balances.cargando} error={balances.error} vacio={balances.datos?.length === 0} onReintentar={balances.recargar} mensajeVacio="Ningún empleado tiene balance pendiente a esa fecha." />
          {balances.datos?.length ? (
            <div className="overflow-x-auto"><table className={tableClass}><thead><tr><th>Código</th><th>Nombre</th><th className="text-right">Balance</th></tr></thead>
              <tbody>{balances.datos.map((fila) => <tr key={fila.codigoEmpleado}><td className="tabular-nums">{String(fila.codigoEmpleado).padStart(5, "0")}</td><td>{fila.nombreEmpleado}</td><td className="text-right tabular-nums">{formatoMonto(fila.balance)}</td></tr>)}</tbody>
              <tfoot><tr className="font-semibold"><td colSpan={2}>Total · {balances.datos.length} empleados</td><td className="text-right tabular-nums">{formatoMonto(balances.datos.reduce((suma, fila) => suma + fila.balance, 0))}</td></tr></tfoot></table></div>
          ) : null}
        </>
      ) : null}

      {consulta === "cobros" ? (
        <>
          <EstadoCarga cargando={cobros.cargando} error={cobros.error} vacio={cobros.datos?.length === 0} onReintentar={cobros.recargar} mensajeVacio="No hay cobros de préstamos en el período." />
          {cobros.datos?.length ? (
            <div className="overflow-x-auto"><table className={`${tableClass} min-w-[600px]`}><thead><tr><th>Cobro</th><th>Fecha</th><th>Empleado</th><th>Nómina</th><th className="text-right">Total</th><th>Estado</th></tr></thead>
              <tbody>{cobros.datos.map((cobro) => <tr key={cobro.numero} className={cobro.nulo ? "opacity-60" : undefined}><td className="tabular-nums">{cobro.numero}</td><td>{formatoFecha(cobro.fecha)}</td><td>{cobro.nombreEmpleado}</td><td>{cobro.referencia}</td><td className="text-right tabular-nums">{formatoMonto(cobro.total)}</td><td>{cobro.nulo ? "Nulo" : "Activo"}</td></tr>)}</tbody>
              <tfoot><tr className="font-semibold"><td colSpan={4}>Total cobros activos</td><td className="text-right tabular-nums">{formatoMonto(cobros.datos.filter((cobro) => !cobro.nulo).reduce((suma, cobro) => suma + cobro.total, 0))}</td><td /></tr></tfoot></table></div>
          ) : null}
        </>
      ) : null}

      {consulta === "estado" ? (
        empleado ? (
          <>
            <EstadoCarga cargando={estado.cargando} error={estado.error} onReintentar={estado.recargar} />
            {estado.datos && acumulado ? (
              <div className="space-y-2">
                <div className="overflow-x-auto"><table className={`${tableClass} min-w-[640px]`}><thead><tr><th>Fecha</th><th>Documento</th><th>Nómina</th><th>Tipo</th><th className="text-right">Débito</th><th className="text-right">Crédito</th><th className="text-right">Acumulado</th></tr></thead>
                  <tbody>
                    <tr><td colSpan={6}>Balance anterior</td><td className="text-right tabular-nums">{formatoMonto(estado.datos.balanceAnterior)}</td></tr>
                    {acumulado.filas.map((fila, indice) => <tr key={indice}><td>{formatoFecha(fila.fecha)}</td><td>{fila.documento}</td><td>{fila.nomina}</td><td>{fila.tipo}</td><td className="text-right tabular-nums">{formatoMonto(fila.debito)}</td><td className="text-right tabular-nums">{formatoMonto(fila.credito)}</td><td className="text-right tabular-nums">{formatoMonto(fila.balance)}</td></tr>)}
                  </tbody>
                  <tfoot><tr className="font-semibold"><td colSpan={4}>Totales</td><td className="text-right tabular-nums">{formatoMonto(acumulado.debitos)}</td><td className="text-right tabular-nums">{formatoMonto(acumulado.creditos)}</td><td className="text-right tabular-nums">{formatoMonto(acumulado.balance)}</td></tr></tfoot></table></div>
              </div>
            ) : null}
          </>
        ) : <p className="text-sm text-muted-foreground">Seleccione un empleado para ver su estado de préstamos.</p>
      ) : null}
    </Seccion>
  );
}
