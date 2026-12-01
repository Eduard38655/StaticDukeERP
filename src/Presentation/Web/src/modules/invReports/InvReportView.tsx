import { tableClass } from '@/modules/accounting/AccountingReadShared'
import { formatCell, formatSummaryValue } from './invReportCatalog'
import type { InvReport, InvReportColumn } from './invReportsApi'

const numericKinds = new Set<InvReportColumn['kind']>(['amount', 'quantity', 'integer', 'percent'])
const cellClass = (column: InvReportColumn) => (numericKinds.has(column.kind) ? 'whitespace-nowrap text-right tabular-nums' : '')
const minWidth = (report: InvReport) => (report.columns.length >= 8 ? 'min-w-[1080px]' : report.columns.length >= 6 ? 'min-w-[820px]' : 'min-w-[560px]')

function TotalsRow({ report, totals, label }: { report: InvReport; totals: Record<string, number>; label: string }) {
  if (!report.columns.some((column) => column.total)) return null
  const firstTotal = report.columns.findIndex((column) => column.total)
  return <tr className="border-t-2 border-slate-600 font-bold">
    {firstTotal > 0 ? <td colSpan={firstTotal}>{label}</td> : null}
    {report.columns.slice(Math.max(firstTotal, 0)).map((column, index) => <td key={column.key} className={cellClass(column)}>
      {column.total ? formatCell(column, totals[column.key] ?? 0) : firstTotal === 0 && index === 0 ? label : ''}
    </td>)}
    <td />
  </tr>
}

/** Vista previa e impresión genérica: columnas, grupos y totales tal como los define el FRX legacy. */
export function InvReportView({ report }: { report: InvReport }) {
  if (report.rowCount === 0) return <p className="py-6 text-sm">No hay registros con los filtros seleccionados.</p>
  const grouped = report.groups.length > 1 || report.groups.some((group) => group.title !== '')
  return <>
    <div className="space-y-6">
      {report.groups.map((group, groupIndex) => <section key={`${group.title}-${groupIndex}`} className="cxc-print-group min-w-0">
        {grouped ? <header className="mb-2"><h3 className="font-bold">{group.title || 'Sin grupo'}</h3>
          <p className="text-xs text-muted-foreground">{group.activeCount} activos{group.cancelledCount ? ` · ${group.cancelledCount} nulos` : ''}</p></header> : null}
        <div className="overflow-x-auto"><table className={`${tableClass} ${minWidth(report)}`}>
          <thead><tr>{report.columns.map((column) => <th key={column.key} className={numericKinds.has(column.kind) ? 'text-right' : ''}>{column.label}</th>)}<th><span className="sr-only">Estado</span></th></tr></thead>
          <tbody>
            {group.rows.map((row, rowIndex) => {
              const cancelled = row.cancelled === true
              return <tr key={rowIndex} className={cancelled ? 'text-muted-foreground line-through decoration-slate-400' : ''}>
                {report.columns.map((column) => <td key={column.key} className={cellClass(column)}>
                  {cancelled && numericKinds.has(column.kind) && column.kind !== 'integer' ? '' : formatCell(column, row[column.key])}
                </td>)}
                <td className="whitespace-nowrap text-xs font-semibold no-underline">{cancelled ? 'NULO' : ''}</td>
              </tr>
            })}
          </tbody>
          {grouped ? <tfoot><TotalsRow report={report} totals={group.totals} label="Totales" /></tfoot> : null}
        </table></div>
        {group.summary.length ? <dl className="mt-3 flex flex-wrap justify-end gap-x-8 gap-y-2 text-right text-sm">
          {group.summary.map((item) => <div key={item.label}><dt className="text-xs">{item.label}</dt><dd className="font-semibold tabular-nums">{formatSummaryValue(item.kind, item.value)}</dd></div>)}
        </dl> : null}
      </section>)}
    </div>
    {report.columns.some((column) => column.total) ? <div className="mt-4 overflow-x-auto"><table className={`${tableClass} ${minWidth(report)}`}>
      <thead className="sr-only"><tr>{report.columns.map((column) => <th key={column.key}>{column.label}</th>)}<th>Estado</th></tr></thead>
      <tbody><TotalsRow report={report} totals={report.totals} label={grouped ? 'Total general' : 'Totales'} /></tbody>
    </table></div> : null}
    <dl className="mt-4 flex flex-wrap justify-end gap-x-8 gap-y-3 border-t-2 border-slate-600 pt-3 text-right">
      <div><dt className="text-xs">Registros activos</dt><dd className="font-bold tabular-nums">{report.activeCount.toLocaleString('es-DO')}</dd></div>
      {report.cancelledCount ? <div><dt className="text-xs">Registros nulos (no suman)</dt><dd className="font-bold tabular-nums">{report.cancelledCount.toLocaleString('es-DO')}</dd></div> : null}
      {report.summary.map((item) => <div key={item.label}><dt className="text-xs">{item.label}</dt><dd className="font-bold tabular-nums">{formatSummaryValue(item.kind, item.value)}</dd></div>)}
    </dl>
  </>
}
