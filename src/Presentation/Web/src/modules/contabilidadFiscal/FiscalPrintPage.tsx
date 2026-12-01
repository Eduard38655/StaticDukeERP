import { useCallback, useState, type ReactNode } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Button } from '@/components/ui/button'
import { formatearMonto } from '@/Views/contabilidad/lib/formato'
import { useAccountingRead } from '@/modules/accounting/useAccountingRead'
import { ReadState, tableClass } from '@/modules/accounting/AccountingReadShared'
import { formatAccountingDate } from '@/modules/accounting/accountingReadFormatting'
import '@/modules/accounting/accountingPrint.css'
import { getCreditNotes, periodError, reportFiscal, type FiscalFormat } from './fiscalApi'
import { FiscalTable } from './FiscalPanels'

const titles: Record<FiscalFormat, string> = { 606: 'Formato 606 · Compras de bienes y servicios', 607: 'Formato 607 · Ventas de bienes y servicios', 608: 'Formato 608 · Comprobantes anulados' }

function Shell({ printable, children }: { printable: boolean; children: ReactNode }) {
  return <section className="accounting-report-page mx-auto min-w-0 max-w-6xl space-y-4">
    <div className="flex flex-wrap items-center justify-between gap-3 print:hidden"><Link to="/NCF" className="inline-flex min-h-11 items-center rounded-lg border border-border px-4 text-sm">Volver a NCF</Link><Button className="min-h-11" disabled={!printable} onClick={() => window.print()}>Imprimir / Guardar PDF</Button></div>
    {children}
    <style>{'@media print { @page { size: letter landscape; margin: 10mm; } }'}</style>
  </section>
}

export default function FiscalPrintPage({ kind }: { kind: FiscalFormat | 'notas-credito' }) {
  return kind === 'notas-credito' ? <CreditNotesPrint /> : <FormatPrint format={kind} />
}

function FormatPrint({ format }: { format: FiscalFormat }) {
  const [params] = useSearchParams()
  const period = params.get('period') ?? ''
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => {
    const error = periodError(period)
    return error ? Promise.reject(new Error(error)) : reportFiscal(format, period, signal)
  }, [format, period])
  const result = useAccountingRead(`fiscal-report:${format}:${period}:${retry}`, load)
  return <Shell printable={Boolean(result.data) && !result.loading && !result.error}>
    <div className="print:hidden"><ReadState loading={result.loading} error={result.error} retry={() => setRetry((value) => value + 1)} /></div>
    {result.data ? <article className="accounting-print-document rounded-xl border border-border bg-white p-4 text-slate-950 sm:p-6">
      <header className="mb-4 border-b border-slate-300 pb-3"><p className="text-xs uppercase tracking-wide">{result.data.company.name}</p><h1 className="mt-1 text-xl font-bold">{titles[format]}</h1><p className="mt-1 text-sm">Período {result.data.period}</p></header>
      <FiscalTable format={format} data={result.data} />
      {format !== 608 ? <footer className="mt-4 border-t-2 border-slate-600 pt-3 text-right text-sm font-bold">Total facturado {formatearMonto(result.data.totalAmount)} · ITBIS {formatearMonto(result.data.totalItbis)} · ITBIS retenido {formatearMonto(result.data.totalItbisRetained)} · ISR retenido {formatearMonto(result.data.totalIsrRetained)}</footer>
        : <footer className="mt-4 border-t-2 border-slate-600 pt-3 text-sm font-bold">Comprobantes anulados: {result.data.count}</footer>}
    </article> : null}
  </Shell>
}

function CreditNotesPrint() {
  const [params] = useSearchParams()
  const from = params.get('from') ?? ''
  const to = params.get('to') ?? ''
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => !from || !to || from > to ? Promise.reject(new Error('Revisa el rango de fechas.')) : getCreditNotes(from, to, signal), [from, to])
  const result = useAccountingRead(`credit-notes:${from}:${to}:${retry}`, load)
  return <Shell printable={Boolean(result.data) && !result.loading && !result.error}>
    <div className="print:hidden"><ReadState loading={result.loading} error={result.error} retry={() => setRetry((value) => value + 1)} /></div>
    {result.data ? <article className="accounting-print-document rounded-xl border border-border bg-white p-4 text-slate-950 sm:p-6">
      <header className="mb-4 border-b border-slate-300 pb-3"><h1 className="text-xl font-bold">Notas de crédito [04]</h1><p className="mt-1 text-sm">Desde {formatAccountingDate(result.data.from)} hasta {formatAccountingDate(result.data.to)} · {result.data.rows.length} documentos</p></header>
      <div className="overflow-x-auto"><table className={`${tableClass} min-w-[900px] text-xs`}><thead><tr><th>Fecha</th><th>Número</th><th>Origen</th><th>Cliente</th><th>RNC</th><th>NCF</th><th>NCF afectado</th><th className="text-right">Importe</th><th className="text-right">ITBIS</th><th className="text-right">Total</th></tr></thead><tbody>
        {result.data.rows.map((row, index) => <tr key={`${row.ncf}:${index}`}><td>{formatAccountingDate(row.date)}</td><td>{row.number}</td><td>{row.kind === 1 ? 'Devolución' : 'Nota CxC'}</td><td className="whitespace-normal">{row.customer}</td><td>{row.rnc}</td><td className="font-mono">{row.ncf}</td><td className="font-mono">{row.modifiedNcf}</td><td className="text-right tabular-nums">{formatearMonto(row.amount)}</td><td className="text-right tabular-nums">{formatearMonto(row.itbis)}</td><td className="text-right tabular-nums">{formatearMonto(row.total)}</td></tr>)}
      </tbody><tfoot className="border-t-2 border-slate-600 font-bold"><tr><td colSpan={7}>Totales</td><td className="text-right tabular-nums">{formatearMonto(result.data.totalAmount)}</td><td className="text-right tabular-nums">{formatearMonto(result.data.totalItbis)}</td><td className="text-right tabular-nums">{formatearMonto(result.data.total)}</td></tr></tfoot></table></div>
      {!result.data.rows.length ? <p className="py-6 text-sm">No hay notas de crédito en el rango.</p> : null}
    </article> : null}
  </Shell>
}
