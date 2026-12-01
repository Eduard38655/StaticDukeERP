import { useEffect, useMemo, useState, type FormEvent } from 'react'
import { AppDialog } from '@/components/ui/AppDialog'
import { Button } from '@/components/ui/button'
import { SearchableSelect } from '@/components/ui/SearchableSelect'
import { useAppStore } from '@/store/useAppStore'
import { obtenerCuentas, obtenerPeriodosContables, obtenerTiposAsiento, crearAsientoContable, crearCierreFiscal } from '@/Views/contabilidad/api/servicios'
import type { Cuenta, PeriodoContable, TipoAsiento } from '@/Views/contabilidad/api/tipos'
import { ErrorApi } from '@/lib/http'
import { Field, inputClass } from './AccountingReadShared'

type Line = { account: string; debit: string; credit: string }
const blankLine = (): Line => ({ account: '', debit: '', credit: '' })
const today = () => {
  const now = new Date()
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`
}
function cents(value: string): bigint | null {
  const match = value.trim().match(/^(\d+)(?:\.(\d{1,2}))?$/)
  if (!match) return value.trim() === '' ? 0n : null
  return BigInt(match[1]) * 100n + BigInt((match[2] ?? '').padEnd(2, '0'))
}
function errorMessage(error: unknown, fallback: string) {
  return error instanceof ErrorApi ? error.message : error instanceof Error ? error.message : fallback
}

export function AccountingJournalCreate({ close, saved }: { close: () => void; saved: (number: string) => void }) {
  const userId = useAppStore((state) => state.sesion?.employeeCode ?? 0)
  const [accounts, setAccounts] = useState<Cuenta[]>([])
  const [types, setTypes] = useState<TipoAsiento[]>([])
  const [loading, setLoading] = useState(true)
  const [loadingError, setLoadingError] = useState('')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [created, setCreated] = useState('')
  const [date, setDate] = useState(today)
  const [reference, setReference] = useState('')
  const [type, setType] = useState('')
  const [concept, setConcept] = useState('')
  const [concept2, setConcept2] = useState('')
  const [concept3, setConcept3] = useState('')
  const [ncf, setNcf] = useState('')
  const [lines, setLines] = useState<Line[]>([blankLine(), blankLine()])

  const fetchOptions = () => Promise.all([obtenerCuentas(), obtenerTiposAsiento()] as const)
  const load = async () => {
    setLoading(true); setLoadingError('')
    try {
      const [accountRows, typeRows] = await fetchOptions()
      setAccounts(accountRows); setTypes(typeRows)
      setType((current) => current || typeRows[0]?.codigo || '')
    } catch (reason) { setLoadingError(errorMessage(reason, 'No se pudieron cargar cuentas y tipos de entrada.')) }
    finally { setLoading(false) }
  }
  useEffect(() => {
    let active = true
    fetchOptions().then(([accountRows, typeRows]) => {
      if (!active) return
      setAccounts(accountRows); setTypes(typeRows)
      setType((current) => current || typeRows[0]?.codigo || '')
    }).catch((reason) => {
      if (active) setLoadingError(errorMessage(reason, 'No se pudieron cargar cuentas y tipos de entrada.'))
    }).finally(() => { if (active) setLoading(false) })
    return () => { active = false }
  }, [])

  const totalDebits = useMemo(() => lines.reduce((total, line) => total + (cents(line.debit) ?? 0n), 0n), [lines])
  const totalCredits = useMemo(() => lines.reduce((total, line) => total + (cents(line.credit) ?? 0n), 0n), [lines])
  const invalidAmounts = lines.some((line) => {
    const debit = cents(line.debit)
    const credit = cents(line.credit)
    return debit === null || credit === null || debit > BigInt(Number.MAX_SAFE_INTEGER) || credit > BigInt(Number.MAX_SAFE_INTEGER)
  })
  const accountOptions = accounts.map((account) => ({ value: account.codigo, text: `${account.codigo} · ${account.descripcion.trim()}` }))
  const typeOptions = types.map((entryType) => ({ value: entryType.codigo, text: `${entryType.codigo} · ${entryType.descripcion.trim()}` }))

  const submit = async (event: FormEvent) => {
    event.preventDefault(); setError(''); setCreated('')
    if (!date || !reference.trim() || !type || !concept.trim()) { setError('Completa la fecha, referencia, tipo y concepto.'); return }
    if (reference.trim().length > 15 || concept.trim().length > 70 || concept2.length > 100 || concept3.length > 100 || ncf.length > 19 || type.length > 2) { setError('Uno o más campos exceden el límite aceptado por contabilidad.'); return }
    if (lines.length === 0 || lines.some((line) => !line.account || line.account.length > 25)) { setError('Selecciona una cuenta para cada renglón.'); return }
    if (invalidAmounts) { setError('Escribe importes positivos o cero con un máximo de dos decimales.'); return }
    if (totalDebits <= 0n || totalDebits !== totalCredits) { setError('Los débitos y créditos deben cuadrar y ser mayores que cero.'); return }
    setSaving(true)
    try {
      const result = await crearAsientoContable({
        fecha: `${date}T00:00:00`, referencia: reference.trim(), tipoEntrada: type, concepto: concept.trim(),
        concepto2: concept2.trim() || null, concepto3: concept3.trim() || null, numeroNcf: ncf.trim() || null,
        codigoUsuario: userId,
        lineas: lines.map((line, index) => ({ cuenta: line.account, debito: Number(line.debit || 0), credito: Number(line.credit || 0), orden: index + 1 })),
      })
      setCreated(result.numeroEntrada)
      saved(result.numeroEntrada)
    } catch (reason) { setError(errorMessage(reason, 'No se pudo guardar el asiento. Revisa los datos e inténtalo de nuevo.')) }
    finally { setSaving(false) }
  }

  return <AppDialog open size="xl" title="Crear asiento de diario" description="Registra una entrada manual con débitos y créditos balanceados." closeDisabled={saving} onClose={close} footer={<><Button type="button" variant="outline" className="min-h-11" disabled={saving} onClick={close}>Cancelar</Button><Button type="submit" form="accounting-entry-create" className="min-h-11" disabled={saving || loading || Boolean(loadingError) || Boolean(created)}>{saving ? 'Guardando…' : created ? 'Asiento guardado' : 'Guardar asiento'}</Button></>}>
    {loading ? <p role="status" className="py-5 text-sm text-muted-foreground">Cargando cuentas y tipos…</p> : null}
    {loadingError ? <div role="alert" className="space-y-3"><p className="text-sm text-destructive">{loadingError}</p><Button type="button" variant="outline" className="min-h-11" onClick={() => void load()}>Reintentar</Button></div> : null}
    {!loading && !loadingError ? <form id="accounting-entry-create" onSubmit={submit} className="space-y-5">
      {created ? <p role="status" className="rounded-lg border border-emerald-300 bg-emerald-50 p-3 text-sm text-emerald-900">Asiento {created} guardado.</p> : null}
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
        <Field label="Fecha"><input className={inputClass} type="date" required value={date} onChange={(event) => setDate(event.target.value)} /></Field>
        <Field label="Referencia"><input className={inputClass} required maxLength={15} value={reference} onChange={(event) => setReference(event.target.value)} /></Field>
        <div className="space-y-1.5"><span className="text-sm font-medium">Tipo de entrada</span><SearchableSelect label="Tipo de entrada" value={type} options={typeOptions} placeholder="Seleccionar tipo" onChange={setType} sheet={{ title: 'Seleccionar tipo', searchPlaceholder: 'Buscar código o descripción', touch: true }} /></div>
        <div className="sm:col-span-2 lg:col-span-3"><Field label="Concepto"><input className={inputClass} required maxLength={70} value={concept} onChange={(event) => setConcept(event.target.value)} /></Field></div>
        <Field label="Concepto adicional 2"><input className={inputClass} maxLength={100} value={concept2} onChange={(event) => setConcept2(event.target.value)} /></Field>
        <Field label="Concepto adicional 3"><input className={inputClass} maxLength={100} value={concept3} onChange={(event) => setConcept3(event.target.value)} /></Field>
        <Field label="NCF"><input className={inputClass} maxLength={19} value={ncf} onChange={(event) => setNcf(event.target.value)} /></Field>
      </div>
      <section aria-labelledby="accounting-entry-lines-title" className="space-y-3">
        <div className="flex flex-wrap items-center justify-between gap-2"><div><h3 id="accounting-entry-lines-title" className="font-semibold">Renglones</h3><p className="text-sm text-muted-foreground">Los importes se validan en centavos antes de guardar.</p></div><Button type="button" variant="outline" className="min-h-11" onClick={() => setLines((current) => [...current, blankLine()])}>Agregar renglón</Button></div>
        {lines.map((line, index) => <div key={index} className="grid min-w-0 gap-3 rounded-lg border border-border p-3 sm:grid-cols-2 lg:grid-cols-[minmax(15rem,2fr)_1fr_1fr_auto] lg:items-end">
          <div className="min-w-0 space-y-1.5 sm:col-span-2 lg:col-span-1"><span className="text-sm font-medium">Cuenta · renglón {index + 1}</span><SearchableSelect label={`Cuenta del renglón ${index + 1}`} value={line.account} options={accountOptions} placeholder="Buscar cuenta" onChange={(value) => setLines((current) => current.map((row, rowIndex) => rowIndex === index ? { ...row, account: value } : row))} sheet={{ title: 'Seleccionar cuenta', searchPlaceholder: 'Buscar código o descripción', touch: true }} /></div>
          <Field label="Débito"><input className={inputClass} inputMode="decimal" aria-label={`Débito renglón ${index + 1}`} value={line.debit} onChange={(event) => setLines((current) => current.map((row, rowIndex) => rowIndex === index ? { ...row, debit: event.target.value } : row))} placeholder="0.00" /></Field>
          <Field label="Crédito"><input className={inputClass} inputMode="decimal" aria-label={`Crédito renglón ${index + 1}`} value={line.credit} onChange={(event) => setLines((current) => current.map((row, rowIndex) => rowIndex === index ? { ...row, credit: event.target.value } : row))} placeholder="0.00" /></Field>
          <Button type="button" variant="outline" className="min-h-11" aria-label={`Quitar renglón ${index + 1}`} disabled={lines.length <= 1} onClick={() => setLines((current) => current.filter((_, rowIndex) => rowIndex !== index))}>Quitar</Button>
        </div>)}
        <div className="grid gap-2 rounded-lg bg-muted/50 p-4 text-sm sm:grid-cols-2"><p>Débitos <strong className="tabular-nums">{(Number(totalDebits) / 100).toLocaleString('es-DO', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}</strong></p><p>Créditos <strong className="tabular-nums">{(Number(totalCredits) / 100).toLocaleString('es-DO', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}</strong></p><p className="sm:col-span-2" aria-live="polite">{invalidAmounts ? 'Revisa los importes: admite hasta dos decimales.' : totalDebits === totalCredits && totalDebits > 0n ? 'Asiento balanceado.' : 'Los totales todavía no cuadran.'}</p></div>
      </section>
      {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
    </form> : null}
  </AppDialog>
}

export function AccountingFiscalCloseCreate({ close, saved }: { close: () => void; saved: (year: number) => void }) {
  const userId = useAppStore((state) => state.sesion?.employeeCode ?? 0)
  const [periods, setPeriods] = useState<PeriodoContable[]>([])
  const [loading, setLoading] = useState(true)
  const [loadFailed, setLoadFailed] = useState(false)
  const [error, setError] = useState('')
  const [year, setYear] = useState('')
  const [observations, setObservations] = useState('')
  const [saving, setSaving] = useState(false)
  const [confirmed, setConfirmed] = useState(false)
  const [created, setCreated] = useState(false)
  const fetchPeriods = () => obtenerPeriodosContables()
  const loadPeriods = async () => {
    setLoading(true); setLoadFailed(false); setError('')
    try { setPeriods(await fetchPeriods()) }
    catch (reason) { setLoadFailed(true); setError(errorMessage(reason, 'No se pudieron cargar los períodos contables.')) }
    finally { setLoading(false) }
  }
  useEffect(() => {
    let active = true
    fetchPeriods().then((rows) => { if (active) setPeriods(rows) })
      .catch((reason) => { if (active) { setLoadFailed(true); setError(errorMessage(reason, 'No se pudieron cargar los períodos contables.')) } })
      .finally(() => { if (active) setLoading(false) })
    return () => { active = false }
  }, [])
  const years = [...new Set(periods.map((period) => period.anio))].sort((a, b) => b - a)
  const options = years.map((value) => ({ value: String(value), text: String(value) }))
  const submit = async (event: FormEvent) => {
    event.preventDefault(); setError('')
    if (!year) { setError('Selecciona el año que deseas cerrar.'); return }
    setSaving(true)
    try { await crearCierreFiscal({ periodo: Number(year), codigoUsuario: userId, observaciones: observations.trim() || null }); setCreated(true); saved(Number(year)) }
    catch (reason) { setError(errorMessage(reason, 'No se pudo registrar el cierre fiscal.')) }
    finally { setSaving(false) }
  }
  return <AppDialog open size="md" title="Crear cierre fiscal" description="El procedimiento existente crea el asiento de cierre y registra el resultado." closeDisabled={saving} onClose={close} footer={<><Button type="button" variant="outline" className="min-h-11" disabled={saving} onClick={close}>{created ? 'Cerrar' : 'Cancelar'}</Button><Button type="submit" form="accounting-close-create" className="min-h-11" disabled={loading || loadFailed || saving || created || !confirmed}>{saving ? 'Guardando…' : created ? 'Cierre registrado' : 'Registrar cierre'}</Button></>}>
    <form id="accounting-close-create" onSubmit={submit} className="space-y-4">
      {created ? <p role="status" className="rounded-lg border border-emerald-300 bg-emerald-50 p-3 text-sm text-emerald-900">El cierre del año {year} se registró.</p> : <p className="rounded-lg border border-amber-300 bg-amber-50 p-3 text-sm text-amber-950">Esta acción ejecuta el procedimiento contable de cierre y genera una entrada. Confirma que el año seleccionado es correcto.</p>}
      {loading ? <p role="status" className="text-sm text-muted-foreground">Cargando períodos…</p> : <div className="space-y-1.5"><span className="text-sm font-medium">Año fiscal</span><SearchableSelect label="Año fiscal" value={year} options={options} placeholder="Seleccionar año" onChange={setYear} sheet={{ title: 'Seleccionar año fiscal', searchPlaceholder: 'Buscar año', touch: true }} /></div>}
      <Field label="Observaciones"><textarea className={`${inputClass} min-h-24 py-3`} maxLength={500} value={observations} onChange={(event) => setObservations(event.target.value)} /></Field>
      {!created ? <label className="flex min-h-11 items-start gap-3 text-sm"><input type="checkbox" className="mt-1 size-4" checked={confirmed} onChange={(event) => setConfirmed(event.target.checked)} />Confirmo que deseo registrar el cierre fiscal del año {year || 'seleccionado'}.</label> : null}
      {error ? <div role="alert" className="space-y-2 text-sm text-destructive"><p>{error}</p>{loadFailed && !loading ? <Button type="button" variant="outline" className="min-h-11" onClick={() => void loadPeriods()}>Reintentar consulta</Button> : null}</div> : null}
    </form>
  </AppDialog>
}
