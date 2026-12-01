import { useCallback, useEffect, useState, type FormEvent } from "react";
import { FiEdit2, FiPlus, FiSave, FiTrash2 } from "react-icons/fi";
import { sileo } from "sileo";
import { AppDialog } from "@/components/ui/AppDialog";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { useAccess } from "@/modules/security/useAccess";
import { nominaApi, type TipoIngresoDeduccion, type TipoIngresoDeduccionInput, type TramoIsr } from "./nominaApi";
import { TIPO_AFP, TIPO_ISR, TIPO_PRESTAMO, TIPO_SFS, formatoMonto, mensajeError } from "./nominaLogic";
import { Aviso, Campo, EstadoCarga, Interruptor, Seccion, botonPrimario, botonSecundario, inputClass, tableClass } from "./NominaUi";
import { useCarga } from "./useCarga";
import { SelectorEmpleado } from "./SelectorEmpleado";

const tipoVacio: TipoIngresoDeduccionInput = {
  descripcion: "", funcion: 1, porcentajeEmpleado: 0, porcentajeCompania: 0, tope: 0, cuentaContable: "",
  representante: "", telefonoRepresentante: "", celularRepresentante: "", cotizableIsr: 1, aplicaDeduccion: 0, nulo: 0,
};

/** 505 Ingresos / deducciones: tipos (nomdbftipodebcre) y fijos por empleado (nomdbfdebcrefijos). */
export default function TiposNomina() {
  const puedeCrear = useAccess(505, "create");
  const puedeModificar = useAccess(505, "modify");
  const cargar = useCallback((signal: AbortSignal) => nominaApi.tipos(signal), []);
  const { datos, cargando, error, recargar } = useCarga(cargar);
  const [edicion, setEdicion] = useState<{ codigo: number | null; valores: TipoIngresoDeduccionInput } | null>(null);
  const [guardando, setGuardando] = useState(false);
  const [errorForm, setErrorForm] = useState<string | null>(null);

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (!edicion || guardando) return;
    if (!edicion.valores.descripcion.trim()) return setErrorForm("Escriba la descripción.");
    setGuardando(true);
    setErrorForm(null);
    try {
      await nominaApi.guardarTipo(edicion.codigo, { ...edicion.valores, descripcion: edicion.valores.descripcion.trim() });
      sileo.success({ title: "Tipo guardado" });
      setEdicion(null);
      recargar();
    } catch (problema) {
      setErrorForm(mensajeError(problema, "No se pudo guardar el tipo."));
    } finally {
      setGuardando(false);
    }
  };

  const numero = (clave: "porcentajeEmpleado" | "porcentajeCompania" | "tope", etiqueta: string) =>
    edicion ? (
      <Campo etiqueta={etiqueta}>
        <input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01" value={edicion.valores[clave]}
          onChange={(event) => setEdicion({ ...edicion, valores: { ...edicion.valores, [clave]: Number(event.target.value) || 0 } })} />
      </Campo>
    ) : null;
  const texto = (clave: "cuentaContable" | "representante" | "telefonoRepresentante" | "celularRepresentante", etiqueta: string, max: number) =>
    edicion ? (
      <Campo etiqueta={etiqueta}>
        <input className={inputClass} maxLength={max} value={edicion.valores[clave]}
          onChange={(event) => setEdicion({ ...edicion, valores: { ...edicion.valores, [clave]: event.target.value } })} />
      </Campo>
    ) : null;
  const sistema = (edicion?.codigo ?? 99) <= TIPO_ISR;

  return (
    <div className="space-y-4">
      <Seccion
        titulo="Tipos de ingresos y deducciones"
        descripcion="Los tipos 1–5 (sueldo, préstamos, AFP, SFS, ISR) los usa el cálculo de nómina. AFP/SFS usan el % del empleado; la cuenta contable alimenta el asiento del cierre."
        accion={puedeCrear ? <button type="button" className={botonPrimario} onClick={() => { setErrorForm(null); setEdicion({ codigo: null, valores: { ...tipoVacio } }); }}><FiPlus aria-hidden="true" /> Nuevo tipo</button> : null}
      >
        <EstadoCarga cargando={cargando} error={error} vacio={datos?.length === 0} onReintentar={recargar} />
        {datos?.length ? (
          <div className="overflow-x-auto">
            <table className={`${tableClass} min-w-[720px]`}>
              <thead><tr><th>Código</th><th>Descripción</th><th>Función</th><th className="text-right">% Empleado</th><th className="text-right">% Compañía</th><th className="text-right">Tope</th><th>Cuenta</th><th>Estado</th><th className="w-12"><span className="sr-only">Acciones</span></th></tr></thead>
              <tbody>
                {datos.map((tipo: TipoIngresoDeduccion) => (
                  <tr key={tipo.codigo}>
                    <td className="tabular-nums">{tipo.codigo}</td>
                    <td>{tipo.descripcion}</td>
                    <td>{tipo.funcion === 1 ? "Ingreso" : "Deducción"}</td>
                    <td className="text-right tabular-nums">{formatoMonto(tipo.porcentajeEmpleado)}</td>
                    <td className="text-right tabular-nums">{formatoMonto(tipo.porcentajeCompania)}</td>
                    <td className="text-right tabular-nums">{formatoMonto(tipo.tope)}</td>
                    <td className="font-mono text-xs">{tipo.cuentaContable || "—"}</td>
                    <td>{tipo.nulo ? "Nulo" : "Activo"}</td>
                    <td>{puedeModificar ? <button type="button" aria-label={`Editar ${tipo.descripcion}`} className="inline-flex size-11 items-center justify-center rounded-xl hover:bg-muted" onClick={() => { setErrorForm(null); const { codigo, ...valores } = tipo; setEdicion({ codigo, valores }); }}><FiEdit2 aria-hidden="true" /></button> : null}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : null}
      </Seccion>

      {datos ? <FijosEmpleado tipos={datos} /> : null}

      <AppDialog open={edicion !== null} title={edicion?.codigo ? `Editar tipo ${edicion.codigo}` : "Nuevo tipo de ingreso/deducción"} onClose={() => !guardando && setEdicion(null)} closeDisabled={guardando} size="lg">
        {edicion ? (
          <form className="space-y-4" onSubmit={guardar}>
            <div className="grid gap-3 sm:grid-cols-2">
              <Campo etiqueta="Descripción"><input className={inputClass} maxLength={40} autoFocus value={edicion.valores.descripcion} onChange={(event) => setEdicion({ ...edicion, valores: { ...edicion.valores, descripcion: event.target.value } })} /></Campo>
              <div className="space-y-1.5"><span className="text-sm font-medium">Función</span>
                <SearchableSelect label="Función" placeholder="Seleccionar" disabled={sistema} value={String(edicion.valores.funcion)}
                  options={[{ value: "1", text: "Ingreso" }, { value: "2", text: "Deducción" }]}
                  onChange={(valor) => setEdicion({ ...edicion, valores: { ...edicion.valores, funcion: Number(valor) || 1 } })} />
              </div>
              {numero("porcentajeEmpleado", "% aporte empleado")}
              {numero("porcentajeCompania", "% aporte compañía")}
              {numero("tope", "Tope de cotización (0 = sin tope)")}
              {texto("cuentaContable", "Cuenta contable", 25)}
              {texto("representante", "Representante", 70)}
              {texto("telefonoRepresentante", "Teléfono representante", 50)}
              {texto("celularRepresentante", "Celular representante", 50)}
            </div>
            <div className="grid gap-2 sm:grid-cols-3">
              <Interruptor etiqueta="Cotizable ISR" valor={edicion.valores.cotizableIsr === 1} onChange={(valor) => setEdicion({ ...edicion, valores: { ...edicion.valores, cotizableIsr: valor ? 1 : 0 } })} />
              <Interruptor etiqueta="Aplica deducción" valor={edicion.valores.aplicaDeduccion === 1} onChange={(valor) => setEdicion({ ...edicion, valores: { ...edicion.valores, aplicaDeduccion: valor ? 1 : 0 } })} />
              {edicion.codigo ? <Interruptor etiqueta="Anulado" disabled={sistema} valor={edicion.valores.nulo === 1} onChange={(valor) => setEdicion({ ...edicion, valores: { ...edicion.valores, nulo: valor ? 1 : 0 } })} /> : null}
            </div>
            {sistema ? <Aviso>Tipo del sistema: no se puede cambiar su función ni anularlo.</Aviso> : null}
            {errorForm ? <p role="alert" className="text-sm text-destructive">{errorForm}</p> : null}
            <div className="flex justify-end gap-2">
              <button type="button" className={botonSecundario} disabled={guardando} onClick={() => setEdicion(null)}>Cancelar</button>
              <button type="submit" className={botonPrimario} disabled={guardando}>{guardando ? "Guardando…" : "Guardar"}</button>
            </div>
          </form>
        ) : null}
      </AppDialog>
    </div>
  );
}

function FijosEmpleado({ tipos }: { tipos: TipoIngresoDeduccion[] }) {
  const puedeModificar = useAccess(505, "modify");
  const [empleado, setEmpleado] = useState<number | null>(null);
  const [lineas, setLineas] = useState<{ codigoTipo: number; valor: number }[]>([]);
  const [cargando, setCargando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [guardando, setGuardando] = useState(false);
  const editables = tipos.filter((tipo) => tipo.nulo === 0 && ![TIPO_AFP, TIPO_SFS, TIPO_PRESTAMO].includes(tipo.codigo));

  useEffect(() => {
    if (!empleado) {
      setLineas([]);
      return;
    }
    const controller = new AbortController();
    setCargando(true);
    setError(null);
    nominaApi
      .fijos(empleado, controller.signal)
      .then((fijos) => setLineas(fijos.map((fijo) => ({ codigoTipo: fijo.codigoTipo, valor: fijo.valor }))))
      .catch((problema: unknown) => { if (!controller.signal.aborted) setError(mensajeError(problema, "No se pudieron cargar los fijos.")); })
      .finally(() => { if (!controller.signal.aborted) setCargando(false); });
    return () => controller.abort();
  }, [empleado]);

  const guardar = async () => {
    if (!empleado || guardando) return;
    setGuardando(true);
    setError(null);
    try {
      const guardados = await nominaApi.guardarFijos(empleado, lineas.filter((linea) => linea.codigoTipo > 0));
      setLineas(guardados.map((fijo) => ({ codigoTipo: fijo.codigoTipo, valor: fijo.valor })));
      sileo.success({ title: "Fijos guardados", description: "Se aplicarán en las próximas nóminas del empleado." });
    } catch (problema) {
      setError(mensajeError(problema, "No se pudieron guardar los fijos."));
    } finally {
      setGuardando(false);
    }
  };

  return (
    <Seccion titulo="Ingresos y deducciones fijos por empleado" descripcion="Se suman en cada nómina del empleado (nomdbfdebcrefijos). AFP, SFS y préstamos se calculan solos.">
      <div className="max-w-xl"><SelectorEmpleado valor={empleado} onChange={(codigo) => setEmpleado(codigo)} /></div>
      {empleado ? (
        <>
          <EstadoCarga cargando={cargando} error={error} />
          {!cargando ? (
            <div className="space-y-2">
              {lineas.map((linea, indice) => (
                <div key={indice} className="grid grid-cols-[1fr_8rem_auto] items-end gap-2">
                  <div className="min-w-0 space-y-1.5"><span className="text-sm font-medium">Tipo</span>
                    <SearchableSelect label={`Tipo de la línea ${indice + 1}`} placeholder="Seleccionar tipo" disabled={!puedeModificar} value={linea.codigoTipo ? String(linea.codigoTipo) : ""}
                      options={editables.map((tipo) => ({ value: String(tipo.codigo), text: `${tipo.codigo} · ${tipo.descripcion} (${tipo.funcion === 1 ? "+" : "−"})` }))}
                      onChange={(valor) => setLineas(lineas.map((actual, i) => (i === indice ? { ...actual, codigoTipo: Number(valor) || 0 } : actual)))} />
                  </div>
                  <Campo etiqueta="Valor"><input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01" disabled={!puedeModificar} value={linea.valor}
                    onChange={(event) => setLineas(lineas.map((actual, i) => (i === indice ? { ...actual, valor: Number(event.target.value) || 0 } : actual)))} /></Campo>
                  {puedeModificar ? <button type="button" aria-label="Quitar línea" className="inline-flex size-11 items-center justify-center rounded-xl hover:bg-muted" onClick={() => setLineas(lineas.filter((_, i) => i !== indice))}><FiTrash2 aria-hidden="true" /></button> : <span />}
                </div>
              ))}
              {lineas.length === 0 ? <p className="text-sm text-muted-foreground">El empleado no tiene ingresos ni deducciones fijos.</p> : null}
              {puedeModificar ? (
                <div className="flex flex-wrap gap-2">
                  <button type="button" className={botonSecundario} onClick={() => setLineas([...lineas, { codigoTipo: 0, valor: 0 }])}><FiPlus aria-hidden="true" /> Agregar línea</button>
                  <button type="button" className={botonPrimario} disabled={guardando} onClick={() => void guardar()}><FiSave aria-hidden="true" /> {guardando ? "Guardando…" : "Guardar fijos"}</button>
                </div>
              ) : null}
            </div>
          ) : null}
        </>
      ) : null}
    </Seccion>
  );
}

/** 529 Tabla de retención ISR: solo mantenimiento (el ISR no se calcula automáticamente). */
export function IsrNomina() {
  const puedeModificar = useAccess(529, "modify");
  const cargar = useCallback((signal: AbortSignal) => nominaApi.isr(signal), []);
  const { datos, cargando, error, recargar } = useCarga(cargar);
  const [tramos, setTramos] = useState<TramoIsr[] | null>(null);
  const [guardando, setGuardando] = useState(false);
  const [errorForm, setErrorForm] = useState<string | null>(null);
  const filas = tramos ?? datos ?? [];

  const cambiar = (indice: number, clave: "desde" | "hasta" | "tasa", valor: number) =>
    setTramos(filas.map((tramo, i) => (i === indice ? { ...tramo, [clave]: valor } : tramo)));

  const guardar = async () => {
    if (guardando) return;
    setGuardando(true);
    setErrorForm(null);
    try {
      setTramos(await nominaApi.guardarIsr(filas));
      sileo.success({ title: "Tabla de retención guardada" });
    } catch (problema) {
      setErrorForm(mensajeError(problema, "No se pudo guardar la tabla."));
    } finally {
      setGuardando(false);
    }
  };

  return (
    <Seccion titulo="Tabla de retención ISR" descripcion="nomdbfisr. Como en el sistema legacy, el ISR no se calcula automáticamente: se digita por empleado al crear la nómina.">
      <EstadoCarga cargando={cargando} error={error} onReintentar={recargar} />
      {!cargando && !error ? (
        <div className="space-y-3">
          {filas.length === 0 ? <p className="text-sm text-muted-foreground">La tabla está vacía.</p> : null}
          {filas.map((tramo, indice) => (
            <div key={indice} className="grid grid-cols-2 items-end gap-2 sm:grid-cols-[1fr_1fr_8rem_auto]">
              <Campo etiqueta="Desde"><input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01" disabled={!puedeModificar} value={tramo.desde} onChange={(event) => cambiar(indice, "desde", Number(event.target.value) || 0)} /></Campo>
              <Campo etiqueta="Hasta"><input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01" disabled={!puedeModificar} value={tramo.hasta} onChange={(event) => cambiar(indice, "hasta", Number(event.target.value) || 0)} /></Campo>
              <Campo etiqueta="Tasa %"><input className={inputClass} type="number" inputMode="decimal" min={0} max={100} step="0.01" disabled={!puedeModificar} value={tramo.tasa} onChange={(event) => cambiar(indice, "tasa", Number(event.target.value) || 0)} /></Campo>
              {puedeModificar ? <button type="button" aria-label="Quitar tramo" className="inline-flex size-11 items-center justify-center rounded-xl hover:bg-muted" onClick={() => setTramos(filas.filter((_, i) => i !== indice))}><FiTrash2 aria-hidden="true" /></button> : null}
            </div>
          ))}
          {errorForm ? <p role="alert" className="text-sm text-destructive">{errorForm}</p> : null}
          {puedeModificar ? (
            <div className="flex flex-wrap gap-2">
              <button type="button" className={botonSecundario} onClick={() => setTramos([...filas, { registro: 0, desde: filas.length ? filas[filas.length - 1].hasta + 0.01 : 0, hasta: 0, tasa: 0 }])}><FiPlus aria-hidden="true" /> Agregar tramo</button>
              <button type="button" className={botonPrimario} disabled={guardando || tramos === null} onClick={() => void guardar()}><FiSave aria-hidden="true" /> {guardando ? "Guardando…" : "Guardar tabla"}</button>
            </div>
          ) : null}
        </div>
      ) : null}
    </Seccion>
  );
}
