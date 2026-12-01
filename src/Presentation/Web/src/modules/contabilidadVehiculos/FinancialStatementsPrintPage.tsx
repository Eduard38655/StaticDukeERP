import { useCallback, useMemo, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Button } from '@/components/ui/button'
import { formatearMonto } from '@/Views/contabilidad/lib/formato'
import { useAccountingRead } from '@/modules/accounting/useAccountingRead'
import { ReadState, tableClass } from '@/modules/accounting/AccountingReadShared'
import { formatAccountingDate } from '@/modules/accounting/accountingReadFormatting'
import '@/modules/accounting/accountingPrint.css'
import { balanceFilterError, incomeFilterError, statementParams } from './contabilidadVehiculos'
import { getBalanceSheet, getIncomeStatement, type BalanceSheet, type IncomeStatement, type StatementSection } from './statementsApi'

export type StatementKind = 'estado-resultados' | 'balance-general'

function SectionTable({ section }: { section: StatementSection }) {
  return <section className="accounting-print-entry min-w-0">
    <h3 className="mt-4 font-bold uppercase">{section.title}</h3>
    <div className="overflow-x-auto"><table className={`${tableClass} min-w-[560px]`}><tbody>
      {section.lines.map((line) => <tr key={line.code} className={line.type === 1 ? 'font-semibold' : ''}><td className="font-mono text-xs" style={{ paddingLeft: `${0.75 + (line.level - 1) * 0.75}rem` }}>{line.code}</td><td className="whitespace-normal [overflow-wrap:anywhere]">{line.description}</td><td className="text-right tabular-nums">{formatearMonto(line.amount)}</td></tr>)}
    </tbody><tfoot className="border-t-2 border-slate-600 font-bold"><tr><td colSpan={2}>Total {section.title.toLowerCase()}</td><td className="text-right tabular-nums">{formatearMonto(section.total)}</td></tr></tfoot></table></div>
    {!section.lines.length ? <p className="py-2 text-sm">Sin saldos.</p> : null}
  </section>
}

function Total({ label, value }: { label: string; value: number }) {
  return <p className="mt-3 flex justify-between border-t border-slate-400 pt-2 font-bold"><span>{label}</span><span className="tabular-nums">{formatearMonto(value)}</span></p>
}

export default function FinancialStatementsPrintPage({ kind }: { kind: StatementKind }) {
  const [params] = useSearchParams()
  const filter = useMemo(() => statementParams(params, new Date().toLocaleDateString('en-CA')), [params])
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal): Promise<IncomeStatement | BalanceSheet> => {
    const invalid = kind === 'estado-resultados' ? incomeFilterError(filter.from, filter.to, filter.level) : balanceFilterError(filter.asOf, filter.level)
    if (invalid) return Promise.reject(new Error(invalid))
    return kind === 'estado-resultados' ? getIncomeStatement(filter.from, filter.to, filter.level, signal) : getBalanceSheet(filter.asOf, filter.level, signal)
  }, [filter, kind])
  const result = useAccountingRead(`${kind}:${JSON.stringify(filter)}:${retry}`, load)
  const data = result.data
  const title = kind === 'estado-resultados' ? 'ESTADO DE RESULTADOS' : 'BALANCE GENERAL'
  const subtitle = kind === 'estado-resultados'
    ? `Desde ${formatAccountingDate(filter.from)} hasta ${formatAccountingDate(filter.to)} · Valores en RD$`
    : `Al ${formatAccountingDate(filter.asOf)} · Valores en RD$`
  return <section className="accounting-report-page mx-auto min-w-0 max-w-5xl space-y-4">
    <div className="flex flex-wrap items-center justify-between gap-3 print:hidden"><Link to="/contabilidad" className="inline-flex min-h-11 items-center rounded-lg border border-border px-4 text-sm">Volver a contabilidad</Link><Button className="min-h-11" disabled={!data || result.loading || Boolean(result.error)} onClick={() => window.print()}>Imprimir / Guardar PDF</Button></div>
    <div className="print:hidden"><ReadState loading={result.loading} error={result.error} retry={() => setRetry((value) => value + 1)} /></div>
    {data ? <article className="accounting-print-document rounded-xl border border-border bg-white p-4 text-slate-950 sm:p-6">
      <header className="mb-5 border-b border-slate-300 pb-4"><p className="text-xs uppercase tracking-wide">DukeERP · Contabilidad</p><h2 className="mt-1 text-xl font-bold">{title}</h2><p className="mt-2 text-sm">{subtitle}</p><p className="mt-1 text-xs">Generado: {new Date(data.generatedAt).toLocaleString('es-DO')}</p></header>
      {data.warnings.length ? <ul className="mb-4 list-disc space-y-1 border border-amber-400 bg-amber-50 p-3 pl-7 text-xs text-amber-950">{data.warnings.map((item) => <li key={item}>{item}</li>)}</ul> : null}
      {data.sections.map((section) => <SectionTable key={section.key} section={section} />)}
      {'netIncome' in data ? <><Total label="Utilidad bruta (ingresos − costos)" value={data.grossProfit} /><Total label="Utilidad neta (− gastos)" value={data.netIncome} /></>
        : <><Total label="Resultado acumulado (ingresos − costos − gastos)" value={data.accumulatedResult} /><Total label="Total activos" value={data.totalAssets} /><Total label="Total pasivo + capital + resultado" value={data.totalLiabilitiesAndEquity} />{data.difference !== 0 ? <Total label="Diferencia" value={data.difference} /> : null}</>}
    </article> : null}
    <style>{'@media print { @page { size: letter portrait; margin: 12mm; } }'}</style>
  </section>
}
