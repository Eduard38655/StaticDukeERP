import { useCallback, useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { AppDialog } from '@/components/ui/AppDialog'
import { formatearMonto } from '@/Views/contabilidad/lib/formato'
import { formatAccountingDate as formatearFecha } from './accountingReadFormatting'
import { getFiscalCloses, type FiscalFilter, type FiscalClose } from './accountingReadApi'
import { useAccountingRead } from './useAccountingRead'
import { DisplayField, Field, inputClass, panelClass, tableClass, ReadState, RawStatus, PageControls } from './AccountingReadShared'
import { fiscalYearError } from './accountingReadFilters'

export function FiscalClosesPanel({ revision }: { revision: number }) {
  const [year, setYear] = useState('')
  const [includeCancelled, setIncludeCancelled] = useState(true)
  const [filter, setFilter] = useState<FiscalFilter>({ includeCancelled: true, page: 1, pageSize: 25 })
  const [filterError, setFilterError] = useState('')
  const [selected, setSelected] = useState<FiscalClose | null>(null)
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => getFiscalCloses(filter, signal), [filter])
  const result = useAccountingRead(`closes:${JSON.stringify(filter)}:${revision}:${retry}`, load)
  const submit = (event: FormEvent) => {
    event.preventDefault()
    const error = fiscalYearError(year)
    if (error) { setFilterError(error); return }
    setFilterError('')
    setSelected(null)
    setFilter({ year: year ? Number(year) : undefined, includeCancelled, page: 1, pageSize: 25 })
  }
  return <article className={panelClass} aria-labelledby="accounting-fiscal-title">
    <h2 id="accounting-fiscal-title" className="font-semibold">Cierres fiscales guardados</h2>
    <p className="mt-1 text-sm text-muted-foreground">Consulta los registros y sus importes almacenados.</p>
    <form onSubmit={submit} className="mt-4 flex flex-wrap items-end gap-3"><div className="w-full min-w-0 sm:w-44"><Field label="Año del cierre"><input className={inputClass} value={year} inputMode="numeric" maxLength={4} placeholder="Todos los años" aria-invalid={Boolean(filterError)} onChange={(event) => setYear(event.target.value)} /></Field></div><label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" checked={includeCancelled} onChange={(event) => setIncludeCancelled(event.target.checked)} />Incluir anulados</label><Button type="submit" variant="outline" className="min-h-11">Consultar cierres</Button></form>
    {filterError ? <p role="alert" className="mt-3 text-sm text-destructive">{filterError}</p> : null}
    <ReadState loading={result.loading} error={result.error} retry={() => setRetry((value) => value + 1)} />
    {result.data ? <><div className="mt-3 overflow-x-auto" role="region" aria-label="Cierres fiscales guardados" tabIndex={0}><table className={`${tableClass} min-w-[740px]`}><thead><tr><th>Año / ID</th><th>Entrada</th><th>Rango guardado</th><th className="text-right">Débitos</th><th className="text-right">Créditos</th><th className="text-right">Saldo final</th><th>Estado</th><th>Detalle</th></tr></thead><tbody>{result.data.items.map((close) => <tr key={close.id}><td><strong>{close.year}</strong><p className="text-xs text-muted-foreground">ID {close.id}</p></td><td className="font-mono text-xs">{close.entryNumber}</td><td className="text-xs">{formatearFecha(close.startDate)}<br />{formatearFecha(close.endDate)}</td><td className="whitespace-nowrap text-right tabular-nums">{formatearMonto(close.totalDebits)}</td><td className="whitespace-nowrap text-right tabular-nums">{formatearMonto(close.totalCredits)}</td><td className="whitespace-nowrap text-right tabular-nums">{formatearMonto(close.finalBalance)}</td><td><RawStatus value={close.rawStatus} /></td><td><Button variant="outline" className="min-h-11" onClick={() => setSelected(close)} aria-label={`Ver cierre ${close.id}`}>Ver</Button></td></tr>)}</tbody></table></div>{!result.data.items.length ? <p className="py-6 text-sm text-muted-foreground">No hay cierres para estos filtros.</p> : null}<PageControls page={result.data.page} totalPages={result.data.totalPages} totalItems={result.data.totalItems} loading={result.loading} change={(page) => setFilter({ ...filter, page })} /></> : null}
    {selected ? <AppDialog open size="lg" title={`Cierre fiscal ${selected.year} · ID ${selected.id}`} onClose={() => setSelected(null)} description="Valores guardados del cierre fiscal."><dl className="grid gap-4 sm:grid-cols-2"><DisplayField label="Año / ID" value={`${selected.year} / ${selected.id}`} /><DisplayField label="Entrada registrada" value={selected.entryNumber} /><DisplayField label="Desde" value={formatearFecha(selected.startDate)} /><DisplayField label="Hasta" value={formatearFecha(selected.endDate)} /><DisplayField label="Débitos" value={formatearMonto(selected.totalDebits)} /><DisplayField label="Créditos" value={formatearMonto(selected.totalCredits)} /><DisplayField label="Saldo final" value={formatearMonto(selected.finalBalance)} /><DisplayField label="Cuenta de cierre" value={selected.closingAccount} /><DisplayField label="Usuario registrado" value={selected.userId} /><DisplayField label="Fecha de registro" value={formatearFecha(selected.createdAt)} /><DisplayField label="Observaciones" value={selected.observations} /><DisplayField label="Estado" value={<RawStatus value={selected.rawStatus} />} />{selected.rawStatus !== 0 ? <><DisplayField label="Fecha de anulación" value={formatearFecha(selected.cancelledAt)} /><DisplayField label="Usuario de anulación" value={selected.cancelledBy} /><DisplayField label="Motivo de anulación" value={selected.cancellationReason} /></> : null}</dl></AppDialog> : null}
  </article>
}
