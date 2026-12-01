import { useMemo, useState, type ReactNode } from "react";
import { FiCheckSquare, FiRepeat, FiSave, FiSend } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { Access } from "@/modules/security/PermissionAccess";
import {
  cancelarSolicitudCheque,
  crearCheque,
  crearConciliacion,
  crearMovimientoBancario,
  crearSolicitudCheque,
  modificarMovimientoBancario,
  obtenerFacturasPendientes,
  prepararConciliacion,
  type AsientoContable,
  type ConciliacionPreparada,
  type CxpContexto,
  type DocumentoGuardado,
  type FacturaPendiente,
  type MovimientoBancarioInput,
} from "../cxpBancosApi";
import { balanceConciliado, dinero, errorAsiento, fechaCorta, hoyIso, redondear } from "../cxpBancosRules";
import { AsientoEditor, Aviso, CancelarDialog, Campo, SuplidorSelect, mensajeError, opciones, useCxpContexto } from "./Comunes";

const movimientoVacio = (): MovimientoBancarioInput => ({
  fecha: hoyIso(), cuenta: 0, tipo: 0, monto: 0, descripcion: "", nota1: "", nota2: "", nota3: "", ncf: "", ncfModificado: "",
  suplidor: 0, sucursal: 1, tasa: 1, retencionIsr: 0, retencionItbis: 0, capital: 0, interes: 0, comision: 0, chequeEndosado: false,
  numeroSolicitud: "", conceptosCheque: [], asiento: null,
});

const opcionesCuentas = (contexto: CxpContexto) =>
  contexto.cuentasBanco.map((c) => ({ value: String(c.codigo), text: `${c.numero} · ${c.banco}` }));

export interface MovimientoEditable {
  numreg: number;
  fecreg: Date | string;
  codcue: number;
  codtip: number;
  totdeb: number;
  totcre: number;
  desreg?: string | null;
  notre1?: string | null;
  notre2?: string | null;
  notre3?: string | null;
  ncfreg?: string | null;
}

function FormularioMovimiento({
  contexto,
  form,
  setForm,
  cheque,
}: {
  contexto: CxpContexto;
  form: MovimientoBancarioInput;
  setForm: (cambio: (actual: MovimientoBancarioInput) => MovimientoBancarioInput) => void;
  cheque: boolean;
}) {
  const tipos = contexto.tiposMovimiento.filter((t) => (cheque ? t.codigo === 1 : t.codigo !== 1));
  const tipo = contexto.tiposMovimiento.find((t) => t.codigo === form.tipo);
  const cambiar = <K extends keyof MovimientoBancarioInput>(clave: K, valor: MovimientoBancarioInput[K]) => setForm((a) => ({ ...a, [clave]: valor }));
  return (
    <div className="form-grid">
      <div className="span-2">
        <SearchableSelect label="Cuenta bancaria" value={form.cuenta ? String(form.cuenta) : ""} placeholder="Seleccione la cuenta"
          options={opcionesCuentas(contexto)} onChange={(v) => cambiar("cuenta", Number(v) || 0)} />
      </div>
      {!cheque && (
        <div className="span-2">
          <SearchableSelect label="Tipo de movimiento" value={form.tipo ? String(form.tipo) : ""} placeholder="Seleccione el tipo"
            options={tipos.map((t) => ({ value: String(t.codigo), text: `${t.abreviatura} · ${t.descripcion} (${t.funcion === 1 ? "entrada" : "salida"})` }))}
            onChange={(v) => cambiar("tipo", Number(v) || 0)} />
        </div>
      )}
      <Campo label="Fecha"><input type="date" value={form.fecha} onChange={(e) => cambiar("fecha", e.target.value)} /></Campo>
      <Campo label={cheque ? "Monto del cheque" : `Monto${tipo ? (tipo.funcion === 1 ? " (débito)" : " (crédito)") : ""}`}>
        <input type="number" min="0" step="0.01" inputMode="decimal" value={form.monto || ""} onChange={(e) => cambiar("monto", Number(e.target.value) || 0)} />
      </Campo>
      <Campo label={cheque ? "A la orden de" : "Descripción"} className="span-2">
        <input maxLength={150} value={form.descripcion} onChange={(e) => cambiar("descripcion", e.target.value)} />
      </Campo>
      <Campo label="Nota / concepto" className="span-full"><input maxLength={500} value={form.nota1} onChange={(e) => cambiar("nota1", e.target.value)} /></Campo>
      {!cheque && (
        <>
          <Campo label="NCF"><input maxLength={19} value={form.ncf} onChange={(e) => cambiar("ncf", e.target.value.toUpperCase())} /></Campo>
          <Campo label="NCF modificado"><input maxLength={19} value={form.ncfModificado} onChange={(e) => cambiar("ncfModificado", e.target.value.toUpperCase())} /></Campo>
          {tipo?.codigo === 10 && (
            <>
              <Campo label="Capital"><input type="number" min="0" step="0.01" value={form.capital || ""} onChange={(e) => cambiar("capital", Number(e.target.value) || 0)} /></Campo>
              <Campo label="Interés"><input type="number" min="0" step="0.01" value={form.interes || ""} onChange={(e) => cambiar("interes", Number(e.target.value) || 0)} /></Campo>
            </>
          )}
        </>
      )}
      {cheque && (
        <>
          <Campo label="Conceptos impresos en el cheque (hasta 3 líneas)" className="span-full">
            <textarea rows={3} value={form.conceptosCheque.join("\n")}
              onChange={(e) => cambiar("conceptosCheque", e.target.value.split("\n").slice(0, 3))} />
          </Campo>
          <Campo label="No. solicitud (opcional)"><input maxLength={10} value={form.numeroSolicitud} onChange={(e) => cambiar("numeroSolicitud", e.target.value.toUpperCase())} /></Campo>
          <label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" checked={form.chequeEndosado} onChange={(e) => cambiar("chequeEndosado", e.target.checked)} />Cheque endosado</label>
        </>
      )}
      <div>
        <SearchableSelect label="Sucursal" value={String(form.sucursal)} placeholder="Sucursal" options={opciones(contexto.sucursales)}
          onChange={(v) => cambiar("sucursal", Number(v) || 1)} />
      </div>
    </div>
  );
}

/** Proceso 425: crear o modificar un movimiento bancario (pa_ban_registros). */
export function MovimientoBancarioDialog({
  movimiento,
  onClose,
  onSaved,
}: {
  movimiento: MovimientoEditable | null;
  onClose: () => void;
  onSaved: (documento: DocumentoGuardado) => void;
}) {
  const { contexto, error: errorContexto } = useCxpContexto();
  const [form, setFormState] = useState<MovimientoBancarioInput>(() => movimiento ? {
    ...movimientoVacio(),
    fecha: (movimiento.fecreg instanceof Date ? movimiento.fecreg.toISOString() : movimiento.fecreg).slice(0, 10),
    cuenta: movimiento.codcue, tipo: movimiento.codtip, monto: movimiento.totdeb || movimiento.totcre,
    descripcion: (movimiento.desreg ?? "").trim(), nota1: (movimiento.notre1 ?? "").trim(), nota2: (movimiento.notre2 ?? "").trim(),
    nota3: (movimiento.notre3 ?? "").trim(), ncf: (movimiento.ncfreg ?? "").trim(),
  } : movimientoVacio());
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const cheque = movimiento?.codtip === 1;
  const guardar = async () => {
    if (form.cuenta <= 0 || form.tipo <= 0 || form.monto <= 0 || !form.descripcion.trim()) {
      setError("Cuenta, tipo, monto y descripción son obligatorios.");
      return;
    }
    const problema = errorAsiento(form.asiento, form.monto);
    if (problema) return setError(problema);
    setEnviando(true);
    setError(null);
    try {
      const documento = movimiento ? await modificarMovimientoBancario(movimiento.numreg, form) : await crearMovimientoBancario(form);
      onSaved(documento);
      onClose();
    } catch (causa) {
      setError(mensajeError(causa, "No se pudo guardar el movimiento."));
    } finally {
      setEnviando(false);
    }
  };
  return (
    <AppDialog open size="lg" icon={<FiRepeat />} title={movimiento ? `Modificar movimiento ${movimiento.numreg}` : "Nuevo movimiento bancario"}
      description="Se registra con el procedimiento legacy pa_ban_registros." onClose={onClose} closeDisabled={enviando}
      footer={<>
        <button type="button" className="btn btn-secondary" onClick={onClose} disabled={enviando}>Cancelar</button>
        <button type="button" className="btn btn-primary" onClick={() => void guardar()} disabled={enviando || !contexto}><FiSave aria-hidden="true" />{enviando ? "Guardando…" : "Guardar"}</button>
      </>}>
      {errorContexto ? <Aviso>{errorContexto}</Aviso> : !contexto ? <p role="status" className="py-8 text-center text-sm text-muted-foreground">Cargando…</p> : (
        <div className="grid gap-4">
          <FormularioMovimiento contexto={contexto} form={form} setForm={setFormState} cheque={cheque} />
          <AsientoEditor value={form.asiento} onChange={(asiento) => setFormState((a) => ({ ...a, asiento }))} importe={form.monto} tiposEntrada={contexto.tiposEntrada} />
          {error && <Aviso>{error}</Aviso>}
        </div>
      )}
    </AppDialog>
  );
}

function Seccion({ titulo, descripcion, children }: { titulo: string; descripcion: string; children: ReactNode }) {
  return (
    <section className="space-y-4 rounded-2xl border border-border bg-card p-4 shadow-sm sm:p-5">
      <header>
        {/* Cada proceso de Bancos tiene una sola Seccion: su título es el h1 de la página (QA-UI-025). */}
        <h1 className="text-lg font-semibold">{titulo}</h1>
        <p className="text-sm text-muted-foreground">{descripcion}</p>
      </header>
      {children}
    </section>
  );
}

/** Proceso 427: emisión de cheques (pa_ban_registros tipo 1 + bandbfchequesConceptos). */
export function ChequesProceso() {
  const { contexto, error: errorContexto } = useCxpContexto();
  const [form, setForm] = useState<MovimientoBancarioInput>(() => ({ ...movimientoVacio(), tipo: 1 }));
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [ok, setOk] = useState<string | null>(null);
  const cuenta = contexto?.cuentasBanco.find((c) => c.codigo === form.cuenta);
  const emitir = async () => {
    if (form.cuenta <= 0 || form.monto <= 0 || !form.descripcion.trim()) return setError("Cuenta, beneficiario y monto son obligatorios.");
    const problema = errorAsiento(form.asiento, form.monto);
    if (problema) return setError(problema);
    setEnviando(true);
    setError(null);
    setOk(null);
    try {
      const documento = await crearCheque({ ...form, tipo: 1 });
      setOk(`Movimiento ${documento.numero} registrado. ${documento.advertencia ?? ""}`.trim());
      setForm({ ...movimientoVacio(), tipo: 1, cuenta: form.cuenta });
    } catch (causa) {
      setError(mensajeError(causa, "No se pudo emitir el cheque."));
    } finally {
      setEnviando(false);
    }
  };
  return (
    <Seccion titulo="Emisión de cheques" descripcion="El número de cheque lo asigna el procedimiento desde el último cheque de la cuenta.">
      {errorContexto ? <Aviso>{errorContexto}</Aviso> : !contexto ? <p role="status" className="text-sm text-muted-foreground">Cargando…</p> : (
        <>
          <FormularioMovimiento contexto={contexto} form={form} setForm={setForm} cheque />
          {cuenta && <p className="text-sm text-muted-foreground">Próximo cheque estimado: {cuenta.ultimoCheque + 1}</p>}
          <AsientoEditor value={form.asiento} onChange={(asiento) => setForm((a) => ({ ...a, asiento }))} importe={form.monto} tiposEntrada={contexto.tiposEntrada}
            sugerencia={cuenta ? () => ({ tipoEntrada: "CK", lineas: [{ cuenta: "", debito: form.monto, credito: 0 }, { cuenta: cuenta.cuentaContable, debito: 0, credito: form.monto }] }) : undefined} />
          {error && <Aviso>{error}</Aviso>}
          {ok && <Aviso tono="ok">{ok}</Aviso>}
          <Access code={427} capability="create">
            <button type="button" className="btn btn-primary" onClick={() => void emitir()} disabled={enviando}><FiCheckSquare aria-hidden="true" />{enviando ? "Emitiendo…" : "Emitir cheque"}</button>
          </Access>
        </>
      )}
    </Seccion>
  );
}

/** Proceso 426: solicitud de cheques de facturas CxP (tipsol 1) o de egresos (tipsol 2). */
export function SolicitudesProceso() {
  const { contexto, error: errorContexto } = useCxpContexto();
  const [suplidor, setSuplidor] = useState(0);
  const [nombre, setNombre] = useState("");
  const [facturas, setFacturas] = useState<FacturaPendiente[]>([]);
  const [montos, setMontos] = useState<Record<string, number>>({});
  const [cuenta, setCuenta] = useState(0);
  const [beneficiario, setBeneficiario] = useState("");
  const [concepto, setConcepto] = useState("");
  const [total, setTotal] = useState(0);
  const [fecha, setFecha] = useState(hoyIso());
  const [asiento, setAsiento] = useState<AsientoContable | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [ok, setOk] = useState<string | null>(null);
  const [anular, setAnular] = useState("");
  const [cancelando, setCancelando] = useState<string | null>(null);

  const seleccionadas = facturas.filter((f) => (montos[f.registro] ?? 0) > 0);
  const totalSolicitud = seleccionadas.length > 0 ? redondear(seleccionadas.reduce((s, f) => s + (montos[f.registro] ?? 0), 0)) : total;

  const cargarSuplidor = async (codigo: number, nombreSuplidor: string) => {
    setSuplidor(codigo);
    setNombre(nombreSuplidor);
    setBeneficiario(nombreSuplidor);
    setMontos({});
    setFacturas(codigo > 0 ? await obtenerFacturasPendientes(codigo).catch(() => []) : []);
  };

  const guardar = async () => {
    if (cuenta <= 0 || !beneficiario.trim() || !concepto.trim() || totalSolicitud <= 0) return setError("Cuenta, beneficiario, concepto y total son obligatorios.");
    const problema = errorAsiento(asiento, totalSolicitud);
    if (problema) return setError(problema);
    setEnviando(true);
    setError(null);
    setOk(null);
    try {
      const documento = await crearSolicitudCheque({
        fecha, suplidor, beneficiario, concepto, cuenta, sucursal: 1, total: totalSolicitud, retencionIsr: 0, retencionItbis: 0,
        facturas: seleccionadas.map((f) => ({ registro: f.registro, referencia: f.referencia, monto: montos[f.registro], descuento: 0, retencionIsr: 0, retencionItbis: 0 })),
        asiento,
      });
      setOk(`Solicitud ${documento.numero} registrada.`);
      setMontos({});
      setTotal(0);
      setConcepto("");
    } catch (causa) {
      setError(mensajeError(causa, "No se pudo registrar la solicitud."));
    } finally {
      setEnviando(false);
    }
  };

  return (
    <Seccion titulo="Solicitud de cheques" descripcion="Con facturas del suplidor usa pa_ban_solicitud_cheques_cxp; sin facturas, pa_ban_solicitud_cheques_egresos.">
      {cancelando && (
        <CancelarDialog titulo="Cancelar solicitud de cheque" documento={cancelando} onClose={() => setCancelando(null)}
          onConfirm={async (motivo) => { await cancelarSolicitudCheque(cancelando, { motivo }); setOk(`Solicitud ${cancelando} cancelada.`); }} />
      )}
      {errorContexto ? <Aviso>{errorContexto}</Aviso> : !contexto ? <p role="status" className="text-sm text-muted-foreground">Cargando…</p> : (
        <>
          <div className="form-grid">
            <div className="span-2"><SuplidorSelect value={suplidor} nombre={nombre} onChange={(c, n) => void cargarSuplidor(c, n)} /></div>
            <div className="span-2">
              <SearchableSelect label="Cuenta bancaria" value={cuenta ? String(cuenta) : ""} placeholder="Seleccione la cuenta" options={opcionesCuentas(contexto)} onChange={(v) => setCuenta(Number(v) || 0)} />
            </div>
            <Campo label="Fecha"><input type="date" value={fecha} onChange={(e) => setFecha(e.target.value)} /></Campo>
            <Campo label="Beneficiario" className="span-2"><input maxLength={100} value={beneficiario} onChange={(e) => setBeneficiario(e.target.value)} /></Campo>
            <Campo label="Concepto" className="span-full"><input maxLength={300} value={concepto} onChange={(e) => setConcepto(e.target.value)} /></Campo>
            {facturas.length === 0 && (
              <Campo label="Total (solicitud de egreso)"><input type="number" min="0" step="0.01" value={total || ""} onChange={(e) => setTotal(Number(e.target.value) || 0)} /></Campo>
            )}
          </div>
          {facturas.length > 0 && (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[36rem] text-sm">
                <thead><tr className="text-left text-xs text-muted-foreground"><th className="p-2">Registro</th><th className="p-2">Fecha</th><th className="p-2">Referencia</th><th className="p-2 text-right">Balance</th><th className="p-2 text-right">Solicitar</th></tr></thead>
                <tbody>
                  {facturas.map((f) => (
                    <tr key={f.registro} className="border-t border-border">
                      <td className="p-2 font-mono text-xs">{f.registro}</td><td className="p-2">{fechaCorta(f.fecha)}</td><td className="p-2">{f.referencia}</td>
                      <td className="p-2 text-right tabular-nums">{dinero.format(f.balance)}</td>
                      <td className="p-2"><input aria-label={`Monto a solicitar ${f.registro}`} type="number" min="0" max={f.balance} step="0.01" className="w-full text-right"
                        value={montos[f.registro] || ""} onChange={(e) => setMontos((m) => ({ ...m, [f.registro]: Math.min(Number(e.target.value) || 0, f.balance) }))} /></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          <p className="text-sm font-semibold">Total de la solicitud: {dinero.format(totalSolicitud)}</p>
          <AsientoEditor value={asiento} onChange={setAsiento} importe={totalSolicitud} tiposEntrada={contexto.tiposEntrada} />
          {error && <Aviso>{error}</Aviso>}
          {ok && <Aviso tono="ok">{ok}</Aviso>}
          <div className="flex flex-wrap items-end gap-3">
            <Access code={426} capability="create">
              <button type="button" className="btn btn-primary" onClick={() => void guardar()} disabled={enviando}><FiSend aria-hidden="true" />{enviando ? "Guardando…" : "Registrar solicitud"}</button>
            </Access>
            <Access code={426} capability="cancel">
              <Campo label="Cancelar solicitud No."><input maxLength={10} value={anular} onChange={(e) => setAnular(e.target.value.toUpperCase())} /></Campo>
              <button type="button" className="btn btn-danger" disabled={!anular.trim()} onClick={() => setCancelando(anular.trim())}>Cancelar solicitud</button>
            </Access>
          </div>
        </>
      )}
    </Seccion>
  );
}

/** Proceso 428: conciliación bancaria (pa_ban_conciliacion). */
export function ConciliacionProceso() {
  const { contexto, error: errorContexto } = useCxpContexto();
  const [cuenta, setCuenta] = useState(0);
  const [fecha, setFecha] = useState(hoyIso());
  const [balanceBanco, setBalanceBanco] = useState(0);
  const [datos, setDatos] = useState<ConciliacionPreparada | null>(null);
  const [marcados, setMarcados] = useState<Set<number>>(new Set());
  const [cargando, setCargando] = useState(false);
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [ok, setOk] = useState<string | null>(null);

  const conciliado = useMemo(
    () => (datos ? balanceConciliado(datos.balanceAnterior, datos.movimientos.filter((m) => marcados.has(m.registro))) : 0),
    [datos, marcados],
  );
  const diferencia = redondear(balanceBanco - conciliado);

  const preparar = async () => {
    if (cuenta <= 0) return setError("Seleccione la cuenta.");
    setCargando(true);
    setError(null);
    setOk(null);
    try {
      const preparada = await prepararConciliacion(cuenta, fecha);
      setDatos(preparada);
      setMarcados(new Set());
    } catch (causa) {
      setError(mensajeError(causa, "No se pudieron cargar los movimientos."));
    } finally {
      setCargando(false);
    }
  };

  const conciliar = async () => {
    if (!datos) return;
    if (marcados.size === 0) return setError("Marque al menos un movimiento conciliado.");
    if (diferencia !== 0 && !window.confirm(`El balance conciliado difiere del estado bancario en ${dinero.format(diferencia)}. ¿Desea continuar?`)) return;
    setEnviando(true);
    setError(null);
    try {
      const documento = await crearConciliacion({
        cuenta, fecha, balanceBanco, sucursal: 1,
        lineas: datos.movimientos.map((m) => ({ registro: m.registro, conciliado: marcados.has(m.registro) })),
      });
      setOk(`Conciliación ${documento.numero} registrada. Nuevo balance inicial: ${dinero.format(conciliado)}.`);
      setDatos(null);
    } catch (causa) {
      setError(mensajeError(causa, "No se pudo registrar la conciliación."));
    } finally {
      setEnviando(false);
    }
  };

  return (
    <Seccion titulo="Conciliación bancaria" descripcion="Marque los movimientos que aparecen en el estado del banco. Los no marcados quedan en tránsito.">
      {errorContexto ? <Aviso>{errorContexto}</Aviso> : !contexto ? <p role="status" className="text-sm text-muted-foreground">Cargando…</p> : (
        <div className="form-grid">
          <div className="span-2"><SearchableSelect label="Cuenta bancaria" value={cuenta ? String(cuenta) : ""} placeholder="Seleccione la cuenta" options={opcionesCuentas(contexto)} onChange={(v) => { setCuenta(Number(v) || 0); setDatos(null); }} /></div>
          <Campo label="Fecha de corte"><input type="date" value={fecha} onChange={(e) => { setFecha(e.target.value); setDatos(null); }} /></Campo>
          <Campo label="Balance según banco"><input type="number" step="0.01" value={balanceBanco || ""} onChange={(e) => setBalanceBanco(Number(e.target.value) || 0)} /></Campo>
          <div className="flex items-end"><button type="button" className="btn btn-secondary" onClick={() => void preparar()} disabled={cargando}>{cargando ? "Cargando…" : "Cargar movimientos"}</button></div>
        </div>
      )}
      {datos && (
        <>
          <div className="grid gap-2 text-sm sm:grid-cols-4">
            <p>Última conciliación: <strong>{datos.fechaAnterior ? fechaCorta(datos.fechaAnterior) : "—"}</strong></p>
            <p>Balance anterior: <strong>{dinero.format(datos.balanceAnterior)}</strong></p>
            <p>Balance en libros: <strong>{dinero.format(datos.balanceLibro)}</strong></p>
            <p>Balance conciliado: <strong>{dinero.format(conciliado)}</strong> {diferencia !== 0 && <span className="text-destructive">(dif. {dinero.format(diferencia)})</span>}</p>
          </div>
          {datos.movimientos.length === 0 ? <Aviso tono="info">No hay movimientos pendientes de conciliar hasta la fecha.</Aviso> : (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[44rem] text-sm">
                <thead><tr className="text-left text-xs text-muted-foreground">
                  <th className="p-2"><input type="checkbox" aria-label="Marcar todos" checked={marcados.size === datos.movimientos.length}
                    onChange={(e) => setMarcados(e.target.checked ? new Set(datos.movimientos.map((m) => m.registro)) : new Set())} /></th>
                  <th className="p-2">Fecha</th><th className="p-2">Registro</th><th className="p-2">Tipo</th><th className="p-2">Cheque</th><th className="p-2">Descripción</th>
                  <th className="p-2 text-right">Débito</th><th className="p-2 text-right">Crédito</th></tr></thead>
                <tbody>
                  {datos.movimientos.map((m) => (
                    <tr key={m.registro} className="border-t border-border">
                      <td className="p-2"><input type="checkbox" aria-label={`Conciliar ${m.registro}`} checked={marcados.has(m.registro)}
                        onChange={(e) => setMarcados((actual) => { const nuevo = new Set(actual); if (e.target.checked) nuevo.add(m.registro); else nuevo.delete(m.registro); return nuevo; })} /></td>
                      <td className="p-2">{fechaCorta(m.fecha)}</td><td className="p-2">{m.registro}</td><td className="p-2">{m.abreviatura}</td>
                      <td className="p-2">{m.numeroCheque || ""}</td><td className="p-2">{m.descripcion}</td>
                      <td className="p-2 text-right tabular-nums">{m.debito ? dinero.format(m.debito) : ""}</td>
                      <td className="p-2 text-right tabular-nums">{m.credito ? dinero.format(m.credito) : ""}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          <Access code={428} capability="create">
            <button type="button" className="btn btn-primary" onClick={() => void conciliar()} disabled={enviando || datos.movimientos.length === 0}>
              <FiSave aria-hidden="true" />{enviando ? "Guardando…" : "Registrar conciliación"}
            </button>
          </Access>
        </>
      )}
      {error && <Aviso>{error}</Aviso>}
      {ok && <Aviso tono="ok">{ok}</Aviso>}
    </Seccion>
  );
}
