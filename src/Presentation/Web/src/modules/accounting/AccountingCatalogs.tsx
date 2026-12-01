import { useCallback, useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { formatearMonto } from '@/Views/contabilidad/lib/formato'
import { formatAccountingDate as formatearFecha } from './accountingReadFormatting'
import { getAccountCatalog, getEntryTypeCatalog } from './accountingReadApi'
import { useAccountingRead } from './useAccountingRead'
import { Field, inputClass, panelClass, tableClass, ReadState, RawStatus } from './AccountingReadShared'

export function AccountCatalogPanel({ revision }: { revision: number }) {
  const [search, setSearch] = useState('')
  const [includeInactive, setIncludeInactive] = useState(false)
  const [filter, setFilter] = useState({ search: '', includeInactive: false })
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => getAccountCatalog(filter.search, filter.includeInactive, signal), [filter])
  const result = useAccountingRead(`catalog:${JSON.stringify(filter)}:${revision}:${retry}`, load)
  const submit = (event: FormEvent) => { event.preventDefault(); setFilter({ search: search.trim(), includeInactive }) }
  return <article className={panelClass} aria-labelledby="accounting-catalog-title">
    <h2 id="accounting-catalog-title" className="font-semibold">Catálogo de cuentas</h2>
    <p className="mt-1 text-sm text-muted-foreground">Cuentas, clasificación y saldos iniciales guardados.</p>
    <form onSubmit={submit} className="mt-4 flex flex-wrap items-end gap-3">
      <div className="min-w-0 flex-1 basis-52"><Field label="Buscar cuenta"><input className={inputClass} value={search} maxLength={70} onChange={(event) => setSearch(event.target.value)} placeholder="Código o descripción" /></Field></div>
      <label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" checked={includeInactive} onChange={(event) => setIncludeInactive(event.target.checked)} />Incluir inactivas</label>
      <Button type="submit" variant="outline" className="min-h-11">Buscar cuentas</Button>
    </form>
    <ReadState loading={result.loading} error={result.error} retry={() => setRetry((value) => value + 1)} />
    {result.data ? <><p className="mt-4 text-xs text-muted-foreground">{result.data.length} cuentas{filter.search ? ` · Búsqueda: ${filter.search}` : ''}</p><div className="mt-2 max-h-[28rem] overflow-auto" role="region" aria-label="Catálogo de cuentas completo" tabIndex={0}>
      <table className={`${tableClass} min-w-[850px]`}><thead><tr><th>Cuenta / descripción</th><th>Control</th><th>Tipo</th><th>Naturaleza</th><th>Grupo / nivel</th><th className="text-right">Débito inicial</th><th className="text-right">Crédito inicial</th><th>Estado / fecha</th></tr></thead><tbody>
        {result.data.map((account) => <tr key={account.code}><td><strong className="font-mono text-xs">{account.code}</strong><p className="mt-1 max-w-80 whitespace-normal [overflow-wrap:anywhere]">{account.description}</p></td><td className="font-mono text-xs">{account.parentCode || '—'}</td><td>{account.type}</td><td>{account.nature}</td><td>{account.group} / {account.level}</td><td className="whitespace-nowrap text-right tabular-nums">{formatearMonto(account.initialDebits)}</td><td className="whitespace-nowrap text-right tabular-nums">{formatearMonto(account.initialCredits)}</td><td><RawStatus value={account.rawStatus} /><p className="mt-2 text-xs text-muted-foreground">{formatearFecha(account.createdAt)}</p></td></tr>)}
      </tbody></table>
    </div>{!result.data.length ? <p className="py-6 text-sm text-muted-foreground">No hay cuentas para estos filtros.</p> : null}</> : null}
  </article>
}

export function EntryTypeCatalogPanel({ revision }: { revision: number }) {
  const [includeInactive, setIncludeInactive] = useState(false)
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => getEntryTypeCatalog(includeInactive, signal), [includeInactive])
  const result = useAccountingRead(`entry-types:${includeInactive}:${revision}:${retry}`, load)
  return <article className={panelClass} aria-labelledby="accounting-types-title">
    <h2 id="accounting-types-title" className="font-semibold">Tipos de transacción</h2>
    <p className="mt-1 text-sm text-muted-foreground">La secuencia mostrada está guardada; no reserva una nueva entrada.</p>
    <label className="mt-3 flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" checked={includeInactive} onChange={(event) => setIncludeInactive(event.target.checked)} />Incluir tipos inactivos</label>
    <ReadState loading={result.loading} error={result.error} retry={() => setRetry((value) => value + 1)} />
    {result.data ? <div className="mt-3 max-h-80 overflow-auto" role="region" aria-label="Tipos de transacción completos" tabIndex={0}><table className={`${tableClass} min-w-[560px]`}><thead><tr><th>Código / descripción</th><th>Última secuencia</th><th>Indicador (ver)</th><th>Orden</th><th>Estado</th></tr></thead><tbody>{result.data.map((type) => <tr key={type.code}><td><strong className="font-mono">{type.code}</strong><p className="mt-1">{type.description}</p></td><td className="tabular-nums">{type.lastSequence}</td><td>{type.version ?? '—'}</td><td>{type.displayOrder ?? '—'}</td><td><RawStatus value={type.rawStatus} /></td></tr>)}</tbody></table>{!result.data.length ? <p className="py-5 text-sm text-muted-foreground">No hay tipos para estos filtros.</p> : null}</div> : null}
  </article>
}
