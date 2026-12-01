import { useCallback, useEffect, useState, type ReactNode } from "react";
import { FiCreditCard, FiEye, FiRepeat, FiSave, FiXCircle } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { ActionBar } from "@/components/ui/ActionBar";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { Access } from "@/modules/security/PermissionAccess";
import {
  cancelarNota,
  cancelarPago,
  crearNota,
  crearPago,
  obtenerFacturasPendientes,
  obtenerFacturasSuplidor,
  obtenerPago,
  obtenerPagos,
  obtenerSuplidor,
  type AsientoContable,
  type FacturaPendiente,
  type PagoDetalle,
  type PagoResumen,
  type SuplidorResumen,
} from "../cxpBancosApi";
import {
  brutoPago,
  conceptoPago,
  dinero,
  errorAsiento,
  erroresPago,
  fechaCorta,
  hoyIso,
  netoPago,
  redondear,
  sugerirAsientoPago,
  type LineaPago,
} from "../cxpBancosRules";
import { AsientoEditor, Aviso, CancelarDialog, Campo, SuplidorSelect, mensajeError, opciones, useCxpContexto } from "./Comunes";

function Tarjeta({ titulo, descripcion, icono, children }: { titulo: string; descripcion: string; icono: ReactNode; children: ReactNode }) {
  return (
    <section className="space-y-4 rounded-2xl border border-border bg-card p-4 shadow-sm sm:p-5">
      <header className="flex items-start gap-3">
        <span className="grid size-9 place-items-center rounded-xl bg-primary/10 text-primary">{icono}</span>
        <div>
          <h2 className="text-lg font-semibold">{titulo}</h2>
          <p className="text-sm text-muted-foreground">{descripcion}</p>
        </div>
      </header>
      {children}
    </section>
  );
}

const lineaDesde = (factura: FacturaPendiente): LineaPago => ({
  registro: factura.registro, referencia: factura.referencia, balance: factura.balance, monto: 0, descuento: 0, retencionIsr: 0, retencionItbis: 0,
});

/** Proceso 69: pago de facturas (pa_cxp_pagos, con movimiento bancario por pa_ban_registros). */
export function PagoFacturasProceso() {
  const { contexto, error: errorContexto } = useCxpContexto();
  const [suplidor, setSuplidor] = useState(0);
  const [nombre, setNombre] = useState("");
  const [resumen, setResumen] = useState<SuplidorResumen | null>(null);
  const [moneda, setMoneda] = useState(1);
  const [tasa, setTasa] = useState(1);
  const [fecha, setFecha] = useState(hoyIso());
  const [solicitud, setSolicitud] = useState("");
  const [nota, setNota] = useState("");
  const [lineas, setLineas] = useState<LineaPago[]>([]);
  const [cargando, setCargando] = useState(false);
  const [forma, setForma] = useState<"cheque" | "transferencia" | "efectivo" | "tarjeta">("cheque");
  const [cuenta, setCuenta] = useState(0);
  const [tipoTransferencia, setTipoTransferencia] = useState(7);
  const [concepto, setConcepto] = useState("");
  const [conceptoEditado, setConceptoEditado] = useState(false);
  const [tipoRetencion, setTipoRetencion] = useState(0);
  const [asiento, setAsiento] = useState<AsientoContable | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [ok, setOk] = useState<string | null>(null);

  const cargar = useCallback(async (codigo: number, monedaActual: number) => {
    setLineas([]);
    setResumen(null);
    if (codigo <= 0) return;
    setCargando(true);
    try {
      const [datos, facturas] = await Promise.all([obtenerSuplidor(codigo, monedaActual), obtenerFacturasPendientes(codigo, monedaActual)]);
      setResumen(datos);
      setNombre(datos.nombre);
      setLineas(facturas.map(lineaDesde));
    } catch (causa) {
      setError(mensajeError(causa, "No se pudieron cargar las facturas del suplidor."));
    } finally {
      setCargando(false);
    }
  }, []);

  useEffect(() => {
    void cargar(suplidor, moneda);
  }, [suplidor, moneda, cargar]);

  const aplicadas = lineas.filter((l) => l.monto > 0);
  const neto = netoPago(aplicadas);
  const bruto = brutoPago(aplicadas);
  const formas = { efectivo: forma === "efectivo" ? neto : 0, cheque: forma === "cheque" ? neto : 0, tarjeta: forma === "tarjeta" ? neto : 0, transferencia: forma === "transferencia" ? neto : 0 };
  const conceptoSugerido = conceptoPago(aplicadas);
  const cuentaBanco = contexto?.cuentasBanco.find((c) => c.codigo === cuenta);
  const usaBanco = forma === "cheque" || forma === "transferencia";

  const cambiarLinea = (registro: string, cambio: Partial<LineaPago>) =>
    setLineas((actual) => actual.map((l) => (l.registro === registro ? { ...l, ...cambio } : l)));

  const guardar = async () => {
    const problemas = erroresPago(aplicadas, formas);
    if (usaBanco && cuenta <= 0) problemas.push("Seleccione la cuenta bancaria.");
    if (aplicadas.some((l) => l.retencionIsr > 0) && tipoRetencion <= 0) problemas.push("Seleccione el tipo de retención ISR.");
    const problemaAsiento = errorAsiento(asiento, bruto);
    if (problemaAsiento) problemas.push(problemaAsiento);
    if (problemas.length) return setError(problemas.join(" "));
    setEnviando(true);
    setError(null);
    setOk(null);
    try {
      const documento = await crearPago({
        fecha, suplidor, numeroSolicitud: solicitud.trim(), sucursal: 1, moneda, tasa, ...formas, tipoRetencion, nota: nota.trim(),
        facturas: aplicadas.map(({ registro, monto, descuento, retencionIsr, retencionItbis }) => ({ registro, monto, descuento, retencionIsr, retencionItbis })),
        banco: usaBanco ? { cuenta, tipoMovimiento: forma === "cheque" ? 1 : tipoTransferencia, beneficiario: nombre, concepto: (conceptoEditado ? concepto : conceptoSugerido).trim() } : null,
        asiento,
      });
      setOk(`Pago ${documento.numero} registrado${documento.registroBanco ? ` (movimiento bancario ${documento.registroBanco})` : ""}. ${documento.advertencia ?? ""}`.trim());
      setAsiento(null);
      setSolicitud("");
      setNota("");
      setConceptoEditado(false);
      await cargar(suplidor, moneda);
    } catch (causa) {
      setError(mensajeError(causa, "No se pudo registrar el pago."));
    } finally {
      setEnviando(false);
    }
  };

  if (errorContexto) return <Aviso>{errorContexto}</Aviso>;
  if (!contexto) return <p role="status" className="py-8 text-center text-sm text-muted-foreground">Cargando…</p>;

  return (
    <div className="space-y-4">
      <Tarjeta titulo="Pago de facturas" descripcion="El pago se registra con pa_cxp_pagos; el cheque o transferencia con pa_ban_registros." icono={<FiCreditCard aria-hidden="true" />}>
        <div className="form-grid">
          <div className="span-2"><SuplidorSelect value={suplidor} nombre={nombre} onChange={(c, n) => { setSuplidor(c); setNombre(n); setOk(null); }} /></div>
          <Campo label="Fecha"><input type="date" value={fecha} max={hoyIso()} onChange={(e) => setFecha(e.target.value)} /></Campo>
          <div>
            <SearchableSelect label="Moneda" value={String(moneda)} placeholder="Moneda"
              options={contexto.monedas.map((m) => ({ value: String(m.codigo), text: `${m.abreviatura} · ${m.descripcion}` }))}
              onChange={(v) => { const m = contexto.monedas.find((x) => String(x.codigo) === String(v)); setMoneda(Number(v) || 1); setTasa(m?.tasa || 1); }} />
          </div>
          <Campo label="Tasa"><input type="number" inputMode="decimal" min="0" step="0.01" value={tasa} onChange={(e) => setTasa(Number(e.target.value) || 0)} /></Campo>
          <Campo label="No. solicitud de cheque"><input maxLength={10} value={solicitud} onChange={(e) => setSolicitud(e.target.value.toUpperCase())} /></Campo>
          <Campo label="Nota" className="span-2"><input maxLength={100} value={nota} onChange={(e) => setNota(e.target.value)} /></Campo>
        </div>
        {resumen && (
          <p className="text-sm text-muted-foreground">Balance del suplidor: <strong>{dinero.format(resumen.balance)}</strong>{resumen.balanceAdelantos > 0 && <> · Adelantos disponibles: <strong>{dinero.format(resumen.balanceAdelantos)}</strong></>}</p>
        )}
      </Tarjeta>

      <Tarjeta titulo="Facturas pendientes" descripcion="Indique el monto aplicado a cada factura; descuentos y retenciones se restan del neto." icono={<FiRepeat aria-hidden="true" />}>
        {cargando ? <p role="status" className="text-sm text-muted-foreground">Cargando facturas…</p> : lineas.length === 0 ? (
          <p className="text-sm text-muted-foreground">{suplidor > 0 ? "El suplidor no tiene facturas pendientes en esta moneda." : "Seleccione un suplidor."}</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[52rem] text-sm">
              <thead><tr className="text-left text-xs text-muted-foreground">
                <th className="p-2">Registro</th><th className="p-2">Referencia</th><th className="p-2 text-right">Balance</th><th className="p-2">Saldar</th>
                <th className="p-2 text-right">Aplicar</th><th className="p-2 text-right">Descuento</th><th className="p-2 text-right">Ret. ISR</th><th className="p-2 text-right">Ret. ITBIS</th></tr></thead>
              <tbody>
                {lineas.map((l) => (
                  <tr key={l.registro} className="border-t border-border">
                    <td className="p-2 font-mono text-xs">{l.registro}</td><td className="p-2">{l.referencia}</td>
                    <td className="p-2 text-right tabular-nums">{dinero.format(l.balance)}</td>
                    <td className="p-2"><input type="checkbox" aria-label={`Saldar ${l.registro}`} checked={l.monto > 0 && redondear(l.monto) === redondear(l.balance)}
                      onChange={(e) => cambiarLinea(l.registro, { monto: e.target.checked ? l.balance : 0 })} /></td>
                    {(["monto", "descuento", "retencionIsr", "retencionItbis"] as const).map((campo) => (
                      <td key={campo} className="p-2"><input aria-label={`${campo} ${l.registro}`} type="number" min="0" step="0.01" inputMode="decimal" className="w-full min-w-24 text-right"
                        value={l[campo] || ""} onChange={(e) => cambiarLinea(l.registro, { [campo]: Number(e.target.value) || 0 })} /></td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        <div className="grid gap-2 text-sm sm:grid-cols-3">
          <p>Total aplicado: <strong>{dinero.format(bruto)}</strong></p>
          <p>Descuentos y retenciones: <strong>{dinero.format(redondear(bruto - neto))}</strong></p>
          <p>Neto a pagar: <strong className="text-base">{dinero.format(neto)}</strong></p>
        </div>
      </Tarjeta>

      <Tarjeta titulo="Forma de pago" descripcion="Un pago se liquida con una sola forma; cheque y transferencia generan el movimiento bancario." icono={<FiCreditCard aria-hidden="true" />}>
        <div className="flex flex-wrap gap-2" role="radiogroup" aria-label="Forma de pago">
          {(["cheque", "transferencia", "efectivo", "tarjeta"] as const).map((f) => (
            <label key={f} className={`flex min-h-11 cursor-pointer items-center gap-2 rounded-xl border px-3 text-sm ${forma === f ? "border-primary bg-primary/5" : "border-border"}`}>
              <input type="radio" name="forma-pago" checked={forma === f} onChange={() => setForma(f)} />{f[0].toUpperCase() + f.slice(1)}
            </label>
          ))}
        </div>
        {usaBanco && (
          <div className="form-grid">
            <div className="span-2">
              <SearchableSelect label="Cuenta bancaria" value={cuenta ? String(cuenta) : ""} placeholder="Seleccione la cuenta"
                options={contexto.cuentasBanco.map((c) => ({ value: String(c.codigo), text: `${c.numero} · ${c.banco}` }))} onChange={(v) => setCuenta(Number(v) || 0)} />
            </div>
            {forma === "transferencia" && (
              <div className="span-2">
                <SearchableSelect label="Tipo de movimiento" value={String(tipoTransferencia)} placeholder="Tipo"
                  options={contexto.tiposMovimiento.filter((t) => t.funcion === 2 && t.codigo !== 1).map((t) => ({ value: String(t.codigo), text: `${t.abreviatura} · ${t.descripcion}` }))}
                  onChange={(v) => setTipoTransferencia(Number(v) || 7)} />
              </div>
            )}
            <Campo label="Concepto bancario" className="span-full">
              <input maxLength={500} value={conceptoEditado ? concepto : conceptoSugerido} onChange={(e) => { setConcepto(e.target.value); setConceptoEditado(true); }} />
            </Campo>
          </div>
        )}
        {aplicadas.some((l) => l.retencionIsr > 0) && (
          <div className="max-w-md"><SearchableSelect label="Tipo de retención ISR" value={tipoRetencion ? String(tipoRetencion) : ""} placeholder="Seleccione" options={opciones(contexto.tiposRetencion)} onChange={(v) => setTipoRetencion(Number(v) || 0)} /></div>
        )}
        <AsientoEditor value={asiento} onChange={setAsiento} importe={bruto} tiposEntrada={contexto.tiposEntrada}
          sugerencia={resumen ? () => sugerirAsientoPago(bruto, neto, resumen.cuentaContable, cuentaBanco?.cuentaContable ?? "", forma === "cheque" ? "CK" : "TR") : undefined} />
        {error && <Aviso>{error}</Aviso>}
        {ok && <Aviso tono="ok">{ok}</Aviso>}
      </Tarjeta>
      {/* Neto y Registrar pago fijos al pie en móvil y tablet (QA-UI-010); en escritorio alto, pie normal. */}
      <ActionBar label={`Neto a pagar · ${aplicadas.length} ${aplicadas.length === 1 ? "factura" : "facturas"}`} value={dinero.format(neto)} desktop="actions-only" aria-label="Registrar pago">
        <Access code={69} capability="create">
          <button type="button" className="btn btn-primary action-bar-primary px-5" onClick={() => void guardar()} disabled={enviando || aplicadas.length === 0}>
            <FiSave aria-hidden="true" />{enviando ? "Registrando…" : <>Registrar pago<span className="hidden sm:inline desktop-fit:inline"> {dinero.format(neto)}</span></>}
          </button>
        </Access>
      </ActionBar>
    </div>
  );
}

/** Consulta 80 y cancelación 69 de pagos de facturas. */
export function PagosHistorial() {
  const [busqueda, setBusqueda] = useState("");
  const [desde, setDesde] = useState("");
  const [hasta, setHasta] = useState("");
  const [pagina, setPagina] = useState(1);
  const [datos, setDatos] = useState<{ items: PagoResumen[]; totalPages: number; totalItems: number } | null>(null);
  const [cargando, setCargando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [detalle, setDetalle] = useState<PagoDetalle | null>(null);
  const [cancelando, setCancelando] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);

  const cargar = useCallback(async (signal?: AbortSignal) => {
    setCargando(true);
    setError(null);
    try {
      setDatos(await obtenerPagos({ search: busqueda || undefined, desde: desde || undefined, hasta: hasta || undefined, page: pagina, pageSize: 20 }, signal));
    } catch (causa) {
      if (!signal?.aborted) setError(mensajeError(causa, "No se pudieron cargar los pagos."));
    } finally {
      if (!signal?.aborted) setCargando(false);
    }
  }, [busqueda, desde, hasta, pagina]);

  useEffect(() => {
    const controller = new AbortController();
    void cargar(controller.signal);
    return () => controller.abort();
  }, [cargar]);

  return (
    <Tarjeta titulo="Pagos de facturas" descripcion="Consulta de pagos (80). La cancelación restituye el balance de las facturas; el cheque se cancela en Bancos." icono={<FiCreditCard aria-hidden="true" />}>
      {cancelando && (
        <CancelarDialog titulo="Cancelar pago" documento={cancelando} advertencia="El movimiento bancario y su asiento no se anulan aquí (paridad legacy): cancélelos en Bancos → Movimientos."
          onClose={() => setCancelando(null)}
          onConfirm={async (motivo) => { await cancelarPago(cancelando, { motivo }); setAviso(`Pago ${cancelando} cancelado.`); await cargar(); }} />
      )}
      {detalle && (
        <AppDialog open size="lg" title={`Pago ${detalle.pago.numero}`} description={`${detalle.pago.nombreSuplidor} · ${fechaCorta(detalle.pago.fecha)}`} onClose={() => setDetalle(null)}>
          <div className="grid gap-3 text-sm">
            <p>Neto: <strong>{dinero.format(detalle.pago.total)}</strong> · Cheque {detalle.pago.numeroCheque || "—"} {detalle.cuenta && `· Cta. ${detalle.cuenta} ${detalle.banco}`}</p>
            {detalle.nota && <p>{detalle.nota}</p>}
            <div className="overflow-x-auto">
              <table className="w-full min-w-[34rem]">
                <thead><tr className="text-left text-xs text-muted-foreground"><th className="p-2">Factura</th><th className="p-2">Referencia</th><th className="p-2">NCF</th><th className="p-2 text-right">Aplicado</th><th className="p-2 text-right">Desc.</th><th className="p-2 text-right">Ret.</th></tr></thead>
                <tbody>{detalle.lineas.map((l) => (
                  <tr key={l.registro} className="border-t border-border"><td className="p-2 font-mono text-xs">{l.registro}</td><td className="p-2">{l.referencia}</td><td className="p-2">{l.ncf}</td>
                    <td className="p-2 text-right">{dinero.format(l.monto)}</td><td className="p-2 text-right">{dinero.format(l.descuento)}</td><td className="p-2 text-right">{dinero.format(l.retencionIsr + l.retencionItbis)}</td></tr>
                ))}</tbody>
              </table>
            </div>
          </div>
        </AppDialog>
      )}
      <div className="form-grid">
        <Campo label="Buscar" className="span-2"><input value={busqueda} placeholder="Número, suplidor o cheque" onChange={(e) => { setBusqueda(e.target.value); setPagina(1); }} /></Campo>
        <Campo label="Desde"><input type="date" value={desde} onChange={(e) => { setDesde(e.target.value); setPagina(1); }} /></Campo>
        <Campo label="Hasta"><input type="date" value={hasta} onChange={(e) => { setHasta(e.target.value); setPagina(1); }} /></Campo>
      </div>
      {aviso && <Aviso tono="ok">{aviso}</Aviso>}
      {error && <Aviso>{error}</Aviso>}
      {cargando && !datos ? <p role="status" className="text-sm text-muted-foreground">Cargando pagos…</p> : datos && datos.items.length === 0 ? (
        <p className="text-sm text-muted-foreground">No hay pagos para los filtros indicados.</p>
      ) : datos && (
        <div className="overflow-x-auto">
          <table className="w-full min-w-[48rem] text-sm">
            <thead><tr className="text-left text-xs text-muted-foreground"><th className="p-2">Pago</th><th className="p-2">Fecha</th><th className="p-2">Suplidor</th><th className="p-2">Cheque</th><th className="p-2 text-right">Neto</th><th className="p-2">Estado</th><th className="p-2 text-right">Acciones</th></tr></thead>
            <tbody>{datos.items.map((p) => (
              <tr key={p.numero} className="border-t border-border">
                <td className="p-2 font-mono text-xs">{p.numero}</td><td className="p-2">{fechaCorta(p.fecha)}</td><td className="p-2">{p.nombreSuplidor}</td>
                <td className="p-2">{p.numeroCheque || ""}</td><td className="p-2 text-right tabular-nums">{p.moneda} {dinero.format(p.total)}</td>
                <td className="p-2"><span className={`badge ${p.nulo === 0 ? "badge-success" : "badge-danger"}`}>{p.nulo === 0 ? "Activo" : "Nulo"}</span></td>
                <td className="p-2"><div className="flex justify-end gap-2">
                  <button type="button" className="btn-icon" aria-label={`Ver pago ${p.numero}`} onClick={() => void obtenerPago(p.numero).then(setDetalle).catch((c: unknown) => setError(mensajeError(c, "No se pudo cargar el pago.")))}><FiEye aria-hidden="true" /></button>
                  <Access code={69} capability="cancel"><button type="button" className="btn-icon is-danger" aria-label={`Cancelar pago ${p.numero}`} disabled={p.nulo !== 0} onClick={() => setCancelando(p.numero)}><FiXCircle aria-hidden="true" /></button></Access>
                </div></td>
              </tr>
            ))}</tbody>
          </table>
        </div>
      )}
      {datos && datos.totalPages > 1 && (
        <div className="flex items-center gap-2 text-sm">
          <button type="button" className="btn btn-secondary btn-sm" disabled={pagina <= 1} onClick={() => setPagina((p) => p - 1)}>Anterior</button>
          <span>Página {pagina} de {datos.totalPages}</span>
          <button type="button" className="btn btn-secondary btn-sm" disabled={pagina >= datos.totalPages} onClick={() => setPagina((p) => p + 1)}>Siguiente</button>
        </div>
      )}
    </Tarjeta>
  );
}

/** Proceso 70: nota de débito (1, rebaja balance) o crédito (2, aumenta balance) — pa_cxp_debcre. */
export function NotaDebCreProceso() {
  const { contexto, error: errorContexto } = useCxpContexto();
  const [tipo, setTipo] = useState<1 | 2>(1);
  const [suplidor, setSuplidor] = useState(0);
  const [nombre, setNombre] = useState("");
  const [facturas, setFacturas] = useState<FacturaPendiente[]>([]);
  const [montos, setMontos] = useState<Record<string, { monto: number; itbis: number }>>({});
  const [fecha, setFecha] = useState(hoyIso());
  const [concepto, setConcepto] = useState("");
  const [ncf, setNcf] = useState("");
  const [referencia, setReferencia] = useState("");
  const [asiento, setAsiento] = useState<AsientoContable | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [ok, setOk] = useState<string | null>(null);
  const [anular, setAnular] = useState("");
  const [cancelando, setCancelando] = useState<string | null>(null);

  useEffect(() => {
    setMontos({});
    if (suplidor <= 0) return setFacturas([]);
    const controller = new AbortController();
    obtenerFacturasSuplidor(suplidor, 1, controller.signal).then(setFacturas).catch(() => setFacturas([]));
    return () => controller.abort();
  }, [suplidor]);

  const lineas = Object.entries(montos).filter(([, v]) => v.monto > 0).map(([registro, v]) => ({ registro, monto: v.monto, itbis: v.itbis }));
  const total = redondear(lineas.reduce((s, l) => s + l.monto, 0));

  const guardar = async () => {
    if (suplidor <= 0 || !concepto.trim() || lineas.length === 0) return setError("Suplidor, concepto y al menos una factura son obligatorios.");
    const excedida = tipo === 1 && lineas.find((l) => l.monto > (facturas.find((f) => f.registro === l.registro)?.balance ?? 0));
    if (excedida) return setError(`La nota de débito sobre ${excedida.registro} supera su balance.`);
    const problema = errorAsiento(asiento, total);
    if (problema) return setError(problema);
    setEnviando(true);
    setError(null);
    setOk(null);
    try {
      const documento = await crearNota({ fecha, tipo, suplidor, concepto, ncf, referencia, sucursal: 1, moneda: 1, tasa: 1, facturas: lineas, asiento });
      setOk(`Nota ${documento.numero} registrada.`);
      setMontos({});
      setFacturas(await obtenerFacturasSuplidor(suplidor, 1).catch(() => []));
    } catch (causa) {
      setError(mensajeError(causa, "No se pudo registrar la nota."));
    } finally {
      setEnviando(false);
    }
  };

  if (errorContexto) return <Aviso>{errorContexto}</Aviso>;
  if (!contexto) return <p role="status" className="py-6 text-center text-sm text-muted-foreground">Cargando…</p>;
  return (
    <Tarjeta titulo="Nueva nota de débito / crédito" descripcion="Débito rebaja el balance de la factura; crédito lo aumenta (pa_cxp_debcre)." icono={<FiRepeat aria-hidden="true" />}>
      {cancelando && (
        <CancelarDialog titulo="Cancelar nota" documento={cancelando} advertencia="Se revierte el efecto sobre el balance de las facturas y se anula su asiento."
          onClose={() => setCancelando(null)} onConfirm={async (motivo) => { await cancelarNota(cancelando, { motivo }); setOk(`Nota ${cancelando} cancelada.`); }} />
      )}
      <div className="flex flex-wrap gap-2" role="radiogroup" aria-label="Tipo de nota">
        {([[1, "Nota de débito"], [2, "Nota de crédito"]] as const).map(([valor, texto]) => (
          <label key={valor} className={`flex min-h-11 cursor-pointer items-center gap-2 rounded-xl border px-3 text-sm ${tipo === valor ? "border-primary bg-primary/5" : "border-border"}`}>
            <input type="radio" name="tipo-nota" checked={tipo === valor} onChange={() => setTipo(valor)} />{texto}
          </label>
        ))}
      </div>
      <div className="form-grid">
        <div className="span-2"><SuplidorSelect value={suplidor} nombre={nombre} onChange={(c, n) => { setSuplidor(c); setNombre(n); }} /></div>
        <Campo label="Fecha"><input type="date" value={fecha} onChange={(e) => setFecha(e.target.value)} /></Campo>
        <Campo label="NCF"><input maxLength={19} value={ncf} onChange={(e) => setNcf(e.target.value.toUpperCase())} /></Campo>
        <Campo label="Referencia"><input maxLength={10} value={referencia} onChange={(e) => setReferencia(e.target.value)} /></Campo>
        <Campo label="Concepto" className="span-full"><input maxLength={100} value={concepto} onChange={(e) => setConcepto(e.target.value)} /></Campo>
      </div>
      {facturas.length > 0 && (
        <div className="overflow-x-auto">
          <table className="w-full min-w-[40rem] text-sm">
            <thead><tr className="text-left text-xs text-muted-foreground"><th className="p-2">Factura</th><th className="p-2">Fecha</th><th className="p-2">NCF</th><th className="p-2 text-right">Balance</th><th className="p-2 text-right">Monto</th><th className="p-2 text-right">ITBIS</th></tr></thead>
            <tbody>{facturas.map((f) => (
              <tr key={f.registro} className="border-t border-border">
                <td className="p-2 font-mono text-xs">{f.registro}</td><td className="p-2">{fechaCorta(f.fecha)}</td><td className="p-2">{f.ncf}</td>
                <td className="p-2 text-right tabular-nums">{dinero.format(f.balance)}</td>
                {(["monto", "itbis"] as const).map((campo) => (
                  <td key={campo} className="p-2"><input aria-label={`${campo} ${f.registro}`} type="number" min="0" step="0.01" className="w-full min-w-24 text-right"
                    value={montos[f.registro]?.[campo] || ""} onChange={(e) => setMontos((m) => ({ ...m, [f.registro]: { ...(m[f.registro] ?? { monto: 0, itbis: 0 }), [campo]: Number(e.target.value) || 0 } }))} /></td>
                ))}
              </tr>
            ))}</tbody>
          </table>
        </div>
      )}
      <p className="text-sm font-semibold">Total de la nota: {dinero.format(total)}</p>
      <AsientoEditor value={asiento} onChange={setAsiento} importe={total} tiposEntrada={contexto.tiposEntrada} />
      {error && <Aviso>{error}</Aviso>}
      {ok && <Aviso tono="ok">{ok}</Aviso>}
      <div className="flex flex-wrap items-end gap-3">
        <Access code={70} capability="create">
          <button type="button" className="btn btn-primary" onClick={() => void guardar()} disabled={enviando}><FiSave aria-hidden="true" />{enviando ? "Guardando…" : "Registrar nota"}</button>
        </Access>
        <Access code={70} capability="cancel">
          <Campo label="Cancelar nota No."><input maxLength={10} value={anular} onChange={(e) => setAnular(e.target.value.toUpperCase())} /></Campo>
          <button type="button" className="btn btn-danger" disabled={!anular.trim()} onClick={() => setCancelando(anular.trim())}>Cancelar nota</button>
        </Access>
      </div>
    </Tarjeta>
  );
}
