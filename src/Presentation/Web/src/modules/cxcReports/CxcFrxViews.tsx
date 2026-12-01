import { tableClass } from '@/modules/accounting/AccountingReadShared'
import { code128Bars } from '@/modules/invReports/code128'
import '@/modules/invReports/invLabels.css'
import { formatAmount as money } from './cxcReportFilters'
import { longDate, type Cell, type FrxColumn, type FrxLetter, type FrxOutput, type FrxTable } from './cxcFrxFormats'

const num = 'whitespace-nowrap text-right tabular-nums'

function renderCell(value: Cell, column: FrxColumn | undefined) {
  if (value === null || value === '') return ''
  if (typeof value === 'number') return column?.kind === 'money' ? money(value) : String(value)
  return value
}
const cellClass = (column: FrxColumn | undefined) => column?.kind === 'money' || column?.kind === 'int' ? num
  : column?.kind === 'code' ? 'font-mono text-xs' : 'max-w-72 whitespace-normal [overflow-wrap:anywhere]'

/** Tabla genérica de un formato FRX: grupos con encabezado, subtotales, porcentajes y total general. */
export function FrxTableView({ table }: { table: FrxTable }) {
  const width = table.columns.length > 9 ? 'min-w-[1100px]' : table.columns.length > 6 ? 'min-w-[860px]' : 'min-w-[620px]'
  const row = (cells: Cell[], key: string, className = '') => <tr key={key} className={className}>
    {table.columns.map((column, index) => <td key={index} className={cellClass(column)}>{renderCell(cells[index] ?? null, column)}</td>)}
  </tr>
  return <>
    <div className="overflow-x-auto"><table className={`${tableClass} ${width}`}>
      <thead><tr>{table.columns.map((column) => <th key={column.label} className={column.kind === 'money' || column.kind === 'int' ? 'text-right' : ''}>{column.label}</th>)}</tr></thead>
      {table.groups.map((group, groupIndex) => <tbody key={groupIndex} className="cxc-print-group">
        {group.heading ? <tr className="bg-muted/40"><td colSpan={table.columns.length} className="font-semibold [overflow-wrap:anywhere]">{group.heading}</td></tr> : null}
        {group.rows.map((cells, index) => row(cells, `r${index}`, group.muted?.[index] ? 'text-xs text-muted-foreground' : ''))}
        {group.subtotal ? row(group.subtotal, 's', 'border-t border-slate-400 font-semibold') : null}
        {group.percent ? row(group.percent, 'p', 'text-xs') : null}
        {group.note ? <tr><td colSpan={table.columns.length} className="text-xs text-muted-foreground">{group.note}</td></tr> : null}
      </tbody>)}
      {table.total || table.percent ? <tfoot className="border-t-2 border-slate-600 font-bold">
        {table.total ? row(table.total, 't') : null}
        {table.percent ? row(table.percent, 'tp', 'text-xs font-normal') : null}
      </tfoot> : null}
    </table></div>
    {!table.groups.some((group) => group.rows.length) ? <p className="py-6 text-sm">No hay datos para estos filtros.</p> : null}
    {table.totals?.length ? <dl className="mt-4 flex flex-wrap justify-end gap-x-8 gap-y-3 border-t-2 border-slate-600 pt-3 text-right">
      {table.totals.map(([label, value]) => <div key={label}><dt className="text-xs">{label}</dt><dd className="font-bold tabular-nums">{value}</dd></div>)}
    </dl> : null}
    {table.notes?.map((note) => <p key={note} className="mt-2 text-right text-xs">{note}</p>)}
  </>
}

const letterIntro: Record<'statement' | 'collection' | 'deposit', string[]> = {
  statement: ['Distinguido(s) Sr(a).:', 'Verificando en nuestros archivos constatamos que su cuenta muestra el siguiente balance con relación a los documentos pendientes de pago.'],
  collection: ['Estimado cliente:', 'Hacemos de su conocimiento el estatus de su cuenta a la fecha.', 'Su cuenta presenta un balance vencido correspondiente a las siguientes facturas:'],
  deposit: ['Hemos depositado las siguientes facturas para fines de cobro a:'],
}
const collectionClosing = [
  'Estas informaciones ya son de su conocimiento a través de nuestro Departamento de Cobros, sin embargo no hemos obtenido respuesta de su parte.',
  'Deseamos contar con su respuesta a la mayor brevedad ya que por el estatus de su cuenta pasará al Departamento Legal y se reportará al Buró de Crédito (Data Crédito).',
  'Quedando de ustedes y abiertos a cualquier negociación para evitar afectar su historial crediticio.',
]

function Letter({ output, letter }: { output: Extract<FrxOutput, { type: 'letters' }>; letter: FrxLetter }) {
  const company = output.company
  return <section className="cxc-print-group cxc-letter space-y-4 border-b border-slate-300 pb-8 text-sm print:break-after-page print:border-0">
    <header className="flex flex-wrap justify-between gap-3">
      <div><p className="text-base font-bold">{company.name}</p><p className="text-xs">{company.address}</p>
        <p className="text-xs">{[company.phone ? `Tel.: ${company.phone}` : '', company.rnc ? `RNC: ${company.rnc}` : ''].filter(Boolean).join(' · ')}</p></div>
      <p className="text-xs">{longDate(output.asOf)}</p>
    </header>
    {output.letter === 'collection' ? <p className="text-center text-xs font-semibold uppercase tracking-wide">Departamento de Gestión de Cobros</p> : null}
    {output.letter === 'statement' ? <p className="text-center font-bold">BALANCE POR CLIENTE</p> : null}
    {output.letter === 'deposit' ? <p className="font-semibold">{letterIntro.deposit[0]}</p> : null}
    <div>{letter.lines.map((line, index) => <p key={index} className={index === 0 ? 'font-semibold' : 'text-xs'}>{line}</p>)}</div>
    {output.letter !== 'deposit' ? <div className="space-y-1">{letterIntro[output.letter].map((line) => <p key={line}>{line}</p>)}</div> : null}
    <FrxTableView table={{ columns: letter.columns, groups: [{ rows: letter.rows }] }} />
    <dl className="ml-auto grid max-w-sm grid-cols-[1fr_auto] gap-x-6 gap-y-1">
      {letter.totals.map(([label, value]) => <div key={label} className="contents"><dt>{label}</dt><dd className="text-right font-semibold tabular-nums">{money(value)}</dd></div>)}
    </dl>
    {output.letter === 'collection' ? <div className="space-y-2">{collectionClosing.map((line) => <p key={line}>{line}</p>)}<p className="pt-4">Muy atentamente,</p></div> : null}
    <footer className="grid grid-cols-2 gap-10 pt-10 text-center text-xs">
      {output.letter === 'collection'
        ? <><div className="border-t border-slate-400 pt-2">Gestión de Cobros</div><div className="border-t border-slate-400 pt-2">Encargada Cuentas por Cobrar</div></>
        : <><div className="border-t border-slate-400 pt-2">Realizado por</div><div className="border-t border-slate-400 pt-2">Recibido por</div></>}
    </footer>
  </section>
}

function Barcode({ value }: { value: string }) {
  const { bars, modules } = code128Bars(value)
  if (!modules) return null
  return <svg className="inv-label-barcode" viewBox={`0 0 ${modules} 34`} preserveAspectRatio="none" role="img" aria-label={`Código de barras ${value}`}>
    {bars.map((bar) => <rect key={bar.x} x={bar.x} y={0} width={bar.width} height={34} />)}
  </svg>
}

export function FrxOutputView({ output }: { output: FrxOutput }) {
  // El código del formato del sistema anterior solo sale en papel, para cotejar con los impresos de siempre (QA-UI-028).
  const legacy = <p className="mt-3 hidden text-right text-[11px] text-muted-foreground print:mt-1 print:block">Formato: {output.frx}</p>
  if (output.type === 'table') return <><FrxTableView table={output.table} />{legacy}</>
  if (output.type === 'letters') return <>
    {output.letters.length ? <div className="space-y-8">{output.letters.map((letter) => <Letter key={letter.customerId} output={output} letter={letter} />)}</div>
      : <p className="py-6 text-sm">No hay clientes con balance para estos filtros.</p>}
    {legacy}
  </>
  if (output.type === 'cards') return <>
    {output.cards.length ? <div className="grid gap-4 md:grid-cols-2 print:grid-cols-2">{output.cards.map((card) => <article key={card.customerId} className="cxc-print-group rounded-lg border border-border p-4 text-sm">
      <h3 className="font-bold [overflow-wrap:anywhere]">{card.title}{card.cancelled ? ' · NULO' : ''}</h3>
      <dl className="mt-2 grid grid-cols-[auto_1fr] gap-x-3 gap-y-0.5 text-xs">{card.fields.map(([label, value]) => <div key={label} className="contents"><dt className="text-muted-foreground">{label}</dt><dd className="[overflow-wrap:anywhere]">{value || '—'}</dd></div>)}</dl>
    </article>)}</div> : <p className="py-6 text-sm">No hay clientes para estos filtros.</p>}
    <p className="mt-3 text-right text-xs">Cantidad de clientes: {output.cards.length}</p>{legacy}
  </>
  return <>
    {output.labels.length ? <div className="inv-label-sheet inv-label-small">{output.labels.map((label) => <article key={label.key} className="inv-label">
      <p className="inv-label-name">{label.company}</p><p className="inv-label-code">{label.phone}</p>
      <Barcode value={label.barcode} /><p className="inv-label-code">{label.barcode}</p>
      <p className="inv-label-name">{label.line1}</p>{label.line2 ? <p className="inv-label-name">{label.line2}</p> : null}
    </article>)}</div> : <p className="py-6 text-sm">No hay clientes activos para estos filtros.</p>}
    {legacy}
  </>
}
