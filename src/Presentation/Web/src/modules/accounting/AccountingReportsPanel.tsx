import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { useAccess } from '@/modules/security/useAccess'
import { Button } from '@/components/ui/button'
import { SearchableSelect } from '@/components/ui/SearchableSelect'
import { rangoMes } from '@/Views/contabilidad/lib/fechas'
import { Field, inputClass, panelClass } from './AccountingReadShared'
import { journalFilterError } from './accountingReadFilters'
import type { JournalReportFilter } from './accountingReadApi'

export function AccountingReportsPanel() {
  const catalogAllowed = useAccess(651, 'print')
  const journalAllowed = useAccess(654, 'print')
  const navigate = useNavigate()
  const [search, setSearch] = useState('')
  const [includeInactive, setIncludeInactive] = useState(false)
  const [filter, setFilter] = useState<JournalReportFilter>(() => {
    const range = rangoMes(new Date())
    return { from: range.desde, to: range.hasta, number: '', reference: '', type: '', status: 'all' }
  })
  const [error, setError] = useState('')
  const printCatalog = (event: FormEvent) => {
    event.preventDefault()
    navigate(`/contabilidad/reportes/catalogo/imprimir?${new URLSearchParams({ search: search.trim(), includeInactive: String(includeInactive) })}`)
  }
  const printJournal = (event: FormEvent) => {
    event.preventDefault()
    const invalid = journalFilterError(filter)
    if (invalid) { setError(invalid); return }
    setError('')
    const params = new URLSearchParams({ from: filter.from, to: filter.to, status: filter.status })
    if (filter.number?.trim()) params.set('number', filter.number.trim())
    if (filter.reference?.trim()) params.set('reference', filter.reference.trim())
    if (filter.type?.trim()) params.set('type', filter.type.trim())
    navigate(`/contabilidad/reportes/diario/imprimir?${params}`)
  }
  if (!catalogAllowed && !journalAllowed) return null
  return <article className={panelClass} aria-labelledby="accounting-reports-title"><h2 id="accounting-reports-title" className="font-semibold">Reportes contables</h2><p className="mt-1 text-sm text-muted-foreground">Abre el documento autorizado para imprimir o guardar como PDF.</p><div className="mt-5 grid min-w-0 gap-6 xl:grid-cols-2">
    {catalogAllowed ? <form onSubmit={printCatalog} className="min-w-0 space-y-3 rounded-lg border border-border p-4"><h3 className="font-medium">Catálogo de cuentas</h3><Field label="Filtrar cuentas del reporte"><input value={search} maxLength={70} onChange={(event) => setSearch(event.target.value)} className={inputClass} placeholder="Código o descripción" /></Field><label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" checked={includeInactive} onChange={(event) => setIncludeInactive(event.target.checked)} />Incluir cuentas inactivas</label><Button type="submit" className="min-h-11">Abrir catálogo para imprimir</Button></form> : null}
    {journalAllowed ? <form onSubmit={printJournal} className="min-w-0 space-y-3 rounded-lg border border-border p-4"><h3 className="font-medium">Diario general</h3><p className="text-xs text-muted-foreground">Máximo 50 entradas por reporte. Reduce el rango o filtra por número, referencia o tipo si supera ese límite. Los totales generales excluyen entradas anuladas.</p><div className="grid min-w-0 gap-3 sm:grid-cols-2">
      <Field label="Desde (reporte)"><input type="date" value={filter.from} onChange={(event) => setFilter({ ...filter, from: event.target.value })} className={inputClass} /></Field><Field label="Hasta (reporte)"><input type="date" value={filter.to} onChange={(event) => setFilter({ ...filter, to: event.target.value })} className={inputClass} /></Field>
      <Field label="Número (reporte)"><input value={filter.number ?? ''} maxLength={10} onChange={(event) => setFilter({ ...filter, number: event.target.value })} className={inputClass} /></Field><Field label="Referencia (reporte)"><input value={filter.reference ?? ''} maxLength={15} onChange={(event) => setFilter({ ...filter, reference: event.target.value })} className={inputClass} /></Field>
      <div className="min-w-0 space-y-1.5"><span className="text-sm font-medium">Tipo (reporte)</span><SearchableSelect label="Tipo de transacción del reporte" placeholder="Todos los tipos" value={filter.type ?? ''} onChange={(type) => setFilter({ ...filter, type })} options={[{ value: '', text: 'Todos los tipos' }, ...(filter.type ? [{ value: filter.type, text: filter.type }] : [])]} searchOptions={async (text) => [{ value: '', text: 'Todos los tipos' }, ...(text.trim() && text.trim().length <= 2 ? [{ value: text.trim(), text: `Código ${text.trim()}` }] : [])]} sheet={{ title: 'Tipo de transacción', searchPlaceholder: 'Escribe un código de hasta 2 caracteres' }} /></div>
      <div className="min-w-0 space-y-1.5"><span className="text-sm font-medium">Estado (reporte)</span><SearchableSelect label="Estado de entradas del reporte" placeholder="Todos los estados" value={filter.status} onChange={(status) => setFilter({ ...filter, status: status as JournalReportFilter['status'] })} options={[{ value: 'all', text: 'Todos los estados' }, { value: 'active', text: 'Activas' }, { value: 'cancelled', text: 'Anuladas' }]} /></div>
    </div>{error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}<Button type="submit" className="min-h-11">Abrir diario para imprimir</Button></form> : null}
  </div></article>
}
