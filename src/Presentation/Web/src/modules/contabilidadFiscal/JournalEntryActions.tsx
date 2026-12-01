import { useEffect, useRef, useState, type FormEvent } from 'react'
import { AppDialog } from '@/components/ui/AppDialog'
import { Button } from '@/components/ui/button'
import { SearchableSelect } from '@/components/ui/SearchableSelect'
import { ErrorApi } from '@/lib/http'
import { useAccess } from '@/modules/security/useAccess'
import { obtenerCuentas } from '@/Views/contabilidad/api/servicios'
import type { Cuenta } from '@/Views/contabilidad/api/tipos'
import type { JournalDetail } from '@/modules/accounting/accountingReadApi'
import { Field, inputClass } from '@/modules/accounting/AccountingReadShared'
import { cancelJournalEntry, centsText, lineTotals, updateJournalEntry, validateJournalEdit, type EditableLine, type JournalEditInput } from './journalOperations'

const message = (reason: unknown, fallback: string) => reason instanceof ErrorApi || reason instanceof Error ? reason.message : fallback

/** Botones Modificar / Anular del detalle de una entrada (626). Solo para asientos activos. */
export function JournalEntryActions({ detail, changed }: { detail: JournalDetail; changed: () => void }) {
  const canModify = useAccess(626, 'modify')
  const canCancel = useAccess(626, 'cancel')
  const canLoadAccounts = useAccess(600)
  const [mode, setMode] = useState<'edit' | 'cancel' | null>(null)
  // Se recarga el detalle al cerrar el diálogo, para conservar el mensaje de éxito mientras está abierto.
  const dirty = useRef(false)
  const close = () => { setMode(null); if (dirty.current) { dirty.current = false; changed() } }
  const saved = () => { dirty.current = true }
  if (detail.header.rawCancellationStatus !== 0 || (!canModify && !canCancel)) return null
  return <div className="flex flex-wrap gap-2">
    {canModify && canLoadAccounts ? <Button type="button" variant="outline" className="min-h-11" onClick={() => setMode('edit')}>Modificar asiento</Button> : null}
    {canCancel ? <Button type="button" variant="outline" className="min-h-11 text-destructive" onClick={() => setMode('cancel')}>Anular asiento</Button> : null}
    {mode === 'edit' ? <JournalEditDialog detail={detail} close={close} saved={saved} /> : null}
    {mode === 'cancel' ? <JournalCancelDialog number={detail.header.number} close={close} saved={saved} /> : null}
  </div>
}

function initialInput(detail: JournalDetail): JournalEditInput {
  return {
    date: detail.header.date.slice(0, 10), reference: detail.header.reference, concept: detail.header.concept,
    concept2: detail.concept2 ?? '', concept3: detail.concept3 ?? '', ncf: detail.ncf,
    lines: [...detail.lines].sort((a, b) => a.order - b.order).map((line) => ({
      account: line.accountCode, debit: line.debit ? line.debit.toFixed(2) : '', credit: line.credit ? line.credit.toFixed(2) : '',
    })),
  }
}

function JournalEditDialog({ detail, close, saved }: { detail: JournalDetail; close: () => void; saved: () => void }) {
  const [input, setInput] = useState<JournalEditInput>(() => initialInput(detail))
  const [accounts, setAccounts] = useState<Cuenta[]>([])
  const [loadError, setLoadError] = useState('')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [done, setDone] = useState(false)
  useEffect(() => {
    let active = true
    obtenerCuentas().then((rows) => { if (active) setAccounts(rows) })
      .catch((reason) => { if (active) setLoadError(message(reason, 'No se pudieron cargar las cuentas.')) })
    return () => { active = false }
  }, [])
  const options = [
    ...accounts.map((account) => ({ value: account.codigo, text: `${account.codigo} · ${account.descripcion.trim()}` })),
    ...input.lines.filter((line) => line.account && !accounts.some((account) => account.codigo === line.account)).map((line) => ({ value: line.account, text: line.account })),
  ]
  const totals = lineTotals(input.lines)
  const setLine = (index: number, patch: Partial<EditableLine>) => setInput((current) => ({ ...current, lines: current.lines.map((line, row) => row === index ? { ...line, ...patch } : line) }))
  const submit = async (event: FormEvent) => {
    event.preventDefault()
    if (saving || done) return
    const invalid = validateJournalEdit(input)
    if (invalid) { setError(invalid); return }
    setSaving(true); setError('')
    try { await updateJournalEntry(detail.header.number, input); setDone(true); saved() }
    catch (reason) { setError(message(reason, 'No se pudo modificar el asiento.')) }
    finally { setSaving(false) }
  }
  return <AppDialog open size="xl" title={`Modificar asiento ${detail.header.number}`} description={`Tipo ${detail.header.type}. El tipo y el número no cambian.`} closeDisabled={saving} onClose={close}
    footer={<><Button type="button" variant="outline" className="min-h-11" disabled={saving} onClick={close}>{done ? 'Cerrar' : 'Cancelar'}</Button><Button type="submit" form="journal-edit-form" className="min-h-11" disabled={saving || done || Boolean(loadError)}>{saving ? 'Guardando…' : done ? 'Cambios guardados' : 'Guardar cambios'}</Button></>}>
    {loadError ? <p role="alert" className="text-sm text-destructive">{loadError}</p> : null}
    <form id="journal-edit-form" onSubmit={submit} className="space-y-4">
      {done ? <p role="status" className="rounded-lg border border-emerald-300 bg-emerald-50 p-3 text-sm text-emerald-900">Asiento {detail.header.number} modificado.</p> : null}
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
        <Field label="Fecha"><input type="date" className={inputClass} value={input.date} onChange={(event) => setInput({ ...input, date: event.target.value })} /></Field>
        <Field label="Referencia"><input className={inputClass} maxLength={15} value={input.reference} onChange={(event) => setInput({ ...input, reference: event.target.value })} /></Field>
        <Field label="NCF"><input className={inputClass} maxLength={19} value={input.ncf} onChange={(event) => setInput({ ...input, ncf: event.target.value })} /></Field>
        <div className="sm:col-span-2 lg:col-span-3"><Field label="Concepto"><input className={inputClass} maxLength={70} value={input.concept} onChange={(event) => setInput({ ...input, concept: event.target.value })} /></Field></div>
        <Field label="Concepto adicional 2"><input className={inputClass} maxLength={100} value={input.concept2} onChange={(event) => setInput({ ...input, concept2: event.target.value })} /></Field>
        <Field label="Concepto adicional 3"><input className={inputClass} maxLength={100} value={input.concept3} onChange={(event) => setInput({ ...input, concept3: event.target.value })} /></Field>
      </div>
      <div className="flex flex-wrap items-center justify-between gap-2"><h3 className="font-semibold">Renglones</h3><Button type="button" variant="outline" className="min-h-11" onClick={() => setInput({ ...input, lines: [...input.lines, { account: '', debit: '', credit: '' }] })}>Agregar renglón</Button></div>
      {input.lines.map((line, index) => <div key={index} className="grid min-w-0 gap-3 rounded-lg border border-border p-3 sm:grid-cols-2 lg:grid-cols-[minmax(15rem,2fr)_1fr_1fr_auto] lg:items-end">
        <div className="min-w-0 space-y-1.5 sm:col-span-2 lg:col-span-1"><span className="text-sm font-medium">Cuenta · renglón {index + 1}</span><SearchableSelect label={`Cuenta del renglón ${index + 1}`} value={line.account} options={options} placeholder="Buscar cuenta" onChange={(value) => setLine(index, { account: value })} sheet={{ title: 'Seleccionar cuenta', searchPlaceholder: 'Buscar código o descripción', touch: true }} /></div>
        <Field label="Débito"><input className={inputClass} inputMode="decimal" aria-label={`Débito renglón ${index + 1}`} value={line.debit} onChange={(event) => setLine(index, { debit: event.target.value })} /></Field>
        <Field label="Crédito"><input className={inputClass} inputMode="decimal" aria-label={`Crédito renglón ${index + 1}`} value={line.credit} onChange={(event) => setLine(index, { credit: event.target.value })} /></Field>
        <Button type="button" variant="outline" className="min-h-11" disabled={input.lines.length <= 1} onClick={() => setInput({ ...input, lines: input.lines.filter((_, row) => row !== index) })}>Quitar</Button>
      </div>)}
      <p className="rounded-lg bg-muted/50 p-3 text-sm" aria-live="polite">Débitos <strong className="tabular-nums">{centsText(totals.debits)}</strong> · Créditos <strong className="tabular-nums">{centsText(totals.credits)}</strong> · {totals.invalid ? 'Revisa los importes.' : totals.debits === totals.credits && totals.debits > 0n ? 'Balanceado.' : 'No cuadra.'}</p>
      {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
    </form>
  </AppDialog>
}

function JournalCancelDialog({ number, close, saved }: { number: string; close: () => void; saved: () => void }) {
  const [reason, setReason] = useState('')
  const [confirmed, setConfirmed] = useState(false)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [done, setDone] = useState(false)
  const submit = async (event: FormEvent) => {
    event.preventDefault()
    if (saving || done) return
    if (!reason.trim() || reason.trim().length > 70) { setError('Indica el motivo (máximo 70 caracteres).'); return }
    setSaving(true); setError('')
    try { await cancelJournalEntry(number, reason); setDone(true); saved() }
    catch (failure) { setError(message(failure, 'No se pudo anular el asiento.')) }
    finally { setSaving(false) }
  }
  return <AppDialog open size="md" tone="danger" title={`Anular asiento ${number}`} description="La anulación conserva el asiento y sus renglones, marcándolo como nulo." closeDisabled={saving} onClose={close}
    footer={<><Button type="button" variant="outline" className="min-h-11" disabled={saving} onClick={close}>{done ? 'Cerrar' : 'Volver'}</Button><Button type="submit" form="journal-cancel-form" className="min-h-11" disabled={saving || done || !confirmed}>{saving ? 'Anulando…' : done ? 'Asiento anulado' : 'Anular asiento'}</Button></>}>
    <form id="journal-cancel-form" onSubmit={submit} className="space-y-4">
      {done ? <p role="status" className="rounded-lg border border-emerald-300 bg-emerald-50 p-3 text-sm text-emerald-900">Asiento {number} anulado.</p> : null}
      <Field label="Motivo de anulación"><input className={inputClass} maxLength={70} value={reason} onChange={(event) => setReason(event.target.value)} /></Field>
      <label className="flex min-h-11 items-start gap-3 text-sm"><input type="checkbox" className="mt-1 size-4" checked={confirmed} onChange={(event) => setConfirmed(event.target.checked)} />Confirmo que deseo anular este asiento.</label>
      {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
    </form>
  </AppDialog>
}
