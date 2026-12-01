import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { Button } from '@/components/ui/button'
import { SearchableSelect } from '@/components/ui/SearchableSelect'
import { useAccess } from '@/modules/security/useAccess'
import { rangoMes } from '@/Views/contabilidad/lib/fechas'
import { Field, inputClass, panelClass } from '@/modules/accounting/AccountingReadShared'
import { journalFilterError } from '@/modules/accounting/accountingReadFilters'
import { ledgerFilterError, ledgerFilterToParams, type LedgerFilter } from './ledgerReportsApi'

type Kind = 'balanza' | 'mayor' | 'actividad'
const codes: Record<Kind, number> = { balanza: 652, mayor: 653, actividad: 655 }
const labels: Record<Kind, string> = { balanza: 'Balanza de comprobación', mayor: 'Mayor general', actividad: 'Actividad de cuentas' }

/** 652/653/655 y diario 654 completo (sin tope de 50 entradas). */
export function LedgerReportsPanel() {
  const balanza = useAccess(652, 'print')
  const mayor = useAccess(653, 'print')
  const actividad = useAccess(655, 'print')
  const diario = useAccess(654, 'print')
  const allowed: Record<Kind, boolean> = { balanza, mayor, actividad }
  const kinds = (Object.keys(codes) as Kind[]).filter((kind) => allowed[kind])
  const navigate = useNavigate()
  const [kind, setKind] = useState<Kind>(kinds[0] ?? 'balanza')
  const [filter, setFilter] = useState<LedgerFilter>(() => { const range = rangoMes(new Date()); return { from: range.desde, to: range.hasta } })
  const [journalRange, setJournalRange] = useState(() => { const range = rangoMes(new Date()); return { from: range.desde, to: range.hasta } })
  const [error, setError] = useState('')
  if (!kinds.length && !diario) return null
  const open = (event: FormEvent) => {
    event.preventDefault()
    const invalid = ledgerFilterError(filter)
    if (invalid) { setError(invalid); return }
    setError('')
    navigate(`/contabilidad/reportes/${kind}/imprimir?${ledgerFilterToParams(kind === 'actividad' ? filter : { ...filter, summary: false })}`)
  }
  const openJournal = (event: FormEvent) => {
    event.preventDefault()
    const invalid = journalFilterError({ ...journalRange, status: 'all' })
    if (invalid) { setError(invalid); return }
    navigate(`/contabilidad/reportes/diario-completo/imprimir?${new URLSearchParams({ ...journalRange, status: 'all' })}`)
  }
  return <article className={panelClass} aria-labelledby="ledger-reports-title"><h2 id="ledger-reports-title" className="font-semibold">Balanza, mayor y actividad</h2>
    {kinds.length ? <form onSubmit={open} className="mt-4 grid min-w-0 gap-3 sm:grid-cols-2 lg:grid-cols-3">
      <div className="space-y-1.5"><span className="text-sm font-medium">Reporte</span><SearchableSelect label="Reporte contable" value={kind} placeholder="Reporte" options={kinds.map((item) => ({ value: item, text: labels[item] }))} onChange={(value) => setKind(value as Kind)} /></div>
      <Field label="Desde"><input type="date" className={inputClass} value={filter.from} onChange={(event) => setFilter({ ...filter, from: event.target.value })} /></Field>
      <Field label="Hasta"><input type="date" className={inputClass} value={filter.to} onChange={(event) => setFilter({ ...filter, to: event.target.value })} /></Field>
      <Field label="Cuenta inicial (opcional)"><input className={inputClass} maxLength={25} value={filter.accountFrom ?? ''} onChange={(event) => setFilter({ ...filter, accountFrom: event.target.value.trim() || undefined })} /></Field>
      <Field label="Cuenta final (opcional)"><input className={inputClass} maxLength={25} value={filter.accountTo ?? ''} onChange={(event) => setFilter({ ...filter, accountTo: event.target.value.trim() || undefined })} /></Field>
      {kind === 'balanza' ? <Field label="Hasta nivel (opcional)"><input className={inputClass} inputMode="numeric" maxLength={2} value={filter.level ?? ''} onChange={(event) => setFilter({ ...filter, level: Number(event.target.value) || undefined })} /></Field> : null}
      {kind === 'actividad' ? <label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" checked={Boolean(filter.summary)} onChange={(event) => setFilter({ ...filter, summary: event.target.checked })} />Resumida (una línea por cuenta)</label> : null}
      <label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" checked={Boolean(filter.includeZero)} onChange={(event) => setFilter({ ...filter, includeZero: event.target.checked })} />Incluir cuentas sin saldo ni movimiento</label>
      <Button type="submit" className="min-h-11 sm:col-span-2 lg:col-span-3 sm:w-fit">Abrir {labels[kind].toLowerCase()} para imprimir</Button>
    </form> : null}
    {diario ? <form onSubmit={openJournal} className="mt-6 grid min-w-0 gap-3 border-t border-border pt-4 sm:grid-cols-[1fr_1fr_auto] sm:items-end">
      <p className="text-sm text-muted-foreground sm:col-span-3">Diario general completo: carga todas las entradas del rango por páginas (sin el tope de 50).</p>
      <Field label="Desde (diario)"><input type="date" className={inputClass} value={journalRange.from} onChange={(event) => setJournalRange({ ...journalRange, from: event.target.value })} /></Field>
      <Field label="Hasta (diario)"><input type="date" className={inputClass} value={journalRange.to} onChange={(event) => setJournalRange({ ...journalRange, to: event.target.value })} /></Field>
      <Button type="submit" variant="outline" className="min-h-11">Abrir diario completo</Button>
    </form> : null}
    {error ? <p role="alert" className="mt-3 text-sm text-destructive">{error}</p> : null}
  </article>
}
