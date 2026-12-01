import { useCallback, useMemo, useState, type ReactNode } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Button } from '@/components/ui/button'
import { formatearMonto } from '@/Views/contabilidad/lib/formato'
import { rangoMes } from '@/Views/contabilidad/lib/fechas'
import { getCatalogReport, getJournalReport, type JournalReportFilter, type JournalDetail } from './accountingReadApi'
import { useAccountingRead } from './useAccountingRead'
import { journalFilterError } from './accountingReadFilters'
import { formatAccountingDate } from './accountingReadFormatting'
import { ReadState, tableClass } from './AccountingReadShared'
import './accountingPrint.css'

export default function AccountingPrintPage({ kind }: { kind: 'catalog' | 'journal' }) {
  return kind === 'catalog' ? <CatalogPrintPage /> : <JournalPrintPage />
}

function PrintShell({ title, printable, landscape = false, children }: { title: string; printable: boolean; landscape?: boolean; children: ReactNode }) {
  return <section className={`accounting-report-page mx-auto min-w-0 space-y-4 ${landscape ? 'max-w-6xl' : 'max-w-4xl'}`}>
    <div className="flex flex-wrap items-center justify-between gap-3 print:hidden"><Link to="/contabilidad" className="inline-flex min-h-11 items-center rounded-lg border border-border px-4 text-sm">Volver a contabilidad</Link><Button className="min-h-11" disabled={!printable} onClick={() => window.print()}>Imprimir / Guardar PDF</Button></div>
    <h1 className="text-xl font-semibold print:hidden">{title}</h1>
    {children}
    <style>{`@media print { @page { size: letter ${landscape ? 'landscape' : 'portrait'}; margin: 10mm; } }`}</style>
  </section>
}

/** CONREPCATALOGO: código sangrado por nivel (MTab = espacios × NivCue), tipo C/A, control, nivel, naturaleza DEB/CRE, grupo y «NULO». */
function CatalogPrintPage() {
  const [params] = useSearchParams()
  const search = params.get('search')?.trim() ?? ''
  const includeInactive = params.get('includeInactive') === 'true'
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => search.length > 70 ? Promise.reject(new Error('La búsqueda admite hasta 70 caracteres.')) : getCatalogReport(search, includeInactive, signal), [search, includeInactive])
  const result = useAccountingRead(`catalog-report:${search}:${includeInactive}:${retry}`, load)
  return <PrintShell title="Catálogo de cuentas · Impresión" landscape printable={Boolean(result.data) && !result.loading && !result.error}>
    <div className="print:hidden"><ReadState loading={result.loading} error={result.error} retry={() => setRetry((value) => value + 1)} /></div>
    {result.data ? <article className="accounting-print-document rounded-xl border border-border bg-white p-4 text-slate-950 sm:p-6"><header className="mb-5 border-b border-slate-300 pb-4"><p className="text-xs uppercase tracking-wide">DukeERP · Contabilidad</p><h2 className="mt-1 text-xl font-bold">Catálogo de cuentas</h2><p className="mt-2 text-sm">{search ? `Filtro: ${search} · ` : ''}{includeInactive ? 'Incluye cuentas inactivas' : 'Cuentas activas'} · {result.data.length} cuentas</p></header>
      <div className="overflow-x-auto"><table className={`${tableClass} min-w-[760px]`}><thead><tr><th>Cuenta</th><th>Descripción</th><th>Control</th><th>Nivel</th><th>Grupo</th><th>Tipo</th><th>Naturaleza</th>{includeInactive ? <th>Estado</th> : null}</tr></thead><tbody>{result.data.map((account) => <tr key={account.code}><td className="font-mono text-xs" style={{ paddingLeft: `${Math.max(0, account.level - 1) * 0.75 + 0.5}rem` }}>{account.code}</td><td className={`max-w-96 whitespace-normal [overflow-wrap:anywhere] ${account.type === 1 ? 'font-semibold' : ''}`}>{account.description}</td><td className="font-mono text-xs">{account.parentCode || '—'}</td><td>{account.level}</td><td>{account.group}</td><td>{account.type === 1 ? 'C' : account.type === 2 ? 'A' : account.type}</td><td>{account.nature === 1 ? 'DEB' : account.nature === 2 ? 'CRE' : account.nature}</td>{includeInactive ? <td>{account.rawStatus === 0 ? 'Activa' : account.rawStatus === 1 ? 'NULO' : `Estado ${account.rawStatus}`}</td> : null}</tr>)}</tbody></table></div>
      {!result.data.length ? <p className="py-6 text-sm">No hay cuentas para estos filtros.</p> : null}
    </article> : null}
  </PrintShell>
}

function JournalPrintPage() {
  const [params] = useSearchParams()
  const filter = useMemo<JournalReportFilter>(() => {
    const range = rangoMes(new Date())
    return { from: params.get('from') ?? range.desde, to: params.get('to') ?? range.hasta,
      number: params.get('number') || undefined, reference: params.get('reference') || undefined,
      type: params.get('type') || undefined, status: (params.get('status') ?? 'all') as JournalReportFilter['status'] }
  }, [params])
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => {
    const error = journalFilterError(filter)
    if (error) return Promise.reject(new Error(error))
    if ((filter.number?.length ?? 0) > 10 || (filter.reference?.length ?? 0) > 15 || (filter.type?.length ?? 0) > 2 || !['all', 'active', 'cancelled'].includes(filter.status)) return Promise.reject(new Error('Revisa el número, referencia, tipo y estado del reporte.'))
    return getJournalReport(filter, signal)
  }, [filter])
  const result = useAccountingRead(`journal-report:${JSON.stringify(filter)}:${retry}`, load)
  return <PrintShell title="Diario general · Impresión" printable={Boolean(result.data) && !result.loading && !result.error}>
    <p className="text-sm text-muted-foreground print:hidden">Máximo 50 entradas. Si supera el límite o los datos cambian durante la consulta, vuelve a contabilidad y ajusta los filtros antes de intentarlo de nuevo.</p>
    <div className="print:hidden"><ReadState loading={result.loading} error={result.error} retry={() => setRetry((value) => value + 1)} /></div>
    {result.data ? <article className="accounting-print-document rounded-xl border border-border bg-white p-4 text-slate-950 sm:p-6"><header className="mb-5 border-b border-slate-300 pb-4"><p className="text-xs uppercase tracking-wide">DukeERP · Contabilidad</p><h2 className="mt-1 text-xl font-bold">Diario general</h2><p className="mt-2 text-sm">Desde {formatAccountingDate(result.data.from)} hasta {formatAccountingDate(result.data.to)} · {result.data.documents.length} entradas</p><p className="mt-1 text-xs">{filter.number ? `Número: ${filter.number} · ` : ''}{filter.reference ? `Referencia: ${filter.reference} · ` : ''}{filter.type ? `Tipo: ${filter.type} · ` : ''}Estado: {filter.status === 'all' ? 'todos' : filter.status === 'active' ? 'activas' : 'anuladas'}</p><p className="mt-1 text-xs">Generado: {new Date(result.data.generatedAt).toLocaleString('es-DO')}</p></header>
      <div className="space-y-6">{result.data.documents.map((document, index) => <JournalPrintDocument key={`${document.header.number}:${index}`} document={document} />)}</div>
      {!result.data.documents.length ? <p className="py-6 text-sm">No hay entradas para estos filtros.</p> : null}
      <footer className="mt-6 border-t-2 border-slate-600 pt-4"><h3 className="font-bold">Totales generales · Entradas activas</h3><p className="mt-1 text-xs">Suma de los renglones de las entradas activas del reporte. Las anuladas se presentan sin contribuir a estos totales.</p><dl className="mt-3 flex flex-wrap justify-end gap-8 text-right"><div><dt className="text-xs">Débitos</dt><dd className="font-bold tabular-nums">{formatearMonto(result.data.totalDebits)}</dd></div><div><dt className="text-xs">Créditos</dt><dd className="font-bold tabular-nums">{formatearMonto(result.data.totalCredits)}</dd></div></dl></footer>
    </article> : null}
  </PrintShell>
}

function JournalPrintDocument({ document }: { document: JournalDetail }) {
  const header = document.header
  return <section className="accounting-print-entry min-w-0 border-b border-slate-300 pb-5"><header className="space-y-1 text-sm [overflow-wrap:anywhere]"><h3 className="font-bold">{header.type} · {header.number} · {formatAccountingDate(header.date)}</h3><p>Referencia: {header.reference || '—'}</p><p>{header.concept}</p>{document.concept2 ? <p>{document.concept2}</p> : null}{document.concept3 ? <p>{document.concept3}</p> : null}{header.rawCancellationStatus !== 0 ? <p className="font-bold">{header.rawCancellationStatus === 1 ? 'ENTRADA ANULADA' : `ESTADO ${header.rawCancellationStatus}`}</p> : null}</header>
    {document.warnings.length ? <ul className="my-3 list-disc space-y-1 border border-amber-400 bg-amber-50 p-3 pl-7 text-xs text-amber-950">{document.warnings.map((warning, index) => <li key={index}>{warning}</li>)}</ul> : null}
    <div className="mt-3 overflow-x-auto"><table className={`${tableClass} min-w-[500px]`}><thead><tr><th>Cuenta / descripción</th><th className="text-right">Débito</th><th className="text-right">Crédito</th></tr></thead><tbody>{document.lines.map((line, index) => <tr key={`${line.id}:${index}`}><td><span className="font-mono text-xs">{line.accountCode}</span><p className="whitespace-normal [overflow-wrap:anywhere]">{line.accountDescription ?? 'Descripción no disponible'}</p></td><td className="whitespace-nowrap text-right tabular-nums">{formatearMonto(line.debit)}</td><td className="whitespace-nowrap text-right tabular-nums">{formatearMonto(line.credit)}</td></tr>)}</tbody><tfoot className="border-t border-slate-400 text-xs"><tr><td>Totales de renglones</td><td className="text-right tabular-nums">{formatearMonto(document.detailDebits)}</td><td className="text-right tabular-nums">{formatearMonto(document.detailCredits)}</td></tr><tr><td>Totales guardados de cabecera</td><td className="text-right tabular-nums">{formatearMonto(header.debits)}</td><td className="text-right tabular-nums">{formatearMonto(header.credits)}</td></tr></tfoot></table></div>
  </section>
}
