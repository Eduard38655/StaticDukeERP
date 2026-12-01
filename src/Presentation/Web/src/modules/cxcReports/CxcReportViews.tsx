import type { ReactNode } from 'react'
import { tableClass } from '@/modules/accounting/AccountingReadShared'
import type { CxcAdvancesReport, CxcDepositsReport, CxcFutureChecksReport, CxcBalanceReport, CxcCollectionsReport, CxcInvoiceRecordsReport, CxcMovementsReport, CxcNotesReport, CxcOtherIncomeReport, CxcReturnedChecksReport, CxcStatementReport } from './cxcReportsApi'
import type { CxcReportData } from './cxcReportExport'
import { formatAmount as money, formatDate as day } from './cxcReportFilters'
import type { CxcCustomerDirectoryReport, CxcPaymentAgreementsReport } from './cxcReportsApi'
import { agingBucketSets, bucketAmounts, type AgingBuckets } from './cxcFrxFormats'

const num = 'whitespace-nowrap text-right tabular-nums'
type Aging = CxcBalanceReport['aging']
const agingColumns: [keyof Aging, string][] = [
  ['upTo30', '1 a 30'], ['days31To45', '31 a 45'], ['days46To60', '46 a 60'],
  ['days61To90', '61 a 90'], ['days91To120', '91 a 120'], ['over120', 'Más de 120'],
]
const percent = (part: number, total: number) => (total === 0 ? '—' : `${((part / total) * 100).toFixed(2)} %`)

function Table({ minWidth, children }: { minWidth: string; children: ReactNode }) {
  return <div className="overflow-x-auto"><table className={`${tableClass} ${minWidth}`}>{children}</table></div>
}
function Empty({ show, children }: { show: boolean; children: ReactNode }) {
  return show ? <p className="py-6 text-sm">{children}</p> : null
}
function Totals({ items }: { items: [string, ReactNode][] }) {
  return <dl className="mt-4 flex flex-wrap justify-end gap-x-8 gap-y-3 border-t-2 border-slate-600 pt-3 text-right">
    {items.map(([label, value]) => <div key={label}><dt className="text-xs">{label}</dt><dd className="font-bold tabular-nums">{value}</dd></div>)}
  </dl>
}

export function CxcReportView({ report, currency }: { report: CxcReportData; currency: string }) {
  switch (report.kind) {
    case 'customer-directory': return <CustomerDirectoryView data={report.data} />
    case 'payment-agreements': return <PaymentAgreementsView data={report.data} groupBy={report.groupBy} />
    case 'balance': return report.format === 'aging' ? <AgingView data={report.data} />
      : report.format === 'summary' ? <SummaryView data={report.data} /> : <BalanceDetailView data={report.data} buckets={report.buckets ?? 'standard'} />
    case 'statement': return <StatementView data={report.data} currency={currency} />
    case 'movements': return <MovementsView data={report.data} currency={currency} />
    case 'invoice-records': return <InvoiceRecordsView data={report.data} />
    case 'collections': return <CollectionsView data={report.data} />
    case 'notes': return <NotesView data={report.data} />
    case 'other-income': return <OtherIncomeView data={report.data} byType={report.byType} />
    case 'returned-checks': return <ReturnedChecksView data={report.data} />
    case 'advances': return <AdvancesView data={report.data} />
    case 'deposits': return <DepositsView data={report.data} />
    case 'future-checks': return <FutureChecksView data={report.data} />
  }
}

function CustomerDirectoryView({ data }: { data: CxcCustomerDirectoryReport }) {
  const groups = new Map<string, CxcCustomerDirectoryReport['lines']>()
  for (const line of data.lines) {
    const key = data.groupBy === 'none' ? '' : line.group || 'Sin clasificación'
    const rows = groups.get(key) ?? []
    rows.push(line)
    groups.set(key, rows)
  }
  return <>
    <div className="space-y-6">{[...groups.entries()].map(([group, lines]) => <section key={group} className="cxc-print-group min-w-0">
      {group ? <h3 className="mb-2 font-bold">{data.groupBy === 'priceLevel' ? `Nivel de precio ${group}` : group} <span className="text-sm font-normal">({lines.length} clientes)</span></h3> : null}
      <Table minWidth="min-w-[1180px]">
        <thead><tr><th>Código / Cliente</th><th>Contacto</th><th>Ubicación</th><th>Clasificación</th><th>Ingreso</th><th>Última venta</th><th className="text-right">Límite de crédito</th><th>Condición fiscal</th><th>Estado</th></tr></thead>
        <tbody>{lines.map((line) => <tr key={line.customerId} className={cancelledRow(line.cancelled)}>
          <td className="max-w-64 whitespace-normal [overflow-wrap:anywhere]"><p className="font-semibold">[{line.customerId}] {line.name}</p><p className="text-xs">{line.rnc ? `RNC: ${line.rnc}` : ''}</p></td>
          <td className="max-w-48 whitespace-normal [overflow-wrap:anywhere]"><p>{line.phone}</p><p>{line.cellphone}</p><p className="text-xs">{line.email}</p></td>
          <td className="max-w-56 whitespace-normal [overflow-wrap:anywhere]"><p>{line.address}</p><p className="text-xs">{[line.city, line.sector, line.route].filter(Boolean).join(' · ')}</p></td>
          <td className="max-w-48 whitespace-normal [overflow-wrap:anywhere]"><p>{line.customerType}</p><p className="text-xs">{line.sellerName}</p><p className="text-xs">{line.condition}</p><p className="text-xs">Nivel de precio: {line.priceLevel}</p></td>
          <td>{day(line.joinedDate)}</td><td>{day(line.lastInvoiceDate) || 'Sin ventas'}</td><td className={num}>{money(line.creditLimit)}</td>
          <td><p>Tipo NCF: {line.ncfTypeId}</p><p className="text-xs">{line.chargesItbis ? 'Sujeto a ITBIS' : 'Exento de ITBIS'}</p></td>
          <td>{line.cancelled ? 'NULO' : 'Activo'}{line.uncollectible ? <p className="text-xs">Incobrable</p> : null}</td>
        </tr>)}</tbody>
      </Table>
    </section>)}</div>
    <Empty show={!data.lines.length}>No hay clientes para estos filtros.</Empty>
    <Totals items={[["Clientes listados", data.lines.length], ['Clientes activos', data.activeCount], ['Límite de crédito de activos', money(data.creditLimit)]]} />
  </>
}

/** CXCREPNOTAS002 agrupa por fecha y CXCREPNOTAS003 por cliente, cada grupo con su cantidad y total. */
function PaymentAgreementsView({ data, groupBy }: { data: CxcPaymentAgreementsReport; groupBy?: 'date' | 'customer' }) {
  const groups = new Map<string, CxcPaymentAgreementsReport['lines']>()
  for (const line of data.lines) {
    const key = groupBy === 'customer' ? `[${line.customerId}] ${line.customerName}` : groupBy === 'date' ? day(line.date) : ''
    groups.set(key, [...(groups.get(key) ?? []), line])
  }
  return <>
    <Table minWidth="min-w-[850px]">
      <thead><tr><th>Número</th><th>Cliente</th><th>Fecha</th><th>Tanda</th><th>Nota</th><th className="text-right">Monto</th><th>Estado</th><th>Código de situación</th></tr></thead>
      {[...groups.entries()].map(([group, lines]) => <tbody key={group} className="cxc-print-group">
        {group ? <tr className="bg-muted/40 font-semibold"><td colSpan={5}>{group}</td><td className={num}>{money(lines.filter((line) => !line.cancelled).reduce((total, line) => total + line.amount, 0))}</td><td colSpan={2}>{lines.filter((line) => !line.cancelled).length} registros</td></tr> : null}
        {lines.map((line) => <tr key={line.number} className={cancelledRow(line.cancelled)}>
        <td className="font-mono text-xs">{line.number}</td><td className="max-w-64 whitespace-normal [overflow-wrap:anywhere]">[{line.customerId}] {line.customerName}</td>
        <td>{day(line.date)}</td><td>{line.shift}</td><td className="max-w-80 whitespace-normal [overflow-wrap:anywhere]">{line.note}</td>
        <td className={num}>{money(line.amount)}</td><td>{line.cancelled ? 'NULO' : 'Activo'}</td><td>{line.rawSituation ?? 'Desconocido'}</td>
      </tr>)}</tbody>)}
    </Table>
    <Empty show={!data.lines.length}>No hay acuerdos de pago para estos filtros.</Empty>
    <Totals items={[["Acuerdos activos", data.activeCount], ['Monto', money(data.amount)]]} />
  </>
}

function AgingTotals({ aging, total, labels }: { aging: Aging | number[]; total: number; labels?: string[] }) {
  const amounts = Array.isArray(aging) ? aging : agingColumns.map(([key]) => aging[key])
  const heads = labels ?? agingColumns.map(([, label]) => label)
  return <div className="mt-4 overflow-x-auto"><table className={`${tableClass} min-w-[720px]`}>
    <thead><tr><th>Antigüedad (días desde la fecha del documento)</th>{heads.map((label) => <th key={label} className="text-right">{label}</th>)}<th className="text-right">Total</th></tr></thead>
    <tbody><tr className="font-semibold"><td>Monto</td>{amounts.map((value, index) => <td key={heads[index]} className={num}>{money(value)}</td>)}<td className={num}>{money(total)}</td></tr>
      <tr><td>Porcentaje</td>{amounts.map((value, index) => <td key={heads[index]} className={num}>{percent(value, total)}</td>)}<td className={num}>{total === 0 ? '—' : '100 %'}</td></tr></tbody>
  </table></div>
}

/** CXCREPBALANCEFECHA001 (tramos de 30 días) o CXCREPHISTORIALCLIENTE005 (tramos de 15): incluye la antigüedad de cada cliente. */
function BalanceDetailView({ data, buckets }: { data: CxcBalanceReport; buckets: AgingBuckets }) {
  const set = agingBucketSets[buckets]
  const amountsOf = (documents: CxcBalanceReport['customers'][number]['documents']) => bucketAmounts(documents.map((document) => ({ days: document.days, amount: document.balance })), set.limits)
  return <>
    <div className="space-y-6">{data.customers.map((customer) => <section key={customer.customerId} className="cxc-print-group min-w-0 border-b border-slate-300 pb-4">
      <header className="flex flex-wrap justify-between gap-x-6 gap-y-1 text-sm [overflow-wrap:anywhere]">
        <div><h3 className="font-bold">[{customer.customerId}] {customer.name}</h3>
          <p className="text-xs">{customer.address}</p>
          <p className="text-xs">{customer.phone ? `Tel: ${customer.phone}` : ''}{customer.cellphone ? ` Cel: ${customer.cellphone}` : ''}{customer.sellerName ? ` · Vendedor: ${customer.sellerName}` : ''}{customer.routeName ? ` · ${customer.routeName}` : ''}</p></div>
        {customer.lastPaymentDate || customer.lastPaymentNumber ? <p className="text-xs">Último pago: {customer.lastPaymentNumber} · {day(customer.lastPaymentDate)} · {money(customer.lastPaymentAmount)}</p> : null}
      </header>
      <div className="mt-2"><Table minWidth="min-w-[820px]">
        <thead><tr><th>Fecha</th><th>Documento</th><th>NCF</th><th>Referencia</th><th>Vence</th><th className="text-right">Días</th><th>Tipo</th><th className="text-right">Monto</th><th className="text-right">Balance</th></tr></thead>
        <tbody>{customer.documents.map((document) => <tr key={document.document}>
          <td>{day(document.date)}</td><td className="font-mono text-xs">{document.document}</td><td className="font-mono text-xs">{document.ncf}</td>
          <td>{document.reference}</td><td className={document.overdue ? 'font-semibold text-red-700 print:text-inherit' : ''}>{day(document.dueDate)}</td>
          <td className={num}>{Math.max(document.days, 0)}</td><td>{document.recordTypeDescription}</td>
          <td className={num}>{money(document.total)}</td><td className={num}>{money(document.balance)}</td></tr>)}</tbody>
        <tfoot className="border-t border-slate-400 text-xs font-semibold"><tr><td colSpan={2}>{customer.documents.length} documentos</td>
          <td colSpan={6} className="text-right">Total cliente · Vencido {money(customer.overdue)} · No vencido {money(customer.notOverdue)}</td>
          <td className={num}>{money(customer.balance)}</td></tr>
          <tr className="font-normal"><td colSpan={9} className="text-right">{set.labels.map((label, index) => `${label} días: ${money(amountsOf(customer.documents)[index])}`).join(' · ')}</td></tr></tfoot>
      </Table></div>
    </section>)}</div>
    <Empty show={!data.customers.length}>No hay balances para estos filtros.</Empty>
    <Totals items={[['Clientes', data.customers.length], ['Documentos', data.documentCount], ['Vencido', money(data.overdue)], ['No vencido', money(data.notOverdue)], [`Total general ${data.currencyAbbreviation}`, money(data.balance)]]} />
    <AgingTotals aging={amountsOf(data.customers.flatMap((customer) => customer.documents))} labels={set.labels} total={data.balance} />
  </>
}

function AgingView({ data }: { data: CxcBalanceReport }) {
  return <>
    <Table minWidth="min-w-[900px]">
      <thead><tr><th>Código</th><th>Cliente</th>{agingColumns.map(([, label]) => <th key={label} className="text-right">{label}</th>)}<th className="text-right">Total</th></tr></thead>
      <tbody>{data.customers.map((customer) => <tr key={customer.customerId}><td>{customer.customerId}</td><td className="max-w-72 whitespace-normal [overflow-wrap:anywhere]">{customer.name}</td>
        {agingColumns.map(([key]) => <td key={key} className={num}>{money(customer.aging[key])}</td>)}<td className={`${num} font-semibold`}>{money(customer.balance)}</td></tr>)}</tbody>
    </Table>
    <Empty show={!data.customers.length}>No hay balances para estos filtros.</Empty>
    <AgingTotals aging={data.aging} total={data.balance} />
  </>
}

function SummaryView({ data }: { data: CxcBalanceReport }) {
  return <>
    <Table minWidth="min-w-[760px]">
      <thead><tr><th>Código</th><th>Cliente</th><th>Teléfono</th><th className="text-right">Documentos</th><th className="text-right">Vencido</th><th className="text-right">No vencido</th><th className="text-right">Total</th></tr></thead>
      <tbody>{data.customers.map((customer) => <tr key={customer.customerId}><td>{customer.customerId}</td><td className="max-w-72 whitespace-normal [overflow-wrap:anywhere]">{customer.name}</td><td>{customer.phone}</td>
        <td className={num}>{customer.documents.length}</td><td className={num}>{money(customer.overdue)}</td><td className={num}>{money(customer.notOverdue)}</td><td className={`${num} font-semibold`}>{money(customer.balance)}</td></tr>)}</tbody>
    </Table>
    <Empty show={!data.customers.length}>No hay balances para estos filtros.</Empty>
    <Totals items={[['Clientes', data.customers.length], ['Documentos', data.documentCount], ['Vencido', money(data.overdue)], ['No vencido', money(data.notOverdue)], [`Total ${data.currencyAbbreviation}`, money(data.balance)]]} />
  </>
}

function StatementView({ data, currency }: { data: CxcStatementReport; currency: string }) {
  return <>
    <Table minWidth="min-w-[900px]">
      <thead><tr><th>Documento</th><th>Fecha</th><th>Referencia</th><th>Vence</th><th className="text-right">Días</th><th>NCF</th><th>Tipo</th><th className="text-right">Total</th><th className="text-right">Balance</th><th className="text-right">Acumulado</th><th className="text-right">CK-FT</th></tr></thead>
      <tbody>{data.lines.map((line) => <tr key={line.document}><td className="font-mono text-xs">{line.document}</td><td>{day(line.date)}</td><td>{line.reference}</td><td>{day(line.dueDate)}</td>
        <td className={num}>{line.days}</td><td className="font-mono text-xs">{line.ncf}</td><td>{line.recordTypeDescription}</td><td className={num}>{money(line.total)}</td>
        <td className={num}>{money(line.balance)}</td><td className={`${num} font-semibold`}>{money(line.running)}</td><td className={num}>{line.futureCheck ? money(line.futureCheck) : ''}</td></tr>)}</tbody>
    </Table>
    <Empty show={!data.lines.length}>El cliente no tiene documentos pendientes.</Empty>
    <Totals items={[['Documentos', data.lines.length], ['Cheques futuros', money(data.futureCheck)], [`Balance ${currency}`, money(data.balance)]]} />
  </>
}

function MovementsView({ data, currency }: { data: CxcMovementsReport; currency: string }) {
  return <>
    <Table minWidth="min-w-[960px]">
      <thead><tr><th>Fecha</th><th>Documento</th><th>Tipo</th><th>Forma de pago</th><th>Referencia</th><th className="text-right">Débito</th><th className="text-right">Crédito</th><th className="text-right">Pendiente</th><th className="text-right">CK-FT</th><th className="text-right">Acumulado</th></tr></thead>
      <tbody>
        <tr className="font-semibold"><td colSpan={9}>Balance anterior{data.from ? ` al ${day(data.from)}` : ''}</td><td className={num}>{money(data.openingBalance)}</td></tr>
        {data.lines.map((line, index) => <tr key={`${line.document}:${index}`}><td>{day(line.date)}</td><td className="font-mono text-xs">{line.document}</td><td>{line.typeDescription}</td><td>{line.paymentMethod}</td><td>{line.reference}</td>
          <td className={num}>{line.debit ? money(line.debit) : ''}</td><td className={num}>{line.credit ? money(line.credit) : ''}</td><td className={num}>{line.pending ? money(line.pending) : ''}</td>
          <td className={num}>{line.futureCheck ? money(line.futureCheck) : ''}</td><td className={`${num} font-semibold`}>{money(line.running)}</td></tr>)}
      </tbody>
      <tfoot className="border-t border-slate-400 text-xs font-semibold"><tr><td colSpan={5}>Totales {currency}</td><td className={num}>{money(data.totalDebits)}</td><td className={num}>{money(data.totalCredits)}</td><td className={num}>{money(data.totalPending)}</td><td /><td className={num}>{money(data.closingBalance)}</td></tr></tfoot>
    </Table>
    <Empty show={!data.lines.length}>No hay movimientos en el período.</Empty>
    <Totals items={[['Balance anterior', money(data.openingBalance)], ['Más facturas y débitos', money(data.totalDebits)], ['Menos cobros y créditos', money(data.totalCredits)], [`Balance ${currency}`, money(data.closingBalance)]]} />
  </>
}

function InvoiceRecordsView({ data }: { data: CxcInvoiceRecordsReport }) {
  return <>
    <Table minWidth="min-w-[1000px]">
      <thead><tr><th>Fecha</th><th>Documento</th><th>NCF</th><th>Cliente</th><th>Tipo</th><th className="text-right">Exento</th><th className="text-right">Gravado</th><th className="text-right">ITBIS</th><th className="text-right">Monto</th><th className="text-right">Balance</th><th>Estado</th></tr></thead>
      <tbody>{data.lines.map((line) => <tr key={line.document} className={line.cancelled ? 'text-muted-foreground line-through print:no-underline' : ''}>
        <td>{day(line.date)}</td><td className="font-mono text-xs">{line.document}</td><td className="font-mono text-xs">{line.ncf}</td>
        <td className="max-w-64 whitespace-normal [overflow-wrap:anywhere]">[{line.customerId}] {line.customerName}</td><td>{line.recordTypeDescription}</td>
        <td className={num}>{money(line.exempt)}</td><td className={num}>{money(line.taxed)}</td><td className={num}>{money(line.itbis)}</td><td className={num}>{money(line.total)}</td>
        <td className={num}>{money(line.balance)}</td><td>{line.cancelled ? 'NULO' : 'Activo'}</td></tr>)}</tbody>
    </Table>
    <Empty show={!data.lines.length}>No hay registros para estos filtros.</Empty>
    <Totals items={[['Registros activos', data.activeCount], ['Exento', money(data.exempt)], ['Gravado', money(data.taxed)], ['ITBIS', money(data.itbis)], ['Total', money(data.total)]]} />
    <p className="mt-2 text-right text-xs">Los registros anulados se listan sin sumar a los totales.</p>
  </>
}

function CollectionsView({ data }: { data: CxcCollectionsReport }) {
  return <>
    <Table minWidth="min-w-[1040px]">
      <thead><tr><th>Documento</th><th>Fecha</th><th>Cliente</th><th>Vendedor</th><th>Forma de pago</th><th className="text-right">Subtotal</th><th className="text-right">Desc.</th><th className="text-right">Ret. ISR</th><th className="text-right">Ret. ITBIS</th><th className="text-right">Neto</th><th>Estado</th></tr></thead>
      <tbody>{data.lines.map((line) => <tr key={line.document} className={line.cancelled ? 'text-muted-foreground line-through print:no-underline' : ''}>
        <td className="font-mono text-xs">{line.document}</td><td>{day(line.date)}</td><td className="max-w-64 whitespace-normal [overflow-wrap:anywhere]">[{line.customerId}] {line.customerName}</td>
        <td>{line.sellerName}</td><td>{line.paymentMethod}{line.returnedCheck ? ' · Ck. devuelto' : ''}</td><td className={num}>{money(line.subtotal)}</td><td className={num}>{money(line.discount)}</td>
        <td className={num}>{money(line.isrRetention)}</td><td className={num}>{money(line.itbisRetention)}</td><td className={num}>{money(line.net)}</td><td>{line.cancelled ? 'NULO' : 'Activo'}</td></tr>)}</tbody>
    </Table>
    <Empty show={!data.lines.length}>No hay cobros para estos filtros.</Empty>
    <Totals items={[['Cobros activos', data.activeCount], ['Subtotal', money(data.subtotal)], ['Descuento', money(data.discount)], ['Ret. ISR', money(data.isrRetention)], ['Ret. ITBIS', money(data.itbisRetention)], ['Neto', money(data.net)]]} />
    <Totals items={[['Efectivo', money(data.cash)], ['Cheques', money(data.check)], ['Tarjetas', money(data.card)], ['Transferencias', money(data.transfer)]]} />
  </>
}

const cancelledRow = (cancelled: boolean) => (cancelled ? 'text-muted-foreground line-through print:no-underline' : '')

function NotesView({ data }: { data: CxcNotesReport }) {
  return <>
    <Table minWidth="min-w-[1120px]">
      <thead><tr><th>Fecha</th><th>Registro</th><th>Factura</th><th className="text-right">Días</th><th>Cliente</th><th>RNC</th><th>NCF</th><th>NCF modificado</th><th className="text-right">Gravado</th><th className="text-right">Exento</th><th className="text-right">ITBIS</th><th className="text-right">Total</th><th>Estado</th></tr></thead>
      <tbody>{data.lines.map((line) => <tr key={line.document} className={cancelledRow(line.cancelled)}>
        <td>{day(line.date)}</td><td className="font-mono text-xs">{line.document}</td><td className="font-mono text-xs">{line.invoiceNumber}</td><td className={num}>{line.days}</td>
        <td className="max-w-64 whitespace-normal [overflow-wrap:anywhere]">[{line.customerId}] {line.customerName}<p className="text-xs text-muted-foreground">{line.concept}{line.isReturn ? ' · Devolución' : ''}</p></td>
        <td className="font-mono text-xs">{line.rnc}</td><td className="font-mono text-xs">{line.ncf}</td><td className="font-mono text-xs">{line.modifiedNcf}</td>
        <td className={num}>{money(line.taxed)}</td><td className={num}>{money(line.exempt)}</td><td className={num}>{money(line.itbis)}</td><td className={num}>{money(line.total)}</td>
        <td>{line.cancelled ? 'NULO' : 'Activo'}</td></tr>)}</tbody>
    </Table>
    <Empty show={!data.lines.length}>No hay notas para estos filtros.</Empty>
    <Totals items={[['Notas activas', data.activeCount], ['Gravado', money(data.taxed)], ['Exento', money(data.exempt)], ['ITBIS', money(data.itbis)], ['Total', money(data.total)]]} />
    <p className="mt-2 text-right text-xs">Gravado, exento e ITBIS son los guardados en cada nota. Las anuladas se listan sin sumar.</p>
  </>
}

function OtherIncomeTable({ lines }: { lines: CxcOtherIncomeReport['lines'] }) {
  return <Table minWidth="min-w-[860px]">
    <thead><tr><th>Fecha</th><th>Documento</th><th>Referencia</th><th>A nombre de</th><th>Concepto</th><th>Forma de pago</th><th className="text-right">Total</th><th>Estado</th></tr></thead>
    <tbody>{lines.map((line) => <tr key={line.document} className={cancelledRow(line.cancelled)}>
      <td>{day(line.date)}</td><td className="font-mono text-xs">{line.document}</td><td>{line.reference}</td>
      <td className="max-w-56 whitespace-normal [overflow-wrap:anywhere]">{line.name}</td><td className="max-w-56 whitespace-normal [overflow-wrap:anywhere]">{line.concept}</td>
      <td>{line.paymentMethod}</td><td className={num}>{money(line.total)}</td><td>{line.cancelled ? 'NULO' : 'Activo'}</td></tr>)}</tbody>
  </Table>
}

function OtherIncomeView({ data, byType }: { data: CxcOtherIncomeReport; byType: boolean }) {
  const groups = [...new Set(data.lines.map((line) => line.typeDescription))].sort((a, b) => a.localeCompare(b, 'es'))
  return <>
    {byType ? <div className="space-y-6">{groups.map((type) => {
      const summary = data.types.find((item) => item.typeDescription === type)
      return <section key={type} className="cxc-print-group border-b border-slate-300 pb-4">
        <header className="flex flex-wrap justify-between gap-2 text-sm"><h3 className="font-bold">Tipo: {type || 'Sin tipo'}</h3><p className="tabular-nums">{summary?.activeCount ?? 0} activos · {money(summary?.total ?? 0)}</p></header>
        <div className="mt-2"><OtherIncomeTable lines={data.lines.filter((line) => line.typeDescription === type)} /></div>
      </section>
    })}</div> : <OtherIncomeTable lines={data.lines} />}
    <Empty show={!data.lines.length}>No hay ingresos para estos filtros.</Empty>
    <Totals items={[['Ingresos activos', data.activeCount], ['Efectivo', money(data.cash)], ['Cheques', money(data.check)], ['Tarjetas', money(data.card)], ['Transferencias', money(data.transfer)], ['Total ingresos', money(data.total)]]} />
  </>
}

function ReturnedChecksView({ data }: { data: CxcReturnedChecksReport }) {
  return <>
    <Table minWidth="min-w-[1000px]">
      <thead><tr><th>Fecha</th><th>Documento</th><th>No. cheque</th><th>Cliente</th><th>Banco</th><th>Cuenta depósito</th><th className="text-right">Cheque</th><th className="text-right">Cargo</th><th className="text-right">Total</th><th className="text-right">Balance</th><th>Estado</th></tr></thead>
      <tbody>{data.lines.map((line) => <tr key={line.document} className={cancelledRow(line.cancelled)}>
        <td>{day(line.date)}</td><td className="font-mono text-xs">{line.document}</td><td className="font-mono text-xs">{line.checkNumber}</td>
        <td className="max-w-64 whitespace-normal [overflow-wrap:anywhere]">[{line.customerId}] {line.customerName}</td><td>{line.bankName}</td><td className="font-mono text-xs">{line.accountNumber}</td>
        <td className={num}>{money(line.checkAmount)}</td><td className={num}>{money(line.charge)}</td><td className={num}>{money(line.total)}</td><td className={num}>{money(line.balance)}</td>
        <td>{line.cancelled ? 'NULO' : 'Activo'}</td></tr>)}</tbody>
    </Table>
    <Empty show={!data.lines.length}>No hay cheques devueltos para estos filtros.</Empty>
    <Totals items={[['Cheques activos', data.activeCount], ['Monto cheques', money(data.checkAmount)], ['Cargos', money(data.charge)], ['Total', money(data.total)], ['Balance pendiente', money(data.balance)]]} />
  </>
}

function AdvancesView({ data }: { data: CxcAdvancesReport }) {
  return <>
    <Table minWidth="min-w-[960px]">
      <thead><tr><th>Fecha</th><th>Documento</th><th>Referencia</th><th>Cliente</th><th>Forma de pago</th><th className="text-right">Monto</th><th className="text-right">Aplicado</th><th className="text-right">Balance</th><th>Estado</th></tr></thead>
      <tbody>{data.lines.map((line) => <tr key={line.document} className={cancelledRow(line.cancelled)}>
        <td>{day(line.date)}</td><td className="font-mono text-xs">{line.document}</td><td>{line.reference}</td>
        <td className="max-w-72 whitespace-normal [overflow-wrap:anywhere]">[{line.customerId}] {line.name}<p className="text-xs text-muted-foreground">{line.concept}</p>
          {line.applications.length ? <ul className="mt-1 space-y-0.5 text-xs">{line.applications.map((application) => <li key={`${application.document}:${application.invoiceNumber}`} className="tabular-nums">
            Aplicado {day(application.date)} · {application.document} → factura {application.invoiceNumber} · {money(application.amount)}</li>)}</ul> : null}</td>
        <td>{line.paymentMethod}</td><td className={num}>{money(line.total)}</td><td className={num}>{money(line.applied)}</td><td className={`${num} font-semibold`}>{money(line.balance)}</td>
        <td>{line.cancelled ? 'NULO' : 'Activo'}</td></tr>)}</tbody>
    </Table>
    <Empty show={!data.lines.length}>No hay cobros por adelantado para estos filtros.</Empty>
    <Totals items={[['Cobros activos', data.activeCount], ['Monto', money(data.total)], ['Aplicado', money(data.applied)], ['Balance pendiente', money(data.balance)]]} />
    <p className="mt-2 text-right text-xs">Aplicado = monto − balance guardado. Las aplicaciones listadas son las registradas como «Aplicar cobro adelantado».</p>
  </>
}

function DepositsView({ data }: { data: CxcDepositsReport }) {
  return <>
    <Table minWidth="min-w-[800px]">
      <thead><tr><th>Fecha</th><th>Registro</th><th>Cuenta</th><th>Banco</th><th className="text-right">Cobros</th><th className="text-right">Efectivo</th><th className="text-right">Cheques</th><th className="text-right">Total</th><th>Moneda</th><th>Estado</th></tr></thead>
      <tbody>{data.lines.map((line) => <tr key={line.number} className={cancelledRow(line.cancelled)}>
        <td>{day(line.date)}</td><td className="font-mono text-xs">{line.number}</td><td className="font-mono text-xs">{line.accountNumber}</td><td>{line.bankName}</td>
        <td className={num}>{line.count}</td><td className={num}>{money(line.cash)}</td><td className={num}>{money(line.check)}</td><td className={`${num} font-semibold`}>{money(line.total)}</td>
        <td>{line.currencyAbbreviation}</td><td>{line.cancelled ? 'NULO' : 'Activo'}</td></tr>)}</tbody>
    </Table>
    <Empty show={!data.lines.length}>No hay depósitos para estos filtros.</Empty>
    <Totals items={[['Depósitos activos', data.activeCount], ['Efectivo', money(data.cash)], ['Cheques', money(data.check)], ['Total', money(data.total)]]} />
  </>
}

function FutureChecksView({ data }: { data: CxcFutureChecksReport }) {
  return <>
    <Table minWidth="min-w-[900px]">
      <thead><tr><th>Documento</th><th>Registro</th><th>Depositar</th><th>Cliente</th><th>Cheque</th><th>Banco</th><th className="text-right">Monto</th><th>Situación</th><th>Estado</th></tr></thead>
      <tbody>{data.lines.map((line) => <tr key={line.document} className={cancelledRow(line.cancelled)}>
        <td className="font-mono text-xs">{line.document}</td><td>{day(line.date)}</td><td className="font-semibold">{day(line.depositDate)}</td>
        <td className="max-w-64 whitespace-normal [overflow-wrap:anywhere]">[{line.customerId}] {line.customerName}</td><td className="font-mono text-xs">{line.checkNumber}</td><td>{line.bankName}</td>
        <td className={num}>{money(line.total)}</td><td>{line.cashedBy ? `Cobrado (${line.cashedBy})` : 'Pendiente'}</td><td>{line.cancelled ? 'NULO' : 'Activo'}</td></tr>)}</tbody>
    </Table>
    <Empty show={!data.lines.length}>No hay cheques futuros para estos filtros.</Empty>
    <Totals items={[['Cheques activos', data.activeCount], ['Pendientes', money(data.pending)], ['Cobrados', money(data.cashed)], ['Total', money(data.total)]]} />
  </>
}
