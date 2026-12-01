import { useCallback, useState, type FormEvent, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { SearchableSelect } from '@/components/ui/SearchableSelect'
import { ErrorApi } from '@/lib/http'
import { useAccess } from '@/modules/security/useAccess'
import { formatearMonto } from '@/Views/contabilidad/lib/formato'
import { rangoMes } from '@/Views/contabilidad/lib/fechas'
import { getAccountCatalog, getEntryTypeCatalog, type AccountCatalog, type EntryTypeCatalog } from '@/modules/accounting/accountingReadApi'
import { useAccountingRead } from '@/modules/accounting/useAccountingRead'
import { Field, inputClass, panelClass, ReadState, tableClass } from '@/modules/accounting/AccountingReadShared'
import { formatAccountingDate } from '@/modules/accounting/accountingReadFormatting'
import {
  accountFormError, cancelAccount, cancelEntryType, closeMonth, createAccount, createEntryType, deletePeriod, entryTypeFormError,
  generatePeriod, getClosingPreview, getOpeningBalance, getPendingPostings, getPeriodMonths, groupPeriods, monthActions, postOpeningBalance,
  previewPeriod, reopenMonth, updateAccount, updateAccountLevels, updateEntryType,
  type AccountForm, type EntryTypeForm, type PeriodMonth,
} from './accountingMaintenanceApi'

const message = (reason: unknown, fallback: string) => reason instanceof ErrorApi || reason instanceof Error ? reason.message : fallback

/** Ejecuta una acción con prevención de doble envío y mensajes de estado. */
function useAction() {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const run = async (work: () => Promise<unknown>, success: string, fallback: string) => {
    if (busy) return false
    setBusy(true); setError(''); setNotice('')
    try { await work(); setNotice(success); return true }
    catch (reason) { setError(message(reason, fallback)); return false }
    finally { setBusy(false) }
  }
  return { busy, error, notice, run, setError }
}

function Feedback({ error, notice }: { error: string; notice: string }) {
  return <>{error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}{notice ? <p role="status" className="text-sm text-emerald-700">{notice}</p> : null}</>
}

function Section({ title, description, children }: { title: string; description: string; children: ReactNode }) {
  return <article className={panelClass}><h2 className="font-semibold">{title}</h2><p className="mt-1 text-sm text-muted-foreground">{description}</p><div className="mt-4 space-y-4">{children}</div></article>
}

// ---------------- 600 ----------------

const blankAccount = (): AccountForm => ({ code: '', description: '', parentCode: '', type: 2, nature: 1, initialDebits: '', initialCredits: '' })

export function AccountMaintenancePanel({ changed }: { changed: () => void }) {
  const canCreate = useAccess(600, 'create')
  const canModify = useAccess(600, 'modify')
  const canCancel = useAccess(600, 'cancel')
  // Solo se monta (y consulta) si el usuario puede mantener el catálogo.
  return canCreate || canModify || canCancel ? <AccountMaintenance changed={changed} canCreate={canCreate} canModify={canModify} canCancel={canCancel} /> : null
}

type Grants = { canCreate: boolean; canModify: boolean; canCancel: boolean }

function AccountMaintenance({ changed, canCreate, canModify, canCancel }: { changed: () => void } & Grants) {
  const [revision, setRevision] = useState(0)
  const load = useCallback((signal: AbortSignal) => getAccountCatalog('', false, signal), [])
  const catalog = useAccountingRead(`catalog-maintenance:${revision}`, load)
  const [mode, setMode] = useState<'new' | 'edit'>('new')
  const [form, setForm] = useState<AccountForm>(blankAccount)
  const action = useAction()
  const accounts = catalog.data ?? []
  const controls = accounts.filter((account) => account.type === 1)
  const select = (code: string) => {
    const account = accounts.find((item) => item.code === code)
    if (!account) { setForm(blankAccount()); return }
    setForm({ code: account.code, description: account.description.trim(), parentCode: account.parentCode, type: account.type === 1 ? 1 : 2,
      nature: account.nature === 2 ? 2 : 1, initialDebits: account.initialDebits ? account.initialDebits.toFixed(2) : '',
      initialCredits: account.initialCredits ? account.initialCredits.toFixed(2) : '' })
  }
  const refresh = () => { setRevision((value) => value + 1); changed() }
  const submit = async (event: FormEvent) => {
    event.preventDefault()
    const invalid = accountFormError(form)
    if (invalid) { action.setError(invalid); return }
    const ok = await action.run(() => mode === 'new' ? createAccount(form) : updateAccount(form),
      mode === 'new' ? `Cuenta ${form.code.trim()} creada.` : `Cuenta ${form.code.trim()} modificada.`, 'No se pudo guardar la cuenta.')
    if (ok) { refresh(); if (mode === 'new') setForm(blankAccount()) }
  }
  return <Section title="Mantenimiento del catálogo" description="Crea, modifica o anula cuentas. El nivel y el grupo se calculan desde la cuenta control y el código.">
    <div className="flex flex-wrap gap-2">
      {canCreate ? <Button type="button" variant={mode === 'new' ? 'default' : 'outline'} className="min-h-11" onClick={() => { setMode('new'); setForm(blankAccount()) }}>Nueva cuenta</Button> : null}
      {canModify || canCancel ? <Button type="button" variant={mode === 'edit' ? 'default' : 'outline'} className="min-h-11" onClick={() => { setMode('edit'); setForm(blankAccount()) }}>Modificar o anular</Button> : null}
      {canModify ? <Button type="button" variant="outline" className="min-h-11" disabled={action.busy} onClick={() => void action.run(async () => {
        const result = await updateAccountLevels(); refresh()
        if (result.unreachable > 0) throw new Error(`Niveles actualizados: ${result.updated}. ${result.unreachable} cuentas no se pudieron ubicar en la jerarquía.`)
      }, 'Niveles actualizados según la cuenta control.', 'No se pudo actualizar el nivel.')}>Actualizar nivel</Button> : null}
    </div>
    <ReadState loading={catalog.loading} error={catalog.error} retry={() => setRevision((value) => value + 1)} />
    <form onSubmit={submit} className="grid min-w-0 gap-3 sm:grid-cols-2">
      {mode === 'edit' ? <div className="space-y-1.5 sm:col-span-2"><span className="text-sm font-medium">Cuenta a modificar</span><SearchableSelect label="Cuenta a modificar" value={form.code} placeholder="Buscar cuenta" options={accounts.map((account) => ({ value: account.code, text: `${account.code} · ${account.description.trim()}` }))} onChange={select} sheet={{ title: 'Seleccionar cuenta', searchPlaceholder: 'Código o descripción', touch: true }} /></div>
        : <Field label="Código"><input className={inputClass} maxLength={25} value={form.code} onChange={(event) => setForm({ ...form, code: event.target.value })} placeholder="111.01.01" /></Field>}
      <Field label="Descripción"><input className={inputClass} maxLength={70} value={form.description} onChange={(event) => setForm({ ...form, description: event.target.value })} /></Field>
      <div className="space-y-1.5"><span className="text-sm font-medium">Cuenta control</span><SearchableSelect label="Cuenta control" value={form.parentCode} placeholder="Sin cuenta control (nivel 1)" options={[{ value: '', text: 'Sin cuenta control (nivel 1)' }, ...controls.filter((account) => account.code !== form.code).map((account) => ({ value: account.code, text: `${account.code} · ${account.description.trim()}` }))]} onChange={(parentCode) => setForm({ ...form, parentCode })} sheet={{ title: 'Cuenta control', searchPlaceholder: 'Código o descripción', touch: true }} /></div>
      <div className="space-y-1.5"><span className="text-sm font-medium">Tipo</span><SearchableSelect label="Tipo de cuenta" value={String(form.type)} placeholder="Tipo" options={[{ value: '1', text: 'Control (C)' }, { value: '2', text: 'Auxiliar (A)' }]} onChange={(value) => setForm({ ...form, type: value === '1' ? 1 : 2 })} /></div>
      <div className="space-y-1.5"><span className="text-sm font-medium">Naturaleza</span><SearchableSelect label="Naturaleza" value={String(form.nature)} placeholder="Naturaleza" options={[{ value: '1', text: 'Deudora' }, { value: '2', text: 'Acreedora' }]} onChange={(value) => setForm({ ...form, nature: value === '2' ? 2 : 1 })} /></div>
      <Field label="Débito inicial"><input className={inputClass} inputMode="decimal" value={form.initialDebits} onChange={(event) => setForm({ ...form, initialDebits: event.target.value })} placeholder="0.00" /></Field>
      <Field label="Crédito inicial"><input className={inputClass} inputMode="decimal" value={form.initialCredits} onChange={(event) => setForm({ ...form, initialCredits: event.target.value })} placeholder="0.00" /></Field>
      <div className="flex flex-wrap gap-2 sm:col-span-2">
        {(mode === 'new' && canCreate) || (mode === 'edit' && canModify && form.code) ? <Button type="submit" className="min-h-11" disabled={action.busy}>{action.busy ? 'Guardando…' : 'Salvar cuenta'}</Button> : null}
        {mode === 'edit' && canCancel && form.code ? <Button type="button" variant="outline" className="min-h-11 text-destructive" disabled={action.busy} onClick={() => {
          if (!window.confirm(`¿Anular la cuenta ${form.code}?`)) return
          void action.run(() => cancelAccount(form.code), `Cuenta ${form.code} anulada.`, 'No se pudo anular la cuenta.').then((ok) => { if (ok) { refresh(); setForm(blankAccount()) } })
        }}>Anular cuenta</Button> : null}
      </div>
    </form>
    <Feedback error={action.error} notice={action.notice} />
  </Section>
}

// ---------------- 601 ----------------

const blankType = (): EntryTypeForm => ({ code: '', description: '', allowEdit: true, order: '0' })

export function EntryTypeMaintenancePanel({ changed }: { changed: () => void }) {
  const canCreate = useAccess(601, 'create')
  const canModify = useAccess(601, 'modify')
  const canCancel = useAccess(601, 'cancel')
  return canCreate || canModify || canCancel ? <EntryTypeMaintenance changed={changed} canCreate={canCreate} canModify={canModify} canCancel={canCancel} /> : null
}

function EntryTypeMaintenance({ changed, canCreate, canModify, canCancel }: { changed: () => void } & Grants) {
  const [revision, setRevision] = useState(0)
  const load = useCallback((signal: AbortSignal) => getEntryTypeCatalog(false, signal), [])
  const types = useAccountingRead(`types-maintenance:${revision}`, load)
  const [editing, setEditing] = useState<EntryTypeCatalog | null>(null)
  const [form, setForm] = useState<EntryTypeForm>(blankType)
  const action = useAction()
  const refresh = () => { setRevision((value) => value + 1); changed() }
  const submit = async (event: FormEvent) => {
    event.preventDefault()
    const invalid = entryTypeFormError(form)
    if (invalid) { action.setError(invalid); return }
    const ok = await action.run(() => editing ? updateEntryType(form) : createEntryType(form), editing ? 'Tipo modificado.' : 'Tipo creado.', 'No se pudo guardar el tipo.')
    if (ok) { refresh(); setEditing(null); setForm(blankType()) }
  }
  return <Section title="Mantenimiento de tipos de transacción" description="La secuencia (último número) no se edita; la asigna contabilidad al registrar cada entrada.">
    <ReadState loading={types.loading} error={types.error} retry={() => setRevision((value) => value + 1)} />
    {(canCreate || editing) ? <form onSubmit={submit} className="grid min-w-0 gap-3 sm:grid-cols-2 lg:grid-cols-4">
      <Field label="Código"><input className={inputClass} maxLength={2} disabled={Boolean(editing)} value={form.code} onChange={(event) => setForm({ ...form, code: event.target.value.toUpperCase() })} /></Field>
      <Field label="Descripción"><input className={inputClass} maxLength={70} value={form.description} onChange={(event) => setForm({ ...form, description: event.target.value })} /></Field>
      <Field label="Orden"><input className={inputClass} inputMode="numeric" maxLength={3} value={form.order} onChange={(event) => setForm({ ...form, order: event.target.value })} /></Field>
      <label className="flex min-h-11 items-center gap-2 self-end text-sm"><input type="checkbox" checked={form.allowEdit} onChange={(event) => setForm({ ...form, allowEdit: event.target.checked })} />Poder modificar y cancelar registro</label>
      <div className="flex flex-wrap gap-2 sm:col-span-2 lg:col-span-4"><Button type="submit" className="min-h-11" disabled={action.busy}>{editing ? 'Salvar cambios' : 'Crear tipo'}</Button>{editing ? <Button type="button" variant="outline" className="min-h-11" onClick={() => { setEditing(null); setForm(blankType()) }}>Cancelar edición</Button> : null}</div>
    </form> : null}
    <Feedback error={action.error} notice={action.notice} />
    {types.data ? <div className="max-h-80 overflow-auto" role="region" aria-label="Tipos de transacción" tabIndex={0}><table className={`${tableClass} min-w-[560px]`}><thead><tr><th>Código</th><th>Descripción</th><th>Secuencia</th><th>Modificable</th><th>Acciones</th></tr></thead><tbody>
      {types.data.map((type) => <tr key={type.code}><td className="font-mono">{type.code}</td><td>{type.description.trim()}</td><td className="tabular-nums">{type.lastSequence}</td><td>{type.version === 1 ? 'Sí' : 'No'}</td><td className="flex flex-wrap gap-2">
        {canModify ? <Button type="button" variant="outline" className="min-h-11" onClick={() => { setEditing(type); setForm({ code: type.code, description: type.description.trim(), allowEdit: type.version === 1, order: String(type.displayOrder ?? 0) }) }}>Modificar</Button> : null}
        {canCancel ? <Button type="button" variant="outline" className="min-h-11 text-destructive" disabled={action.busy} onClick={() => { if (window.confirm(`¿Anular el tipo ${type.code}?`)) void action.run(() => cancelEntryType(type.code), `Tipo ${type.code} anulado.`, 'No se pudo anular el tipo.').then((ok) => { if (ok) refresh() }) }}>Anular</Button> : null}
      </td></tr>)}
    </tbody></table></div> : null}
  </Section>
}

// ---------------- 602 / 629 ----------------

const monthStatus = (status: number) => status === 0 ? 'Abierto' : status === 1 ? 'Cerrado' : `Estado ${status}`

export function PeriodMaintenancePanel({ changed }: { changed: () => void }) {
  const canCreate = useAccess(602, 'create')
  const canDelete = useAccess(602, 'cancel')
  const canClose = useAccess(629, 'create')
  const canReopen = useAccess(629, 'cancel')
  return canCreate || canDelete || canClose || canReopen
    ? <PeriodMaintenance changed={changed} canCreate={canCreate} canDelete={canDelete} canClose={canClose} canReopen={canReopen} /> : null
}

function PeriodMaintenance({ changed, canCreate, canDelete, canClose, canReopen }: { changed: () => void; canCreate: boolean; canDelete: boolean; canClose: boolean; canReopen: boolean }) {
  const [revision, setRevision] = useState(0)
  const load = useCallback((signal: AbortSignal) => getPeriodMonths(signal), [])
  const months = useAccountingRead(`period-months:${revision}`, load)
  const [number, setNumber] = useState('')
  const [start, setStart] = useState(() => rangoMes(new Date()).desde)
  const [preview, setPreview] = useState<PeriodMonth[] | null>(null)
  const action = useAction()
  const refresh = () => { setRevision((value) => value + 1); changed() }
  const groups = groupPeriods(months.data ?? [])
  const suggested = groups.length ? Math.max(...groups.map((group) => group.number)) + 1 : 1
  const valid = /^\d{1,4}$/.test(number || String(suggested)) && /^\d{4}-\d{2}-\d{2}$/.test(start)
  const periodNumber = Number(number || suggested)
  return <Section title="Períodos contables y cierre de mes" description="Procesar genera 12 meses consecutivos desde la fecha inicial. El cierre de mes se hace en orden.">
    {canCreate ? <form className="grid min-w-0 gap-3 sm:grid-cols-[1fr_1fr_auto_auto] sm:items-end" onSubmit={(event) => {
      event.preventDefault()
      if (!valid) { action.setError('Indica un número de período y una fecha inicial válidos.'); return }
      void action.run(async () => setPreview(await previewPeriod(periodNumber, start)), 'Revisa los meses antes de procesar.', 'No se pudo preparar el período.')
    }}>
      <Field label="Número de período"><input className={inputClass} inputMode="numeric" maxLength={4} value={number} placeholder={String(suggested)} onChange={(event) => { setNumber(event.target.value); setPreview(null) }} /></Field>
      <Field label="Fecha inicial"><input type="date" className={inputClass} value={start} onChange={(event) => { setStart(event.target.value); setPreview(null) }} /></Field>
      <Button type="submit" variant="outline" className="min-h-11" disabled={action.busy}>Ver meses</Button>
      <Button type="button" className="min-h-11" disabled={action.busy || !preview} onClick={() => void action.run(() => generatePeriod(periodNumber, start), `Período ${periodNumber} generado.`, 'No se pudo generar el período.').then((ok) => { if (ok) { setPreview(null); setNumber(''); refresh() } })}>Procesar</Button>
    </form> : null}
    {preview ? <ul className="grid gap-1 text-sm sm:grid-cols-3">{preview.map((month) => <li key={month.order}>{month.order}. {month.description} · {formatAccountingDate(month.startDate)} – {formatAccountingDate(month.endDate)}</li>)}</ul> : null}
    <Feedback error={action.error} notice={action.notice} />
    <ReadState loading={months.loading} error={months.error} retry={() => setRevision((value) => value + 1)} />
    <div className="space-y-4">{groups.map((group) => {
      const { nextToClose, lastClosed } = monthActions(group.months)
      return <section key={group.number} className="rounded-lg border border-border p-3" aria-label={`Período ${group.number}`}>
        <div className="flex flex-wrap items-center justify-between gap-2"><h3 className="font-medium">Período {group.number} · {group.months[0] ? formatAccountingDate(group.months[0].startDate) : ''} – {group.months.length ? formatAccountingDate(group.months[group.months.length - 1].endDate) : ''}</h3>
          <div className="flex flex-wrap gap-2">
            {canClose && nextToClose ? <Button type="button" variant="outline" className="min-h-11" disabled={action.busy} onClick={() => { if (window.confirm(`¿Cerrar ${nextToClose.description.trim()} del período ${group.number}?`)) void action.run(() => closeMonth(group.number, nextToClose.order), 'Mes cerrado.', 'No se pudo cerrar el mes.').then((ok) => { if (ok) refresh() }) }}>Cerrar {nextToClose.description.trim()}</Button> : null}
            {canReopen && lastClosed ? <Button type="button" variant="outline" className="min-h-11" disabled={action.busy} onClick={() => { if (window.confirm(`¿Reabrir ${lastClosed.description.trim()}?`)) void action.run(() => reopenMonth(group.number, lastClosed.order), 'Mes reabierto.', 'No se pudo reabrir el mes.').then((ok) => { if (ok) refresh() }) }}>Reabrir {lastClosed.description.trim()}</Button> : null}
            {canDelete ? <Button type="button" variant="outline" className="min-h-11 text-destructive" disabled={action.busy} onClick={() => { if (window.confirm(`¿Borrar el período ${group.number}?`)) void action.run(() => deletePeriod(group.number), `Período ${group.number} borrado.`, 'No se pudo borrar el período.').then((ok) => { if (ok) refresh() }) }}>Borrar</Button> : null}
          </div></div>
        <ul className="mt-2 grid gap-1 text-xs sm:grid-cols-3 lg:grid-cols-4">{group.months.map((month) => <li key={month.order} className={month.status === 1 ? 'text-muted-foreground' : ''}>{month.order}. {month.description.trim()} · {monthStatus(month.status)}</li>)}</ul>
      </section>
    })}</div>
  </Section>
}

// ---------------- 630 ----------------

export function ClosingPreviewPanel() {
  const [period, setPeriod] = useState('')
  const [selected, setSelected] = useState(0)
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => selected > 0 ? getClosingPreview(selected, signal) : Promise.resolve(null), [selected])
  const preview = useAccountingRead(`closing-preview:${selected}:${retry}`, load)
  return <Section title="Asientos de cierre" description="Vista previa del asiento «CIERRE CUENTAS NOMINALES» que generará el cierre fin de año (cuentas de grupo 4 en adelante).">
    <form className="flex flex-wrap items-end gap-3" onSubmit={(event) => { event.preventDefault(); if (/^\d{1,4}$/.test(period)) setSelected(Number(period)) }}>
      <Field label="Número de período"><input className={inputClass} inputMode="numeric" maxLength={4} value={period} onChange={(event) => setPeriod(event.target.value)} /></Field>
      <Button type="submit" variant="outline" className="min-h-11">Calcular</Button>
    </form>
    {selected > 0 ? <ReadState loading={preview.loading} error={preview.error} retry={() => setRetry((value) => value + 1)} /> : null}
    {preview.data ? <div className="space-y-3">
      {preview.data.blockers.length ? <ul className="list-disc space-y-1 rounded-lg border border-amber-300 bg-amber-50 p-3 pl-7 text-sm text-amber-950">{preview.data.blockers.map((text) => <li key={text}>{text}</li>)}</ul> : <p className="text-sm text-emerald-700">El período cumple las condiciones del procedimiento de cierre.</p>}
      <p className="text-sm">Fecha del asiento: {preview.data.endDate ? formatAccountingDate(preview.data.endDate) : '—'} · Cuenta de cierre: {preview.data.closingAccount || 'sin configurar'}</p>
      <div className="max-h-96 overflow-auto" role="region" aria-label="Renglones del asiento de cierre" tabIndex={0}><table className={`${tableClass} min-w-[560px]`}><thead><tr><th>Cuenta</th><th>Descripción</th><th className="text-right">Débito</th><th className="text-right">Crédito</th></tr></thead><tbody>
        {preview.data.lines.map((line, index) => <tr key={`${line.accountCode}:${index}`}><td className="font-mono text-xs">{line.accountCode || '—'}</td><td>{line.description}</td><td className="text-right tabular-nums">{formatearMonto(line.debit)}</td><td className="text-right tabular-nums">{formatearMonto(line.credit)}</td></tr>)}
      </tbody><tfoot className="font-semibold"><tr><td colSpan={2}>Totales</td><td className="text-right tabular-nums">{formatearMonto(preview.data.totalDebits)}</td><td className="text-right tabular-nums">{formatearMonto(preview.data.totalCredits)}</td></tr></tfoot></table></div>
    </div> : null}
  </Section>
}

// ---------------- 632 ----------------

export function OpeningBalancePanel({ changed }: { changed: () => void }) {
  const canPost = useAccess(632, 'create')
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => getOpeningBalance(signal), [])
  const balance = useAccountingRead(`opening-balance:${retry}`, load)
  const [date, setDate] = useState(() => `${new Date().getFullYear()}-01-01`)
  const [concept, setConcept] = useState('BALANCE INICIAL')
  const [confirmed, setConfirmed] = useState(false)
  const action = useAction()
  const data = balance.data
  const balanced = data ? data.totalDebits === data.totalCredits && data.totalDebits > 0 : false
  return <Section title="Posteo de balance inicial" description="Genera un asiento tipo BI con los débitos y créditos iniciales del catálogo.">
    <ReadState loading={balance.loading} error={balance.error} retry={() => setRetry((value) => value + 1)} />
    {data ? <>
      <p className="text-sm">{data.lines.length} cuentas con saldo inicial · Débitos {formatearMonto(data.totalDebits)} · Créditos {formatearMonto(data.totalCredits)}{data.existingOpeningEntries ? ` · Ya existe ${data.existingOpeningEntries} asiento BI activo` : ''}</p>
      {data.lines.length ? <div className="max-h-72 overflow-auto" role="region" aria-label="Saldos iniciales" tabIndex={0}><table className={`${tableClass} min-w-[520px]`}><thead><tr><th>Cuenta</th><th>Descripción</th><th className="text-right">Débito</th><th className="text-right">Crédito</th></tr></thead><tbody>{data.lines.map((line) => <tr key={line.accountCode}><td className="font-mono text-xs">{line.accountCode}</td><td>{line.description}</td><td className="text-right tabular-nums">{formatearMonto(line.debit)}</td><td className="text-right tabular-nums">{formatearMonto(line.credit)}</td></tr>)}</tbody></table></div>
        : <p className="text-sm text-muted-foreground">Ninguna cuenta tiene saldos iniciales. Regístralos en el catálogo de cuentas.</p>}
      {canPost && data.lines.length && !data.existingOpeningEntries ? <form className="grid gap-3 sm:grid-cols-2" onSubmit={(event) => {
        event.preventDefault()
        if (!balanced) { action.setError('Los saldos iniciales no cuadran.'); return }
        void action.run(async () => { const result = await postOpeningBalance(date, concept.trim()); setRetry((value) => value + 1); changed(); return result }, 'Balance inicial posteado.', 'No se pudo postear el balance inicial.')
      }}>
        <Field label="Fecha del asiento"><input type="date" className={inputClass} value={date} onChange={(event) => setDate(event.target.value)} /></Field>
        <Field label="Concepto"><input className={inputClass} maxLength={70} value={concept} onChange={(event) => setConcept(event.target.value)} /></Field>
        <label className="flex min-h-11 items-start gap-3 text-sm sm:col-span-2"><input type="checkbox" className="mt-1 size-4" checked={confirmed} onChange={(event) => setConfirmed(event.target.checked)} />Confirmo que deseo postear el balance inicial.</label>
        <Button type="submit" className="min-h-11 sm:w-fit" disabled={action.busy || !confirmed || !balanced}>{action.busy ? 'Posteando…' : 'Postear balance inicial'}</Button>
      </form> : null}
    </> : null}
    <Feedback error={action.error} notice={action.notice} />
  </Section>
}

// ---------------- 633 ----------------

export function PendingPostingsPanel() {
  const [range, setRange] = useState(() => { const value = rangoMes(new Date()); return { from: value.desde, to: value.hasta } })
  const [applied, setApplied] = useState(range)
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => getPendingPostings(applied.from, applied.to, signal), [applied])
  const rows = useAccountingRead(`pending-postings:${applied.from}:${applied.to}:${retry}`, load)
  return <Section title="Pase a contabilidad" description="Documentos activos sin asiento contable (pendientes de pase), agrupados por día y clase. El posteo automático sigue pendiente: las reglas de cuentas del legacy no pudieron reconstruirse.">
    <form className="flex flex-wrap items-end gap-3" onSubmit={(event) => { event.preventDefault(); if (range.from && range.to && range.from <= range.to) setApplied(range) }}>
      <Field label="Desde"><input type="date" className={inputClass} value={range.from} onChange={(event) => setRange({ ...range, from: event.target.value })} /></Field>
      <Field label="Hasta"><input type="date" className={inputClass} value={range.to} onChange={(event) => setRange({ ...range, to: event.target.value })} /></Field>
      <Button type="submit" variant="outline" className="min-h-11">Consultar</Button>
    </form>
    <ReadState loading={rows.loading} error={rows.error} retry={() => setRetry((value) => value + 1)} />
    {rows.data ? rows.data.length ? <div className="max-h-96 overflow-auto" role="region" aria-label="Documentos pendientes de pase" tabIndex={0}><table className={`${tableClass} min-w-[480px]`}><thead><tr><th>Fecha</th><th>Clase</th><th className="text-right">Documentos</th><th className="text-right">Monto</th></tr></thead><tbody>
      {rows.data.map((row) => <tr key={`${row.source}:${row.date}`}><td>{formatAccountingDate(row.date)}</td><td>{row.description}</td><td className="text-right tabular-nums">{row.documents}</td><td className="text-right tabular-nums">{formatearMonto(row.amount)}</td></tr>)}
    </tbody></table></div> : <p className="text-sm text-muted-foreground">No hay documentos pendientes de pase en el rango.</p> : null}
  </Section>
}

export type { AccountCatalog }
