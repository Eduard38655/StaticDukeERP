import { useCallback, useMemo, useState, type ReactNode } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Button } from '@/components/ui/button'
import { formatearMonto } from '@/Views/contabilidad/lib/formato'
import { rangoMes } from '@/Views/contabilidad/lib/fechas'
import { useAccountingRead } from '@/modules/accounting/useAccountingRead'
import { ReadState, tableClass } from '@/modules/accounting/AccountingReadShared'
import { formatAccountingDate } from '@/modules/accounting/accountingReadFormatting'
import { journalFilterError } from '@/modules/accounting/accountingReadFilters'
import type { JournalReportFilter } from '@/modules/accounting/accountingReadApi'
import '@/modules/accounting/accountingPrint.css'
import {
  getAccountActivity, getGeneralLedger, getTrialBalance, getWholeJournal, ledgerFilterError, ledgerFilterFromParams,
  type GeneralLedger, type LedgerFilter, type TrialBalance,
} from './ledgerReportsApi'

export type LedgerReportKind = 'balanza' | 'mayor' | 'actividad' | 'diario-completo'

const titles: Record<LedgerReportKind, string> = {
  balanza: 'Balanza de comprobación', mayor: 'Mayor general', actividad: 'Actividad de cuentas', 'diario-completo': 'Listado de diario general',
}

function Shell({ title, printable, children }: { title: string; printable: boolean; children: ReactNode }) {
  return <section className="accounting-report-page mx-auto min-w-0 max-w-6xl space-y-4">
    <div className="flex flex-wrap items-center justify-between gap-3 print:hidden"><Link to="/contabilidad" className="inline-flex min-h-11 items-center rounded-lg border border-border px-4 text-sm">Volver a contabilidad</Link><Button className="min-h-11" disabled={!printable} onClick={() => window.print()}>Imprimir / Guardar PDF</Button></div>
    <h1 className="text-xl font-semibold print:hidden">{title} · Impresión</h1>
    {children}
    <style>{'@media print { @page { size: letter landscape; margin: 10mm; } }'}</style>
  </section>
}

function Header({ title, subtitle, generatedAt }: { title: string; subtitle: string; generatedAt: string }) {
  return <header className="mb-5 border-b border-slate-300 pb-4"><p className="text-xs uppercase tracking-wide">DukeERP · Contabilidad</p><h2 className="mt-1 text-xl font-bold">{title}</h2><p className="mt-2 text-sm">{subtitle}</p><p className="mt-1 text-xs">Generado: {new Date(generatedAt).toLocaleString('es-DO')}</p></header>
}

function Warnings({ items }: { items: string[] }) {
  return items.length ? <ul className="mb-4 list-disc space-y-1 border border-amber-400 bg-amber-50 p-3 pl-7 text-xs text-amber-950">{items.map((item) => <li key={item}>{item}</li>)}</ul> : null
}

export default function LedgerPrintPage({ kind }: { kind: LedgerReportKind }) {
  return kind === 'diario-completo' ? <JournalAllPrint /> : <LedgerPrint kind={kind} />
}

function LedgerPrint({ kind }: { kind: Exclude<LedgerReportKind, 'diario-completo'> }) {
  const [params] = useSearchParams()
  const filter = useMemo<LedgerFilter>(() => { const range = rangoMes(new Date()); return ledgerFilterFromParams(params, { from: range.desde, to: range.hasta }) }, [params])
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal): Promise<TrialBalance | GeneralLedger> => {
    const error = ledgerFilterError(filter)
    if (error) return Promise.reject(new Error(error))
    return kind === 'balanza' ? getTrialBalance(filter, signal) : kind === 'mayor' ? getGeneralLedger(filter, signal) : getAccountActivity(filter, signal)
  }, [filter, kind])
  const result = useAccountingRead(`${kind}:${JSON.stringify(filter)}:${retry}`, load)
  const subtitle = `Desde ${formatAccountingDate(filter.from)} hasta ${formatAccountingDate(filter.to)}${filter.accountFrom || filter.accountTo ? ` · Cuentas ${filter.accountFrom ?? 'inicio'} a ${filter.accountTo ?? 'fin'}` : ''}`
  return <Shell title={titles[kind]} printable={Boolean(result.data) && !result.loading && !result.error}>
    <div className="print:hidden"><ReadState loading={result.loading} error={result.error} retry={() => setRetry((value) => value + 1)} /></div>
    {result.data && 'rows' in result.data ? <article className="accounting-print-document rounded-xl border border-border bg-white p-4 text-slate-950 sm:p-6">
      <Header title="BALANZA DE COMPROBACIÓN" subtitle={subtitle} generatedAt={result.data.generatedAt} />
      <Warnings items={result.data.warnings} />
      <div className="overflow-x-auto"><table className={`${tableClass} min-w-[820px]`}><thead><tr><th>Cuenta</th><th>Descripción</th><th className="text-right">Bal. anterior</th><th className="text-right">Débitos</th><th className="text-right">Créditos</th><th className="text-right">Balance</th></tr></thead><tbody>
        {result.data.rows.map((row) => <tr key={row.code} className={row.type === 1 ? 'font-semibold' : ''}><td className="font-mono text-xs" style={{ paddingLeft: `${0.75 + (row.level - 1) * 0.5}rem` }}>{row.code}</td><td className="whitespace-normal [overflow-wrap:anywhere]">{row.description}</td><td className="text-right tabular-nums">{formatearMonto(row.previousBalance)}</td><td className="text-right tabular-nums">{formatearMonto(row.debits)}</td><td className="text-right tabular-nums">{formatearMonto(row.credits)}</td><td className="text-right tabular-nums">{formatearMonto(row.balance)}</td></tr>)}
      </tbody><tfoot className="border-t-2 border-slate-600 font-bold"><tr><td colSpan={3}>Totales (cuentas auxiliares)</td><td className="text-right tabular-nums">{formatearMonto(result.data.totalDebits)}</td><td className="text-right tabular-nums">{formatearMonto(result.data.totalCredits)}</td><td /></tr></tfoot></table></div>
      {!result.data.rows.length ? <p className="py-6 text-sm">No hay cuentas con saldo o movimiento.</p> : null}
    </article> : null}
    {result.data && 'accounts' in result.data ? <LedgerDocument data={result.data} title={kind === 'mayor' ? 'MAYOR GENERAL' : result.data.summary ? 'ACTIVIDAD DE CUENTAS RESUMIDAS' : 'ACTIVIDAD DE CUENTAS POR FECHAS'} subtitle={subtitle} /> : null}
  </Shell>
}

function LedgerDocument({ data, title, subtitle }: { data: GeneralLedger; title: string; subtitle: string }) {
  return <article className="accounting-print-document rounded-xl border border-border bg-white p-4 text-slate-950 sm:p-6">
    <Header title={title} subtitle={subtitle} generatedAt={data.generatedAt} />
    <Warnings items={data.warnings} />
    {data.summary ? <div className="overflow-x-auto"><table className={`${tableClass} min-w-[760px]`}><thead><tr><th>Cuenta</th><th>Descripción</th><th className="text-right">Balance anterior</th><th className="text-right">Débitos</th><th className="text-right">Créditos</th><th className="text-right">Balance</th></tr></thead><tbody>
      {data.accounts.map((account) => <tr key={account.code}><td className="font-mono text-xs">{account.code}</td><td>{account.description}</td><td className="text-right tabular-nums">{formatearMonto(account.previousBalance)}</td><td className="text-right tabular-nums">{formatearMonto(account.debits)}</td><td className="text-right tabular-nums">{formatearMonto(account.credits)}</td><td className="text-right tabular-nums">{formatearMonto(account.finalBalance)}</td></tr>)}
    </tbody></table></div>
      : <div className="space-y-6">{data.accounts.map((account) => <section key={account.code} className="accounting-print-entry min-w-0 border-b border-slate-300 pb-4">
        <h3 className="font-bold">{account.code}  {account.description}</h3><p className="text-sm">Balance anterior: <span className="tabular-nums">{formatearMonto(account.previousBalance)}</span></p>
        <div className="mt-2 overflow-x-auto"><table className={`${tableClass} min-w-[860px]`}><thead><tr><th>Fecha</th><th>Número</th><th>Concepto</th><th>NCF</th><th>Referencia</th><th className="text-right">Débito</th><th className="text-right">Crédito</th><th className="text-right">Acumulado</th></tr></thead><tbody>
          {account.movements.map((movement, index) => <tr key={`${movement.number}:${index}`}><td className="whitespace-nowrap">{formatAccountingDate(movement.date)}</td><td className="font-mono text-xs">{movement.number}</td><td className="whitespace-normal [overflow-wrap:anywhere]">{movement.concept}</td><td className="font-mono text-xs">{movement.ncf}</td><td>{movement.reference}</td><td className="text-right tabular-nums">{formatearMonto(movement.debit)}</td><td className="text-right tabular-nums">{formatearMonto(movement.credit)}</td><td className="text-right tabular-nums">{formatearMonto(movement.runningBalance)}</td></tr>)}
        </tbody>{account.movements.length > 1 ? <tfoot className="border-t border-slate-400 text-xs font-semibold"><tr><td colSpan={5}>Total cuenta · {account.movements.length} movimientos</td><td className="text-right tabular-nums">{formatearMonto(account.debits)}</td><td className="text-right tabular-nums">{formatearMonto(account.credits)}</td><td className="text-right tabular-nums">{formatearMonto(account.finalBalance)}</td></tr></tfoot> : null}</table></div>
      </section>)}</div>}
    {!data.accounts.length ? <p className="py-6 text-sm">No hay movimientos para estos filtros.</p> : null}
    {!data.summary ? <footer className="mt-6 border-t-2 border-slate-600 pt-4 text-right font-bold">Total general · Débitos {formatearMonto(data.totalDebits)} · Créditos {formatearMonto(data.totalCredits)}</footer> : null}
  </article>
}

function JournalAllPrint() {
  const [params] = useSearchParams()
  const filter = useMemo<JournalReportFilter>(() => {
    const range = rangoMes(new Date())
    return { from: params.get('from') ?? range.desde, to: params.get('to') ?? range.hasta, number: params.get('number') || undefined,
      reference: params.get('reference') || undefined, type: params.get('type') || undefined,
      status: (params.get('status') ?? 'all') as JournalReportFilter['status'] }
  }, [params])
  const [retry, setRetry] = useState(0)
  const [progress, setProgress] = useState('')
  const load = useCallback((signal: AbortSignal) => {
    const error = journalFilterError(filter)
    if (error) return Promise.reject(new Error(error))
    return getWholeJournal(filter, signal, (loaded, total) => setProgress(`${loaded} de ${total} entradas`))
  }, [filter])
  const result = useAccountingRead(`journal-all:${JSON.stringify(filter)}:${retry}`, load)
  return <Shell title={titles['diario-completo']} printable={Boolean(result.data) && !result.loading && !result.error}>
    {result.loading && progress ? <p role="status" className="text-sm text-muted-foreground print:hidden">Cargando {progress}…</p> : null}
    <div className="print:hidden"><ReadState loading={result.loading} error={result.error} retry={() => setRetry((value) => value + 1)} /></div>
    {result.data ? <article className="accounting-print-document rounded-xl border border-border bg-white p-4 text-slate-950 sm:p-6">
      <Header title="LISTADO DE DIARIO GENERAL" subtitle={`Desde ${formatAccountingDate(result.data.from)} hasta ${formatAccountingDate(result.data.to)} · ${result.data.documents.length} entradas`} generatedAt={result.data.generatedAt} />
      <div className="space-y-5">{result.data.documents.map((document, index) => <section key={`${document.header.number}:${index}`} className="accounting-print-entry border-b border-slate-300 pb-4">
        <h3 className="font-bold">{document.typeDescription ?? document.header.type} [{document.header.type}] ==&gt; {document.header.number} · {formatAccountingDate(document.header.date)}</h3>
        <p className="text-sm">Referencia: {document.header.reference || '—'} · Concepto: {document.header.concept}</p>
        {document.header.rawCancellationStatus !== 0 ? <p className="text-sm font-bold">ENTRADA ANULADA</p> : null}
        <Warnings items={document.warnings} />
        <div className="overflow-x-auto"><table className={`${tableClass} min-w-[560px]`}><thead><tr><th>Descripción</th><th>Cuenta</th><th className="text-right">Débito</th><th className="text-right">Crédito</th></tr></thead><tbody>
          {document.lines.map((line, row) => <tr key={`${line.id}:${row}`}><td>{line.accountDescription ?? '—'}</td><td className="font-mono text-xs">{line.accountCode}</td><td className="text-right tabular-nums">{formatearMonto(line.debit)}</td><td className="text-right tabular-nums">{formatearMonto(line.credit)}</td></tr>)}
        </tbody><tfoot className="border-t border-slate-400 text-xs font-semibold"><tr><td colSpan={2}>Total entrada</td><td className="text-right tabular-nums">{formatearMonto(document.header.rawCancellationStatus === 0 ? document.detailDebits : 0)}</td><td className="text-right tabular-nums">{formatearMonto(document.header.rawCancellationStatus === 0 ? document.detailCredits : 0)}</td></tr></tfoot></table></div>
      </section>)}</div>
      {!result.data.documents.length ? <p className="py-6 text-sm">No hay entradas para estos filtros.</p> : null}
      <footer className="mt-6 border-t-2 border-slate-600 pt-4"><p className="font-bold">Cantidad de entradas de diario: {result.data.documents.length}</p><p className="mt-1 text-right font-bold tabular-nums">Débitos {formatearMonto(result.data.totalDebits)} · Créditos {formatearMonto(result.data.totalCredits)} (entradas activas)</p></footer>
    </article> : null}
  </Shell>
}
