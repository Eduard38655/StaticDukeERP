import { useCallback, useMemo, useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { SearchableSelect } from '@/components/ui/SearchableSelect'
import { rangoMes } from '@/Views/contabilidad/lib/fechas'
import { formatearMonto } from '@/Views/contabilidad/lib/formato'
import { formatAccountingDate as formatearFecha } from './accountingReadFormatting'
import { getJournalHistory, type JournalFilter } from './accountingReadApi'
import { useAccountingRead } from './useAccountingRead'
import { Field, inputClass, panelClass, tableClass, ReadState, RawStatus, PageControls } from './AccountingReadShared'
import { JournalDetailDialog } from './JournalDetailDialog'
import { journalFilterError } from './accountingReadFilters'

export function JournalHistory({ revision }: { revision: number }) {
  const [draft, setDraft] = useState<JournalFilter>(() => {
    const range = rangoMes(new Date())
    return { from: range.desde, to: range.hasta, number: '', reference: '', type: '', status: 'all', page: 1, pageSize: 25 }
  })
  const [filter, setFilter] = useState<JournalFilter>({ ...draft, number: undefined, reference: undefined, type: undefined })
  const [filterError, setFilterError] = useState('')
  const [selected, setSelected] = useState<string | null>(null)
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => getJournalHistory(filter, signal), [filter])
  const result = useAccountingRead(`history:${JSON.stringify(filter)}:${revision}:${retry}`, load)
  const types = useMemo(() => [...new Set([...(result.data?.items.map((item) => item.type) ?? []), ...(draft.type ? [draft.type] : [])])].sort().map((value) => ({ value, text: value })), [result.data, draft.type])
  const searchTypes = async (text: string) => {
    const term = text.trim()
    const matches = [{ value: '', text: 'Todos los tipos' }, ...types.filter((type) => type.text.toLocaleLowerCase().includes(term.toLocaleLowerCase()))]
    if (term && term.length <= 2 && !matches.some((type) => type.value === term)) return [...matches, { value: term, text: `Código ${term}` }]
    return matches
  }
  const submit = (event: FormEvent) => {
    event.preventDefault()
    const error = journalFilterError(draft)
    if (error) { setFilterError(error); return }
    setFilterError('')
    setSelected(null)
    setFilter({ ...draft, number: draft.number?.trim() || undefined, reference: draft.reference?.trim() || undefined, type: draft.type || undefined, page: 1 })
  }
  return <article className={panelClass} aria-labelledby="accounting-history-title">
    <h2 id="accounting-history-title" className="font-semibold">Entradas de diario</h2>
    <p className="mt-1 text-sm text-muted-foreground">Busca entradas y consulta su cabecera y renglones completos.</p>
    <form onSubmit={submit} className="mt-4 space-y-4">
      <div className="grid min-w-0 gap-3 sm:grid-cols-2 lg:grid-cols-3">
        <Field label="Desde"><input type="date" className={inputClass} value={draft.from} aria-invalid={Boolean(filterError)} aria-describedby={filterError ? 'accounting-history-filter-error' : undefined} onChange={(event) => setDraft({ ...draft, from: event.target.value })} /></Field>
        <Field label="Hasta"><input type="date" className={inputClass} value={draft.to} aria-invalid={Boolean(filterError)} aria-describedby={filterError ? 'accounting-history-filter-error' : undefined} onChange={(event) => setDraft({ ...draft, to: event.target.value })} /></Field>
        <Field label="Número de entrada"><input className={inputClass} value={draft.number ?? ''} maxLength={10} onChange={(event) => setDraft({ ...draft, number: event.target.value })} placeholder="Número o parte del número" /></Field>
        <Field label="Referencia"><input className={inputClass} value={draft.reference ?? ''} maxLength={15} onChange={(event) => setDraft({ ...draft, reference: event.target.value })} placeholder="Buscar referencia" /></Field>
        <div className="min-w-0 space-y-1.5"><span className="text-sm font-medium">Tipo de transacción</span><SearchableSelect label="Tipo de transacción del diario" placeholder="Todos los tipos" value={draft.type ?? ''} onChange={(type) => setDraft({ ...draft, type })} options={[{ value: '', text: 'Todos los tipos' }, ...types]} searchOptions={searchTypes} sheet={{ title: 'Tipo de transacción', searchPlaceholder: 'Busca o escribe un código de hasta 2 caracteres' }} /></div>
        <div className="min-w-0 space-y-1.5"><span className="text-sm font-medium">Estado</span><SearchableSelect label="Estado de las entradas" placeholder="Todos los estados" value={draft.status} onChange={(status) => setDraft({ ...draft, status: status as JournalFilter['status'] })} options={[{ value: 'all', text: 'Todos los estados' }, { value: 'active', text: 'Activas' }, { value: 'cancelled', text: 'Anuladas' }]} /></div>
      </div>
      {filterError ? <p id="accounting-history-filter-error" role="alert" className="text-sm text-destructive">{filterError}</p> : null}
      <Button type="submit" className="min-h-11">Consultar entradas</Button>
    </form>
    <p className="mt-4 text-xs text-muted-foreground">Rango consultado: {filter.from} a {filter.to}. Los cambios de filtros se aplican al consultar.</p>
    <ReadState loading={result.loading} error={result.error} retry={() => setRetry((value) => value + 1)} />
    {result.data ? <><div className="mt-3 overflow-x-auto" role="region" aria-label="Historial de entradas de diario" tabIndex={0}><table className={`${tableClass} min-w-[800px]`}><thead><tr><th>Número / fecha</th><th>Tipo / referencia</th><th>Concepto</th><th className="text-right">Débitos</th><th className="text-right">Créditos</th><th>Estado</th><th>Detalle</th></tr></thead><tbody>{result.data.items.map((entry) => <tr key={entry.number}><td><strong className="font-mono text-xs">{entry.number}</strong><p className="mt-1 text-xs text-muted-foreground">{formatearFecha(entry.date)}</p></td><td><strong>{entry.type}</strong><p className="mt-1 max-w-40 [overflow-wrap:anywhere]">{entry.reference}</p></td><td className="max-w-72 whitespace-normal [overflow-wrap:anywhere]">{entry.concept}</td><td className="whitespace-nowrap text-right tabular-nums">{formatearMonto(entry.debits)}</td><td className="whitespace-nowrap text-right tabular-nums">{formatearMonto(entry.credits)}</td><td><RawStatus value={entry.rawCancellationStatus} /><p className="mt-2 text-xs text-muted-foreground">Posteo: {entry.rawPostingStatus}</p></td><td><Button variant="outline" className="min-h-11" onClick={() => setSelected(entry.number)} aria-label={`Ver entrada ${entry.number}`}>Ver</Button></td></tr>)}</tbody></table></div>
      {!result.data.items.length ? <p className="py-6 text-sm text-muted-foreground">No hay entradas para estos filtros.</p> : null}
      <PageControls page={result.data.page} totalPages={result.data.totalPages} totalItems={result.data.totalItems} loading={result.loading} change={(page) => setFilter({ ...filter, page })} />
    </> : null}
    {selected ? <JournalDetailDialog key={selected} number={selected} close={() => setSelected(null)} /> : null}
  </article>
}
