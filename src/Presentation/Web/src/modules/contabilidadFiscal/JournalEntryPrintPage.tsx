import { useCallback, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Button } from '@/components/ui/button'
import { formatearMonto } from '@/Views/contabilidad/lib/formato'
import { useAccountingRead } from '@/modules/accounting/useAccountingRead'
import { ReadState, tableClass } from '@/modules/accounting/AccountingReadShared'
import { formatAccountingDate } from '@/modules/accounting/accountingReadFormatting'
import { getJournalDetail } from '@/modules/accounting/accountingReadApi'
import '@/modules/accounting/accountingPrint.css'
import { journalEntryPrintLayout } from './journalEntryPrint'

/**
 * CONREPREGISTROS01 «Entrada de diario» (programa conproregistros): impresión individual de una entrada con
 * número, referencia, fecha, conceptos 1-3, tipo (si difiere del concepto), renglones cuenta/descripción/débito/crédito,
 * «Total General» = Σ renglones y «Realizado por».
 */
export default function JournalEntryPrintPage() {
  const [params] = useSearchParams()
  const number = params.get('numero')?.trim() ?? ''
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => number.length === 0 || number.length > 10
    ? Promise.reject(new Error('Indica un número de entrada válido (máximo 10 caracteres).'))
    : getJournalDetail(number, signal), [number])
  const result = useAccountingRead(`journal-entry-print:${number}:${retry}`, load)
  const layout = result.data ? journalEntryPrintLayout(result.data) : null
  return <section className="mx-auto min-w-0 max-w-4xl space-y-4">
    <div className="flex flex-wrap items-center justify-between gap-3 print:hidden"><Link to="/contabilidad" className="inline-flex min-h-11 items-center rounded-lg border border-border px-4 text-sm">Volver a contabilidad</Link><Button className="min-h-11" disabled={!layout || result.loading} onClick={() => window.print()}>Imprimir / Guardar PDF</Button></div>
    <div className="print:hidden"><ReadState loading={result.loading} error={result.error} retry={() => setRetry((value) => value + 1)} /></div>
    {layout ? <article className="accounting-print-document rounded-xl border border-border bg-white p-4 text-slate-950 sm:p-6">
      <header className="mb-4 grid gap-3 border-b border-slate-300 pb-4 sm:grid-cols-[1fr_auto]">
        <div className="min-w-0 space-y-1 text-sm [overflow-wrap:anywhere]"><p className="text-xs uppercase tracking-wide">DukeERP · Contabilidad</p><h2 className="text-xl font-bold">ENTRADA DE DIARIO</h2>
          {layout.concepts.map((concept, index) => <p key={index}>{concept}</p>)}
          {layout.typeLine ? <p className="text-xs">{layout.typeLine}</p> : null}
          {layout.cancelled ? <p className="font-bold">ENTRADA ANULADA</p> : null}</div>
        <dl className="grid grid-cols-[auto_auto] gap-x-3 gap-y-0.5 text-xs"><dt>Entrada No:</dt><dd className="font-mono">{layout.number}</dd><dt>Refer.:</dt><dd>{layout.reference || '—'}</dd><dt>Fecha:</dt><dd>{formatAccountingDate(layout.date)}</dd><dt>Día:</dt><dd>{new Date().toLocaleDateString('es-DO')}</dd></dl>
      </header>
      <div className="overflow-x-auto"><table className={`${tableClass} min-w-[520px]`}><thead><tr><th>Cuenta</th><th>Descripción</th><th className="text-right">Débito</th><th className="text-right">Crédito</th></tr></thead>
        <tbody>{layout.lines.map((line, index) => <tr key={`${line.accountCode}:${index}`}><td className="font-mono text-xs">{line.accountCode}</td><td className="whitespace-normal [overflow-wrap:anywhere]">{line.accountDescription ?? 'Descripción no disponible'}</td><td className="whitespace-nowrap text-right tabular-nums">{line.debit ? formatearMonto(line.debit) : ''}</td><td className="whitespace-nowrap text-right tabular-nums">{line.credit ? formatearMonto(line.credit) : ''}</td></tr>)}</tbody>
        <tfoot className="border-t border-slate-400 font-semibold"><tr><td colSpan={2} className="text-right">Total General:</td><td className="text-right tabular-nums">{formatearMonto(layout.totalDebits)}</td><td className="text-right tabular-nums">{formatearMonto(layout.totalCredits)}</td></tr></tfoot></table></div>
      {layout.warnings.length ? <ul className="mt-3 list-disc space-y-1 border border-amber-400 bg-amber-50 p-3 pl-7 text-xs text-amber-950 print:hidden">{layout.warnings.map((warning, index) => <li key={index}>{warning}</li>)}</ul> : null}
      <footer className="mt-12 grid max-w-xs gap-1 text-center text-xs"><p className="border-t border-slate-500 pt-1">Realizado por</p><p>Usuario {layout.userId}</p></footer>
    </article> : null}
    <style>{'@media print { @page { size: letter portrait; margin: 10mm; } }'}</style>
  </section>
}
