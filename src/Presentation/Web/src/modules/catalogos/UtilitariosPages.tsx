import { useCallback, useEffect, useRef, useState, type FormEvent } from "react";
import { FiEdit2, FiPlus, FiSave } from "react-icons/fi";
import { AppDialog } from "@/components/ui/AppDialog";
import { PageHeader } from "@/components/ui/PageHeader";
import { useAccess } from "@/modules/security/useAccess";
import { guardarFechaTasa, guardarTasaItbis, listarTasasItbis, obtenerAcercaDe, obtenerFechaTasa } from "./api";
import type { AcercaDe, FechaTasa, TasaItbis } from "./contracts";
import { mensajeError, periodoSolapado } from "./logic";
import { Card, Empty, ErrorBox, Field, Loading, SuccessBox, iconButton, inputClass, primaryButton, secondaryButton } from "./ui";

const fecha = (valor: string | null) => (valor ? valor.slice(0, 10) : "—");

/** 705 FECHA Y TASA: opciones 9 (fecha de procesos) y 10 (tasa del dólar) de invdbfconfiguracion. */
export function FechaTasaPage() {
  const puedeModificar = useAccess(705, "modify");
  const [datos, setDatos] = useState<FechaTasa | null>(null);
  const [form, setForm] = useState({ fecha: "", tasa: "" });
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const savingRef = useRef(false);

  const aplicar = (valor: FechaTasa) => {
    setDatos(valor);
    setForm({ fecha: valor.fechaProcesos?.slice(0, 10) ?? "", tasa: String(valor.tasaDolar) });
  };

  const cargar = useCallback(async (signal?: AbortSignal) => {
    setLoading(true);
    setError(null);
    try {
      aplicar(await obtenerFechaTasa(signal));
    } catch (cause) {
      if (!signal?.aborted) setError(mensajeError(cause, "No se pudo cargar la fecha y tasa."));
    } finally {
      if (!signal?.aborted) setLoading(false);
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void cargar(controller.signal);
    return () => controller.abort();
  }, [cargar]);

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (savingRef.current) return;
    const tasa = Number(form.tasa);
    if (!form.fecha || !Number.isFinite(tasa) || tasa <= 0) {
      setError("Indica una fecha y una tasa mayor que cero.");
      return;
    }
    savingRef.current = true;
    setSaving(true);
    setError(null);
    setAviso(null);
    try {
      aplicar(await guardarFechaTasa(form.fecha, tasa));
      setAviso("Fecha de procesos y tasa guardadas.");
    } catch (cause) {
      setError(mensajeError(cause, "No se pudo guardar."));
    } finally {
      savingRef.current = false;
      setSaving(false);
    }
  };

  return (
    <section className="space-y-4 pb-4" aria-label="Fecha y tasa">
      <PageHeader id="fecha-tasa" context="Utilitarios · Programa 705" title="Fecha y tasa"
        description="Fecha de procesos y tasa del dólar de la configuración general. El historial de la DGII es solo de consulta." />
      <SuccessBox message={aviso} />
      <ErrorBox message={error} />
      {loading ? <Loading /> : datos ? (
        <>
          <Card className="p-4">
            <form className="grid gap-4 sm:grid-cols-[1fr_1fr_auto] sm:items-end" onSubmit={(event) => void guardar(event)}>
              <Field label="Fecha de procesos">
                <input type="date" className={inputClass} disabled={!puedeModificar || saving} value={form.fecha} onChange={(event) => setForm({ ...form, fecha: event.target.value })} required />
              </Field>
              <Field label="Tasa del dólar (RD$)">
                <input type="number" inputMode="decimal" step="0.01" min="0.01" className={inputClass} disabled={!puedeModificar || saving} value={form.tasa} onChange={(event) => setForm({ ...form, tasa: event.target.value })} required />
              </Field>
              {puedeModificar ? <button type="submit" className={primaryButton} disabled={saving}><FiSave aria-hidden="true" /> {saving ? "Guardando…" : "Guardar"}</button> : null}
            </form>
          </Card>
          <Card>
            <h2 className="border-b border-border px-4 py-3 text-sm font-semibold text-foreground">Historial de tasas (gendbftasa_dolar)</h2>
            {datos.historial.length === 0 ? <Empty text="Sin historial registrado." /> : (
              <ul className="divide-y divide-border text-sm">
                {datos.historial.map((item) => (
                  <li key={item.id} className="flex justify-between gap-3 px-4 py-2">
                    <span>{fecha(item.fecha)} <span className="text-xs text-muted-foreground">{item.hora}</span></span>
                    <span><strong>{item.tasa.toFixed(4)}</strong> <span className="text-xs text-muted-foreground">{item.fuente}</span></span>
                  </li>
                ))}
              </ul>
            )}
          </Card>
        </>
      ) : null}
    </section>
  );
}

/** 707 REGISTRO DE TASA DE ITBIS (dbo.invdbfitbis). */
export function TasasItbisPage() {
  const puedeCrear = useAccess(707, "create");
  const puedeModificar = useAccess(707, "modify");
  const [periodos, setPeriodos] = useState<TasaItbis[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [editing, setEditing] = useState<TasaItbis | null>(null);
  const [open, setOpen] = useState(false);
  const [form, setForm] = useState({ desde: "", hasta: "", tasa1: "18", tasa2: "0" });
  const [formError, setFormError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const savingRef = useRef(false);

  const cargar = useCallback(async (signal?: AbortSignal) => {
    setLoading(true);
    setError(null);
    try {
      setPeriodos(await listarTasasItbis(signal));
    } catch (cause) {
      if (!signal?.aborted) setError(mensajeError(cause, "No se pudieron cargar las tasas."));
    } finally {
      if (!signal?.aborted) setLoading(false);
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void cargar(controller.signal);
    return () => controller.abort();
  }, [cargar]);

  const abrir = (periodo: TasaItbis | null) => {
    setEditing(periodo);
    setForm(periodo
      ? { desde: periodo.desde.slice(0, 10), hasta: periodo.hasta.slice(0, 10), tasa1: String(periodo.tasa1), tasa2: String(periodo.tasa2) }
      : { desde: "", hasta: "9999-12-31", tasa1: "18", tasa2: "0" });
    setFormError(null);
    setOpen(true);
  };

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (savingRef.current) return;
    const tasa1 = Number(form.tasa1);
    const tasa2 = Number(form.tasa2);
    if (!form.desde || !form.hasta || form.desde > form.hasta) return setFormError("La fecha inicial debe ser anterior o igual a la final.");
    if (![tasa1, tasa2].every((tasa) => Number.isFinite(tasa) && tasa >= 0 && tasa <= 100)) return setFormError("Las tasas deben estar entre 0 y 100.");
    const solapado = periodoSolapado(periodos, editing?.numero ?? null, form.desde, form.hasta);
    if (solapado) return setFormError(`El período se solapa con el período ${solapado.numero}; ajusta primero su fecha final.`);
    savingRef.current = true;
    setSaving(true);
    setFormError(null);
    try {
      await guardarTasaItbis(editing?.numero ?? null, { desde: form.desde, hasta: form.hasta, tasa1, tasa2 });
      setOpen(false);
      await cargar();
    } catch (cause) {
      setFormError(mensajeError(cause, "No se pudo guardar el período."));
    } finally {
      savingRef.current = false;
      setSaving(false);
    }
  };

  return (
    <section className="space-y-4 pb-4" aria-label="Tasas de ITBIS">
      <PageHeader id="tasas-itbis" context="Utilitarios · Programa 707" title="Registro de tasa de ITBIS"
        description="Períodos de vigencia con tasa general y tasa reducida. No pueden solaparse."
        action={puedeCrear ? <button type="button" className={primaryButton} onClick={() => abrir(null)}><FiPlus aria-hidden="true" /> Nuevo período</button> : null} />
      <ErrorBox message={error} onRetry={() => void cargar()} />
      <Card>
        {loading ? <Loading /> : periodos.length === 0 ? <Empty text="No hay períodos registrados." /> : (
          <ul className="divide-y divide-border">
            {periodos.map((periodo) => (
              <li key={periodo.numero} className="flex items-center justify-between gap-3 px-4 py-3 text-sm">
                <div>
                  <p className="font-medium text-foreground">{fecha(periodo.desde)} → {fecha(periodo.hasta)}</p>
                  <p className="text-xs text-muted-foreground">#{periodo.numero} · General {periodo.tasa1}% · Reducida {periodo.tasa2}%</p>
                </div>
                {puedeModificar ? <button type="button" className={iconButton} onClick={() => abrir(periodo)} aria-label={`Editar período ${periodo.numero}`}><FiEdit2 aria-hidden="true" /></button> : null}
              </li>
            ))}
          </ul>
        )}
      </Card>
      <AppDialog open={open} onClose={() => { if (!saving) setOpen(false); }} closeDisabled={saving}
        title={editing ? `Editar período ${editing.numero}` : "Nuevo período de ITBIS"}
        footer={<>
          <button type="button" className={secondaryButton} disabled={saving} onClick={() => setOpen(false)}>Cancelar</button>
          <button type="submit" form="form-itbis" className={primaryButton} disabled={saving}>{saving ? "Guardando…" : "Guardar"}</button>
        </>}>
        <form id="form-itbis" className="grid gap-4 sm:grid-cols-2" onSubmit={(event) => void guardar(event)}>
          <div className="sm:col-span-2"><ErrorBox message={formError} /></div>
          <Field label="Desde"><input type="date" className={inputClass} value={form.desde} onChange={(event) => setForm({ ...form, desde: event.target.value })} required /></Field>
          <Field label="Hasta"><input type="date" className={inputClass} value={form.hasta} onChange={(event) => setForm({ ...form, hasta: event.target.value })} required /></Field>
          <Field label="Tasa general (%)"><input type="number" inputMode="decimal" step="0.01" min={0} max={100} className={inputClass} value={form.tasa1} onChange={(event) => setForm({ ...form, tasa1: event.target.value })} required /></Field>
          <Field label="Tasa reducida (%)"><input type="number" inputMode="decimal" step="0.01" min={0} max={100} className={inputClass} value={form.tasa2} onChange={(event) => setForm({ ...form, tasa2: event.target.value })} required /></Field>
        </form>
      </AppDialog>
    </section>
  );
}

/** 708 ACERCA DE. */
export function AcercaDePage() {
  const [datos, setDatos] = useState<AcercaDe | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    obtenerAcercaDe(controller.signal)
      .then(setDatos)
      .catch((cause: unknown) => { if (!controller.signal.aborted) setError(mensajeError(cause, "No se pudo consultar la versión.")); });
    return () => controller.abort();
  }, []);

  return (
    <section className="space-y-4 pb-4" aria-label="Acerca de">
      <PageHeader id="acerca-de" context="Utilitarios · Programa 708" title="Acerca de" description="Versión y entorno del sistema en ejecución." />
      <ErrorBox message={error} />
      {datos ? (
        <Card className="p-4">
          <dl className="grid gap-3 text-sm sm:grid-cols-2">
            <div><dt className="text-muted-foreground">Sistema</dt><dd className="font-semibold text-foreground">{datos.sistema}</dd></div>
            <div><dt className="text-muted-foreground">Versión de la API</dt><dd className="font-semibold text-foreground">{datos.version}</dd></div>
            <div><dt className="text-muted-foreground">Entorno</dt><dd className="font-semibold text-foreground">{datos.entorno}</dd></div>
            <div><dt className="text-muted-foreground">Hora del servidor (UTC)</dt><dd className="font-semibold text-foreground">{datos.fechaServidorUtc.replace("T", " ").slice(0, 19)}</dd></div>
            <div className="sm:col-span-2"><dt className="text-muted-foreground">Descripción</dt><dd className="text-foreground">{datos.descripcion}</dd></div>
          </dl>
        </Card>
      ) : error ? null : <Loading />}
    </section>
  );
}
