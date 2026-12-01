import { useCallback, useState, type FormEvent } from "react";
import { FiSave } from "react-icons/fi";
import { sileo } from "sileo";
import { useAccess } from "@/modules/security/useAccess";
import { nominaApi } from "./nominaApi";
import { fechaIso, formatoFecha, formatoMonto, mensajeError } from "./nominaLogic";
import { Aviso, Campo, EstadoCarga, Interruptor, Seccion, botonPrimario, inputClass, tableClass } from "./NominaUi";
import { rrhhApi, type BalanceEmpleado } from "./rrhhApi";
import { errorCobro, totalCobro } from "./rrhhLogic";
import { SelectorEmpleado } from "./SelectorEmpleado";
import { useCarga } from "./useCarga";

/** Balance del empleado (pa_nom_empleados_balance) y su desglose: ficha, procedimiento y préstamos activos. */
export function BalanceEmpleadoTarjeta({ balance }: { balance: BalanceEmpleado }) {
  return (
    <dl className="grid gap-3 text-sm sm:grid-cols-2 lg:grid-cols-4">
      <div className="rounded-xl border border-border p-3"><dt className="text-xs uppercase tracking-wide text-muted-foreground">Préstamos activos</dt><dd className="mt-1 font-semibold tabular-nums">{formatoMonto(balance.balancePrestamosActivos)}</dd></div>
      <div className="rounded-xl border border-border p-3"><dt className="text-xs uppercase tracking-wide text-muted-foreground">Balance en ficha (balemp)</dt><dd className="mt-1 font-semibold tabular-nums">{formatoMonto(balance.balanceFicha)}</dd></div>
      <div className="rounded-xl border border-border p-3"><dt className="text-xs uppercase tracking-wide text-muted-foreground">pa_nom_empleados_balance</dt><dd className="mt-1 font-semibold tabular-nums">{formatoMonto(balance.balanceProcedimiento)}</dd><dd className="mt-1 text-xs text-muted-foreground">Incluye préstamos anulados (defecto heredado).</dd></div>
      <div className="rounded-xl border border-border p-3"><dt className="text-xs uppercase tracking-wide text-muted-foreground">Cuota por nómina</dt><dd className="mt-1 font-semibold tabular-nums">{formatoMonto(balance.cuota)}</dd></div>
    </dl>
  );
}

/** Cobro manual de préstamos (pa_nom_cobros_prestamos_empleados, llamado tal cual). Sin código propio: 526 (registro de préstamos). */
export default function CobrosNomina() {
  const puedeCrear = useAccess(526, "create");
  const [empleado, setEmpleado] = useState<number | null>(null);
  const [fecha, setFecha] = useState(fechaIso(new Date()));
  const [referencia, setReferencia] = useState("");
  const [formas, setFormas] = useState({ efectivo: 0, cheque: 0, tarjeta: 0 });
  const [montos, setMontos] = useState<Record<string, number>>({});
  const [confirmar, setConfirmar] = useState(false);
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const cargarPrestamos = useCallback((signal: AbortSignal) => nominaApi.prestamos({ codigoEmpleado: empleado ?? undefined, soloConBalance: true }, signal), [empleado]);
  const prestamos = useCarga(empleado ? cargarPrestamos : null);
  const cargarBalance = useCallback((signal: AbortSignal) => rrhhApi.balance(empleado ?? 0, signal), [empleado]);
  const balance = useCarga(empleado ? cargarBalance : null);
  const balances = Object.fromEntries((prestamos.datos ?? []).map((prestamo) => [prestamo.numero, prestamo.balance]));
  const lineas = Object.entries(montos).map(([numeroPrestamo, monto]) => ({ numeroPrestamo, monto })).filter((linea) => linea.monto > 0);
  const total = totalCobro(lineas);

  const guardar = async (event: FormEvent) => {
    event.preventDefault();
    if (guardando || !empleado) return;
    const datos = { fecha, codigoEmpleado: empleado, referencia: referencia.trim(), ...formas, lineas };
    const problema = errorCobro(datos, balances);
    if (problema) return setError(problema);
    if (!confirmar) return setError("Confirme el cobro después de leer el aviso.");
    setGuardando(true);
    setError(null);
    try {
      const respuesta = await rrhhApi.registrarCobro(datos);
      sileo.success({ title: "Cobro registrado", description: `Cobro ${respuesta.registro}` });
      setMontos({});
      setConfirmar(false);
      prestamos.recargar();
      balance.recargar();
    } catch (problemaApi) {
      setError(mensajeError(problemaApi, "No se pudo registrar el cobro."));
    } finally {
      setGuardando(false);
    }
  };

  return (
    <Seccion titulo="Cobro manual de préstamos" descripcion="Abono fuera de nómina a uno o varios préstamos del empleado. La API valida que el monto no exceda el balance de cada préstamo.">
      <Aviso tono="warning">
        Defecto heredado: <code>pa_nom_cobros_prestamos_empleados</code> (y <code>pa_nom_cobros</code>) insertan el cobro sin la columna obligatoria
        <code> numpre</code> de <code>nomdbfcobros</code>. El procedimiento revierte la operación y responde con error: hoy el cobro no queda registrado
        y los balances no cambian. Se llama tal cual por paridad con el legacy.
      </Aviso>
      <form className="space-y-4" onSubmit={guardar}>
        <div className="grid gap-3 sm:grid-cols-[1fr_200px_200px]">
          <SelectorEmpleado valor={empleado} onChange={(codigo) => { setEmpleado(codigo); setMontos({}); setError(null); }} />
          <Campo etiqueta="Fecha"><input className={inputClass} type="date" required value={fecha} onChange={(event) => setFecha(event.target.value)} /></Campo>
          <Campo etiqueta="Referencia"><input className={inputClass} maxLength={10} value={referencia} onChange={(event) => setReferencia(event.target.value)} /></Campo>
        </div>
        {balance.datos ? <BalanceEmpleadoTarjeta balance={balance.datos} /> : null}
        <EstadoCarga cargando={prestamos.cargando} error={prestamos.error} vacio={prestamos.datos?.length === 0} onReintentar={prestamos.recargar} mensajeVacio="El empleado no tiene préstamos con balance." />
        {prestamos.datos?.length ? (
          <div className="overflow-x-auto">
            <table className={`${tableClass} min-w-[620px]`}>
              <thead><tr><th>Préstamo</th><th>Fecha</th><th>Concepto</th><th className="text-right">Balance</th><th className="w-44 text-right">A cobrar</th></tr></thead>
              <tbody>
                {prestamos.datos.map((prestamo) => (
                  <tr key={prestamo.numero}>
                    <td className="font-mono text-xs">{prestamo.numero}</td>
                    <td className="whitespace-nowrap">{formatoFecha(prestamo.fecha)}</td>
                    <td>{prestamo.nota}</td>
                    <td className="text-right tabular-nums">{formatoMonto(prestamo.balance)}</td>
                    <td><input aria-label={`Monto a cobrar del préstamo ${prestamo.numero}`} className={`${inputClass} text-right`} type="number" inputMode="decimal" min={0} max={prestamo.balance} step="0.01"
                      value={montos[prestamo.numero] ?? ""} onChange={(event) => setMontos({ ...montos, [prestamo.numero]: Number(event.target.value) || 0 })} /></td>
                  </tr>
                ))}
              </tbody>
              <tfoot><tr className="font-semibold"><td colSpan={4}>Total a cobrar</td><td className="text-right tabular-nums">{formatoMonto(total)}</td></tr></tfoot>
            </table>
          </div>
        ) : null}
        <div className="grid gap-3 sm:grid-cols-3">
          <Campo etiqueta="Efectivo" ayuda="Si deja las tres en 0, se registra todo en efectivo."><input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01" value={formas.efectivo} onChange={(event) => setFormas({ ...formas, efectivo: Number(event.target.value) || 0 })} /></Campo>
          <Campo etiqueta="Cheque"><input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01" value={formas.cheque} onChange={(event) => setFormas({ ...formas, cheque: Number(event.target.value) || 0 })} /></Campo>
          <Campo etiqueta="Tarjeta"><input className={inputClass} type="number" inputMode="decimal" min={0} step="0.01" value={formas.tarjeta} onChange={(event) => setFormas({ ...formas, tarjeta: Number(event.target.value) || 0 })} /></Campo>
        </div>
        <Interruptor etiqueta="Leí el aviso y confirmo el cobro" valor={confirmar} onChange={setConfirmar} />
        {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
        {puedeCrear ? (
          <div className="flex justify-end">
            <button type="submit" className={botonPrimario} disabled={guardando || !empleado || total <= 0 || !confirmar}><FiSave aria-hidden="true" /> {guardando ? "Registrando…" : `Registrar cobro ${formatoMonto(total)}`}</button>
          </div>
        ) : <p className="text-sm text-muted-foreground">No tiene permiso para registrar cobros (526).</p>}
      </form>
    </Seccion>
  );
}
