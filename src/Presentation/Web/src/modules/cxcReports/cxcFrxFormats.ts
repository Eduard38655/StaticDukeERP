import type {
  CxcBalanceReport, CxcCollectionsReport, CxcCustomerDirectoryReport, CxcInvoiceRecordsReport,
} from './cxcReportsApi'
import type {
  CxcBalanceMovementsReport, CxcCollectionDetailsReport, CxcCompany, CxcCustomerHistoryReport, CxcCustomerProfile, CxcSummaryReport,
} from './cxcFrxApi'
import { formatDate, toCsv } from './cxcReportFilters'

/**
 * Formatos FRX de C:\Sistema_SPS\Reports\PorCobrar que se calculan en el cliente a partir de los datos de la API
 * (spec cxc-reportes-frx-spec.md). Cada salida conserva el nombre del FRX para trazabilidad.
 */
export type Cell = string | number | null
export type ColumnKind = 'text' | 'money' | 'int' | 'code'
export interface FrxColumn { label: string; kind?: ColumnKind }
export interface FrxGroup { heading?: string; rows: Cell[][]; subtotal?: Cell[]; percent?: Cell[]; note?: string; muted?: boolean[] }
export interface FrxTable { columns: FrxColumn[]; groups: FrxGroup[]; total?: Cell[]; percent?: Cell[]; totals?: [string, string][]; notes?: string[] }
export interface FrxLetter { customerId: number; name: string; lines: string[]; columns: FrxColumn[]; rows: Cell[][]; totals: [string, number][] }
export interface FrxCard { customerId: number; title: string; cancelled: boolean; fields: [string, string][] }
export interface FrxLabel { key: string; company: string; phone: string; barcode: string; line1: string; line2: string }

export type FrxOutput =
  | { type: 'table'; frx: string; fileName: string; landscape: boolean; table: FrxTable }
  | { type: 'letters'; frx: string; fileName: string; letter: 'statement' | 'collection' | 'deposit'; company: CxcCompany; asOf: string; letters: FrxLetter[] }
  | { type: 'cards'; frx: string; fileName: string; cards: FrxCard[] }
  | { type: 'labels'; frx: string; fileName: string; labels: FrxLabel[] }

export const round2 = (value: number) => Math.round((value + Number.EPSILON) * 100) / 100
const sum = (values: number[]) => round2(values.reduce((total, value) => total + value, 0))
export const percent = (part: number, total: number) => (total === 0 ? '—' : `${((part / total) * 100).toFixed(2)} %`)
const months = ['Enero', 'Febrero', 'Marzo', 'Abril', 'Mayo', 'Junio', 'Julio', 'Agosto', 'Septiembre', 'Octubre', 'Noviembre', 'Diciembre']
export const periodLabel = (period: string) => {
  const match = /^(\d{4})-(\d{2})$/.exec(period)
  return match ? `${months[Number(match[2]) - 1]} ${match[1]}` : period
}
export const longDate = (iso: string) => {
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(iso)
  return match ? `${Number(match[3])} de ${months[Number(match[2]) - 1].toLowerCase()} del ${match[1]}` : iso
}
/** Días transcurridos entre dos fechas ISO, sin desplazamiento por zona horaria. */
export const daysBetween = (from: string, to: string) =>
  Math.round((Date.parse(`${to.slice(0, 10)}T00:00:00Z`) - Date.parse(`${from.slice(0, 10)}T00:00:00Z`)) / 86_400_000)

// ---------- Antigüedad ----------

export type AgingBuckets = 'standard' | 'quarter' | 'fifteen'
export const agingBucketSets: Record<AgingBuckets, { limits: number[]; labels: string[]; title: string }> = {
  /** CXCREPBALANCEFECHA001/002/006/007, CXCREPCOBROS011. */
  standard: { limits: [30, 45, 60, 90, 120], labels: ['1 a 30', '31 a 45', '46 a 60', '61 a 90', '91 a 120', 'Más de 120'], title: '30 · 45 · 60 · 90 · 120 días' },
  /** CXCBALANCEFECHA002/006-009, CXCREPBALANCEFECHA008/009, CXCREPCXC006-009. */
  quarter: { limits: [30, 60, 90], labels: ['1 a 30', '31 a 60', '61 a 90', 'Más de 90'], title: '30 · 60 · 90 días' },
  /** CXCREPANTIGUEDA001, CXCREPHISTORIALCLIENTE005, CXCREPCXC010. */
  fifteen: { limits: [15, 30, 45, 60, 90], labels: ['1 a 15', '16 a 30', '31 a 45', '46 a 60', '61 a 90', 'Más de 90'], title: '15 · 30 · 45 · 60 · 90 días' },
}
/** CXCREPCOBROS014: días entre la factura y el cobro. */
export const collectorBuckets = { limits: [8, 15, 30, 60, 90], labels: ['1 a 8', '9 a 15', '16 a 30', '31 a 60', '61 a 90', 'Más de 90'] }

/** Tramo disjunto: los FRX legacy solapan los días 30 y 60 en algunas variables; aquí cada día cae en un solo tramo. */
export function bucketIndex(days: number, limits: number[]) {
  const index = limits.findIndex((limit) => days <= limit)
  return index === -1 ? limits.length : index
}
export function bucketAmounts(items: { days: number; amount: number }[], limits: number[]) {
  const amounts = new Array<number>(limits.length + 1).fill(0)
  for (const item of items) amounts[bucketIndex(item.days, limits)] += item.amount
  return amounts.map(round2)
}
const percentRow = (amounts: number[], total: number, lead: number): Cell[] =>
  [...new Array<Cell>(lead).fill(null), ...amounts.map((value) => percent(value, total)), total === 0 ? '—' : '100 %']

type BalanceCustomer = CxcBalanceReport['customers'][number]
const customerDocs = (customer: BalanceCustomer) => customer.documents.map((document) => ({ days: document.days, amount: document.balance }))

export type AgingGroup = 'customer' | 'seller' | 'route'
const groupKey = (customer: BalanceCustomer, groupBy: AgingGroup) => groupBy === 'seller'
  ? { code: customer.sellerId ?? 0, name: customer.sellerName || 'Sin vendedor' }
  : { code: customer.routeId ?? 0, name: customer.routeName || 'Sin ruta' }

/** Antigüedad por cliente, por vendedor o por ruta (detalle o resumido), con porcentajes como los FRX. */
export function agingTable(data: CxcBalanceReport, groupBy: AgingGroup, summary: boolean, buckets: AgingBuckets): FrxTable {
  const set = agingBucketSets[buckets]
  const money = set.labels.map((label) => ({ label, kind: 'money' as const }))
  const grand = bucketAmounts(data.customers.flatMap(customerDocs), set.limits)
  const grandTotal = sum(data.customers.map((customer) => customer.balance))
  if (groupBy === 'customer') {
    return {
      columns: [{ label: 'Código', kind: 'code' }, { label: 'Cliente' }, ...money, { label: 'Total', kind: 'money' }],
      groups: [{ rows: data.customers.map((customer) => [customer.customerId, customer.name, ...bucketAmounts(customerDocs(customer), set.limits), customer.balance]) }],
      total: ['', 'Totales', ...grand, grandTotal], percent: percentRow(grand, grandTotal, 2),
    }
  }
  const groups = new Map<string, { code: number; name: string; customers: BalanceCustomer[] }>()
  for (const customer of data.customers) {
    const key = groupKey(customer, groupBy)
    const id = `${key.code}|${key.name}`
    const group = groups.get(id) ?? { ...key, customers: [] }
    group.customers.push(customer)
    groups.set(id, group)
  }
  const ordered = [...groups.values()].sort((left, right) => left.name.localeCompare(right.name, 'es') || left.code - right.code)
  const label = groupBy === 'seller' ? 'Vendedor' : 'Ruta'
  if (summary) {
    return {
      columns: [{ label: 'Código', kind: 'code' }, { label }, ...money, { label: 'Total', kind: 'money' }],
      groups: [{ rows: ordered.map((group) => [group.code, group.name, ...bucketAmounts(group.customers.flatMap(customerDocs), set.limits), sum(group.customers.map((customer) => customer.balance))]) }],
      total: ['', 'Totales', ...grand, grandTotal], percent: percentRow(grand, grandTotal, 2),
    }
  }
  return {
    columns: [{ label: 'Código', kind: 'code' }, { label: 'Cliente' }, { label: 'Teléfono' }, ...money, { label: 'Total', kind: 'money' }],
    groups: ordered.map((group) => {
      const amounts = bucketAmounts(group.customers.flatMap(customerDocs), set.limits)
      const total = sum(group.customers.map((customer) => customer.balance))
      return {
        heading: `${label}: ${group.name} [${group.code}] · ${group.customers.length} clientes`,
        rows: group.customers.map((customer) => [customer.customerId, customer.name, customer.phone, ...bucketAmounts(customerDocs(customer), set.limits), customer.balance]),
        subtotal: ['', `Totales ${label.toLowerCase()}`, '', ...amounts, total], percent: percentRow(amounts, total, 3),
      }
    }),
    total: ['', 'Total general', '', ...grand, grandTotal], percent: percentRow(grand, grandTotal, 3),
  }
}

/** CXCREPBALANCEFECHA005: balance y último pago por cliente. */
export function lastPaymentTable(data: CxcBalanceReport): FrxTable {
  return {
    columns: [{ label: 'Código', kind: 'code' }, { label: 'Cliente' }, { label: 'Teléfono' }, { label: 'Balance', kind: 'money' },
      { label: 'Último pago' }, { label: 'Fecha' }, { label: 'Monto', kind: 'money' }],
    groups: [{ rows: data.customers.map((customer) => [customer.customerId, customer.name, customer.phone, customer.balance,
      customer.lastPaymentNumber, customer.lastPaymentAmount > 0 ? formatDate(customer.lastPaymentDate) : '', customer.lastPaymentAmount]) }],
    total: ['', `${data.customers.length} clientes`, 'Total general', data.balance, '', '', null],
  }
}

/** CXCREPCXC010: factura más antigua, balance y último pago por cliente. */
export function oldestTable(data: CxcBalanceReport): FrxTable {
  return {
    columns: [{ label: 'Código', kind: 'code' }, { label: 'Cliente' }, { label: 'Factura más antigua' }, { label: 'Días', kind: 'int' },
      { label: 'Balance', kind: 'money' }, { label: 'Último pago' }, { label: 'Monto', kind: 'money' }],
    groups: [{ rows: data.customers.map((customer) => {
      const oldest = [...customer.documents].sort((left, right) => left.date.localeCompare(right.date))[0]
      return [customer.customerId, customer.name, formatDate(oldest?.date), Math.max(oldest?.days ?? 0, 0), customer.balance,
        formatDate(customer.lastPaymentDate), customer.lastPaymentAmount]
    }) }],
    total: ['', `${data.customers.length} clientes`, '', null, data.balance, '', null],
  }
}

const profileMap = (profiles: CxcCustomerProfile[]) => new Map(profiles.map((profile) => [profile.customerId, profile]))

/** CXCREPBALANCEFECHA010: documentos pendientes por fecha de vencimiento con el monto original. */
export function dueListTable(data: CxcBalanceReport, profiles: CxcCustomerProfile[]): FrxTable {
  const byId = profileMap(profiles)
  const rows = data.customers.flatMap((customer) => customer.documents.map((document) => ({ customer, document })))
    .sort((left, right) => (left.document.dueDate ?? '').localeCompare(right.document.dueDate ?? '') || left.document.document.localeCompare(right.document.document))
  return {
    columns: [{ label: 'Código' }, { label: 'Cliente' }, { label: 'Fecha' }, { label: 'Factura', kind: 'code' }, { label: 'Vence' },
      { label: 'Días', kind: 'int' }, { label: 'Monto', kind: 'money' }, { label: 'Balance', kind: 'money' }],
    groups: [{ rows: rows.map(({ customer, document }) => [byId.get(customer.customerId)?.reference || String(customer.customerId), customer.name,
      formatDate(document.date), document.document, formatDate(document.dueDate), Math.max(document.days, 0), document.total, document.balance]) }],
    total: ['', `${rows.length} facturas`, '', '', '', null, sum(rows.map((row) => row.document.total)), data.balance],
    notes: ['Código = referencia del cliente (refcli) cuando existe, como el FRX; si no, el código interno.'],
  }
}

/** CXCREPBALANCEFECHA015: saldo, límite y monto en atraso (días > días de atraso + candia del cliente). */
export function overdueCustomersTable(data: CxcBalanceReport, profiles: CxcCustomerProfile[], lateDays: number): FrxTable {
  const byId = profileMap(profiles)
  const rows = data.customers.map((customer) => {
    const profile = byId.get(customer.customerId)
    const limit = lateDays + (profile?.customerConditionDays ?? 0)
    const late = sum(customer.documents.filter((document) => document.days > limit).map((document) => document.balance))
    return { customer, profile, late }
  })
  return {
    columns: [{ label: 'Código', kind: 'code' }, { label: 'Cliente' }, { label: 'Cédula / RNC' }, { label: 'Teléfono' },
      { label: 'Límite de crédito', kind: 'money' }, { label: 'Saldo', kind: 'money' }, { label: 'Monto atraso', kind: 'money' }, { label: 'Estado' }],
    groups: [{ rows: rows.map(({ customer, profile, late }) => [customer.customerId, customer.name, customer.rnc, customer.phone,
      profile?.creditLimit ?? 0, customer.balance, late, late > 0 ? 'A' : 'N']) }],
    total: ['', `${rows.length} clientes`, '', '', null, data.balance, sum(rows.map((row) => row.late)), ''],
    notes: [`Atraso: documentos con más de ${lateDays} días más los días de condición del cliente. Estado A = con atraso, N = normal.`],
  }
}

/** CXCREPBALANCEFECHA013 (por cliente) y 014 (por vendedor): cada pendiente con los movimientos que lo rebajan. */
export function balanceMovementsTable(data: CxcBalanceMovementsReport, bySeller: boolean, buckets: AgingBuckets): FrxTable {
  const set = agingBucketSets[buckets]
  const movements = new Map<string, CxcBalanceMovementsReport['movements']>()
  for (const movement of data.movements) movements.set(movement.invoice, [...(movements.get(movement.invoice) ?? []), movement])
  const customers = [...data.balance.customers].sort((left, right) => bySeller
    ? (left.sellerName || '').localeCompare(right.sellerName || '', 'es') || 0 : 0)
  return {
    columns: [{ label: 'Documento', kind: 'code' }, { label: 'Fecha' }, { label: 'Vence' }, { label: 'Refer.' }, { label: 'Tipo' },
      { label: 'Días', kind: 'int' }, { label: 'Monto', kind: 'money' }, { label: 'Balance', kind: 'money' }],
    groups: customers.map((customer) => {
      const rows: Cell[][] = []
      const muted: boolean[] = []
      for (const document of customer.documents) {
        rows.push([document.document, formatDate(document.date), formatDate(document.dueDate), document.reference, document.recordTypeDescription,
          Math.max(document.days, 0), document.total, document.balance])
        muted.push(false)
        for (const movement of movements.get(document.document) ?? []) {
          rows.push([document.document, formatDate(movement.date), '', movement.document, movement.type, null, movement.amount, null])
          muted.push(true)
        }
      }
      const amounts = bucketAmounts(customerDocs(customer), set.limits)
      return {
        heading: `${bySeller ? `Vendedor: ${customer.sellerName} · ` : ''}[${customer.customerId}] ${customer.name}${customer.phone ? ` · Tel.: ${customer.phone}` : ''}${customer.lastPaymentNumber ? ` · Último pago ${customer.lastPaymentNumber} ${formatDate(customer.lastPaymentDate)} ${customer.lastPaymentAmount.toFixed(2)}` : ''}`,
        rows, muted, subtotal: ['', '', '', '', `${customer.documents.length} documentos`, null, null, customer.balance],
        note: set.labels.map((label, index) => `${label}: ${amounts[index].toFixed(2)}`).join(' · '),
      }
    }),
    total: ['', '', '', '', `${data.balance.customers.length} clientes`, null, null, data.balance.balance],
    notes: ['Monto de los movimientos: cobros, notas de crédito y anticipos en negativo; notas de débito en positivo. Monto del documento + movimientos = balance.'],
  }
}

// ---------- Cartas ----------

type LetterKind = 'statement' | 'collection' | 'deposit'
/** CXCREPBALANCEFECHA004/CXCREPCXC004 (estado), CXCREPCARTA001 (cobro) y CXCREPHISTORIALCLIENTE002/010 (relación depositada). */
export function balanceLetters(data: CxcBalanceReport, kind: LetterKind, profiles: CxcCustomerProfile[] = []): FrxLetter[] {
  const byId = profileMap(profiles)
  return data.customers.map((customer) => {
    let running = 0
    const documents = customer.documents
    const header = [`[${customer.customerId}] ${customer.name}`, [customer.address, kind === 'deposit' && byId.get(customer.customerId)?.city ? `Ciudad: ${byId.get(customer.customerId)?.city}` : ''].filter(Boolean).join(' · '),
      [customer.phone ? `Tel.: ${customer.phone}` : '', customer.cellphone ? `Cel.: ${customer.cellphone}` : ''].filter(Boolean).join(' · ')].filter(Boolean)
    if (kind === 'deposit') return {
      customerId: customer.customerId, name: customer.name, lines: header,
      columns: [{ label: 'Fecha' }, { label: 'Documento', kind: 'code' }, { label: 'Días', kind: 'int' }, { label: 'Monto', kind: 'money' }, { label: 'Saldo', kind: 'money' }],
      rows: documents.map((document) => [formatDate(document.date), document.ncf ? document.document : document.reference || document.document,
        Math.max(document.days, 0), document.total, document.balance]),
      totals: [['Totales', customer.balance]],
    }
    const columns: FrxColumn[] = kind === 'collection'
      ? [{ label: 'Documento', kind: 'code' }, { label: 'Fecha' }, { label: 'Referencia' }, { label: 'Vence' }, { label: 'Días', kind: 'int' },
        { label: 'Balance', kind: 'money' }, { label: 'Acumulado', kind: 'money' }, { label: 'NCF', kind: 'code' }]
      : [{ label: 'Fecha' }, { label: 'Documento', kind: 'code' }, { label: 'Referencia' }, { label: 'Vence' }, { label: 'Días', kind: 'int' },
        { label: 'Valor', kind: 'money' }, { label: 'Cargo', kind: 'money' }, { label: 'Balance', kind: 'money' }, { label: 'Acumulado', kind: 'money' }]
    const rows = documents.map((document) => {
      running = round2(running + document.balance)
      return kind === 'collection'
        ? [document.document, formatDate(document.date), document.reference, formatDate(document.dueDate), Math.max(document.days, 0), document.balance, running, document.ncf]
        // Cargo = calcula_Intereses del cliente FoxPro; porint = 0 en todos los clientes, por lo que el cargo es 0 y Valor = Balance.
        : [formatDate(document.date), document.document, document.reference, formatDate(document.dueDate), Math.max(document.days, 0), document.balance, 0, document.balance, running]
    })
    return {
      customerId: customer.customerId, name: customer.name, lines: header, columns, rows,
      totals: [[`Total balance (${documents.length} registros)`, customer.balance], ['Monto vencido', customer.overdue], ['Monto no vencido', customer.notOverdue], ['Total pendiente', round2(customer.overdue + customer.notOverdue)]],
    }
  })
}

// ---------- Cobros ----------

type DetailLine = CxcCollectionDetailsReport['lines'][number]
const importe = (line: DetailLine) => round2(line.amount - line.discount + line.charge)
const activeDetails = (data: CxcCollectionDetailsReport) => data.lines.filter((line) => !line.cancelled)
const groupBy = <T,>(items: T[], key: (item: T) => string) => {
  const groups = new Map<string, T[]>()
  for (const item of items) groups.set(key(item), [...(groups.get(key(item)) ?? []), item])
  return groups
}

/** CXCREPCOBROS010: cada cobro con sus facturas; Importe = monto − descuento + cargo. */
export function collectionDetailTable(data: CxcCollectionDetailsReport): FrxTable {
  const groups = groupBy(data.lines, (line) => line.collection)
  return {
    columns: [{ label: 'Factura', kind: 'code' }, { label: 'Referencia' }, { label: 'Fecha' }, { label: 'Días', kind: 'int' }, { label: 'Moneda' },
      { label: 'Monto', kind: 'money' }, { label: 'Desc.', kind: 'money' }, { label: 'Cargo', kind: 'money' }, { label: 'Importe', kind: 'money' }],
    groups: [...groups.values()].map((lines) => {
      const first = lines[0]
      const counted = first.cancelled ? [] : lines
      return {
        heading: `Cobro ${first.collection} · ${formatDate(first.collectionDate)} · [${first.customerId}] ${first.customerName}${first.phone ? ` · Tel.: ${first.phone}` : ''}${first.reference ? ` · Ref.: ${first.reference}` : ''} · Total ${first.collectionTotal.toFixed(2)}${first.cancelled ? ' · N U L O' : ''}`,
        rows: lines.map((line) => [line.invoice, line.invoiceReference, formatDate(line.invoiceDate), line.days, line.currencyAbbreviation, line.amount,
          line.discount, line.charge, line.cancelled ? 0 : importe(line)]),
        subtotal: ['', '', '', null, 'Totales', sum(counted.map((line) => line.amount)), sum(counted.map((line) => line.discount)),
          sum(counted.map((line) => line.charge)), sum(counted.map(importe))],
      }
    }),
    total: ['', `${data.collections} cobros`, '', null, 'Total general', data.amount, data.discount, data.charge, sum(activeDetails(data).map(importe))],
  }
}

/** CXCREPCOBROS011: lo cobrado por cliente según la antigüedad de la factura al cobrarla. */
export function collectionAgingTable(data: CxcCollectionDetailsReport): FrxTable {
  const set = agingBucketSets.standard
  const lines = activeDetails(data)
  const customers = [...groupBy(lines, (line) => String(line.customerId)).values()]
    .sort((left, right) => left[0].customerName.localeCompare(right[0].customerName, 'es'))
  const grand = bucketAmounts(lines.map((line) => ({ days: line.days, amount: line.amount })), set.limits)
  const total = sum(lines.map((line) => line.amount))
  return {
    columns: [{ label: 'Código', kind: 'code' }, { label: 'Cliente' }, { label: 'Moneda' }, ...set.labels.map((label) => ({ label, kind: 'money' as const })), { label: 'Total', kind: 'money' }],
    groups: [{ rows: customers.map((items) => [items[0].customerId, items[0].customerName, items[0].currencyAbbreviation,
      ...bucketAmounts(items.map((line) => ({ days: line.days, amount: line.amount })), set.limits), sum(items.map((line) => line.amount))]) }],
    total: ['', 'Totales', '', ...grand, total], percent: percentRow(grand, total, 3),
  }
}

/** CXCREPCOBROS014: cobros por vendedor con tramos 1-8, 9-15, 16-30, 31-60, 61-90 y más de 90 días. */
export function collectionSellerTable(data: CxcCollectionDetailsReport): FrxTable {
  const sellers = [...groupBy(data.lines, (line) => `${line.sellerId}|${line.sellerName}`).values()]
    .sort((left, right) => left[0].sellerName.localeCompare(right[0].sellerName, 'es'))
  const columns: FrxColumn[] = [{ label: 'Factura', kind: 'code' }, { label: 'Fecha factura' }, { label: 'Cobro', kind: 'code' }, { label: 'Fecha cobro' },
    { label: 'Días', kind: 'int' }, { label: 'Cliente' }, { label: 'Monto', kind: 'money' }]
  return {
    columns,
    groups: sellers.map((lines) => {
      const active = lines.filter((line) => !line.cancelled)
      const amounts = bucketAmounts(active.map((line) => ({ days: line.days, amount: line.amount })), collectorBuckets.limits)
      const total = sum(active.map((line) => line.amount))
      return {
        heading: `${lines[0].sellerName || 'Sin vendedor'} [${lines[0].sellerId}] · ${new Set(lines.map((line) => line.collection)).size} cobros`,
        rows: lines.map((line) => [line.invoice, formatDate(line.invoiceDate), line.collection, formatDate(line.collectionDate), line.days,
          `[${line.customerId}] ${line.customerName}`, line.cancelled ? 'N U L O' : line.amount]),
        subtotal: ['', '', '', '', null, 'Total vendedor', total],
        note: collectorBuckets.labels.map((label, index) => `${label} días: ${amounts[index].toFixed(2)} (${percent(amounts[index], total)})`).join(' · '),
      }
    }),
    total: ['', '', '', '', null, 'Total general', data.amount],
  }
}

/** CXCREPCOBROS013: cobros agrupados por período (mes del cobro). */
export function collectionPeriodTable(data: CxcCollectionDetailsReport): FrxTable {
  const periods = [...groupBy(data.lines, (line) => line.period).entries()].sort(([left], [right]) => left.localeCompare(right))
  return {
    columns: [{ label: 'Cobro', kind: 'code' }, { label: 'Fecha' }, { label: 'Factura', kind: 'code' }, { label: 'Fecha factura' }, { label: 'Días', kind: 'int' },
      { label: 'Moneda' }, { label: 'Monto', kind: 'money' }, { label: 'Cliente' }],
    groups: periods.map(([period, lines]) => ({
      heading: `Período: ${periodLabel(period)}`,
      rows: lines.map((line) => [line.collection, formatDate(line.collectionDate), line.invoice, formatDate(line.invoiceDate), line.days,
        line.currencyAbbreviation, line.cancelled ? 'N U L O' : line.amount, `[${line.customerId}] ${line.customerName}`]),
      subtotal: ['', '', '', '', null, 'Total', sum(lines.filter((line) => !line.cancelled).map((line) => line.amount)), ''],
    })),
    total: [`${data.collections} cobros`, '', '', '', null, 'Total general', data.amount, ''],
  }
}

/** CXCREPCOBROS012/003: cobros por vendedor con la comisión guardada en el detalle (moncom). */
export function collectionCommissionTable(data: CxcCollectionDetailsReport): FrxTable {
  const sellers = [...groupBy(data.lines, (line) => `${line.sellerId}|${line.sellerName}`).values()]
  return {
    columns: [{ label: 'Cliente' }, { label: 'Cobro', kind: 'code' }, { label: 'Fecha' }, { label: 'Factura', kind: 'code' }, { label: 'Días', kind: 'int' },
      { label: 'Monto', kind: 'money' }, { label: 'Comisión', kind: 'money' }],
    groups: sellers.map((lines) => {
      const active = lines.filter((line) => !line.cancelled)
      return {
        heading: `${lines[0].sellerName || 'Sin vendedor'} [${lines[0].sellerId}]`,
        rows: lines.map((line) => [line.customerName, line.collection, formatDate(line.collectionDate), line.invoice, line.days,
          line.cancelled ? 'N U L O' : line.amount, line.cancelled ? 0 : line.commission]),
        subtotal: ['Totales', '', '', '', null, sum(active.map((line) => line.amount)), sum(active.map((line) => line.commission))],
      }
    }),
    total: ['Total general', '', '', '', null, data.amount, sum(activeDetails(data).map((line) => line.commission))],
    notes: ['La comisión es la guardada en cada cobro (cxcdbfdetcobros.moncom). Para calcularla con un porcentaje use Facturación → Comisiones (CXCREPCOMISIONES001/004/005).'],
  }
}

type CollectionLine = CxcCollectionsReport['lines'][number]
/** CXCREPCOBROS002: cobros por vendedor; SubTotal = neto + descuento − cargo como el FRX. */
export function collectionsBySellerTable(data: CxcCollectionsReport): FrxTable {
  const sellers = [...groupBy(data.lines, (line) => `${line.sellerId}|${line.sellerName}`).values()]
    .sort((left, right) => left[0].sellerName.localeCompare(right[0].sellerName, 'es'))
  const row = (line: CollectionLine): Cell[] => [line.document, formatDate(line.date), line.reference, `[${line.customerId}] ${line.customerName}`,
    line.currencyAbbreviation, round2(line.net + line.discount - (line.charge ?? 0)), line.charge ?? 0, line.discount, line.cancelled ? 'N U L O' : line.net]
  const totals = (lines: CollectionLine[]): Cell[] => {
    const active = lines.filter((line) => !line.cancelled)
    return ['', '', '', `${active.length} cobros`, 'Totales', sum(active.map((line) => line.net + line.discount - (line.charge ?? 0))),
      sum(active.map((line) => line.charge ?? 0)), sum(active.map((line) => line.discount)), sum(active.map((line) => line.net))]
  }
  return {
    columns: [{ label: 'Documento', kind: 'code' }, { label: 'Fecha' }, { label: 'Ref.' }, { label: 'Cliente' }, { label: 'Moneda' },
      { label: 'SubTotal', kind: 'money' }, { label: 'Cargo', kind: 'money' }, { label: 'Desc.', kind: 'money' }, { label: 'Neto', kind: 'money' }],
    groups: sellers.map((lines) => ({ heading: `${lines[0].sellerName || 'Sin vendedor'} [${lines[0].sellerId}]`, rows: lines.map(row), subtotal: totals(lines) })),
    total: totals(data.lines),
  }
}

/** CXCREPCOBROS004: cobros con su tipo de pago (cxcdbfcobros.notPag). */
export function collectionsByPaymentNoteTable(data: CxcCollectionsReport): FrxTable {
  const lines = [...data.lines].sort((left, right) => (left.paymentNote ?? '').localeCompare(right.paymentNote ?? '', 'es') || left.document.localeCompare(right.document))
  return {
    columns: [{ label: 'Tipo de pago' }, { label: 'Cobro', kind: 'code' }, { label: 'Fecha' }, { label: 'Cliente' }, { label: 'Moneda' }, { label: 'Monto', kind: 'money' }],
    groups: [{ rows: lines.map((line) => [line.paymentNote ?? '', line.document, formatDate(line.date), `[${line.customerId}] ${line.customerName}`,
      line.currencyAbbreviation, line.cancelled ? 'NULO' : line.net]) }],
    total: ['', `${data.activeCount} cobros`, '', '', 'Totales', data.net],
  }
}

// ---------- Registros de facturas ----------

type RecordLine = CxcInvoiceRecordsReport['lines'][number]
const recordTotals = (lines: RecordLine[]) => {
  const active = lines.filter((line) => !line.cancelled)
  return [sum(active.map((line) => line.exempt)), sum(active.map((line) => line.taxed)), sum(active.map((line) => line.itbis)), sum(active.map((line) => line.total))]
}

/** CXCREPREGISTROS002: registros agrupados por cliente; Días = desde la fecha del registro hasta la generación. */
export function recordsByCustomerTable(data: CxcInvoiceRecordsReport): FrxTable {
  const customers = [...groupBy(data.lines, (line) => String(line.customerId)).values()]
    .sort((left, right) => left[0].customerName.localeCompare(right[0].customerName, 'es'))
  const today = data.generatedAt.slice(0, 10)
  return {
    columns: [{ label: 'Fecha' }, { label: 'Documento', kind: 'code' }, { label: 'Días', kind: 'int' }, { label: 'Referencia' }, { label: 'NCF', kind: 'code' },
      { label: 'Exento', kind: 'money' }, { label: 'Gravado', kind: 'money' }, { label: 'ITBIS', kind: 'money' }, { label: 'Monto', kind: 'money' }],
    groups: customers.map((lines) => ({
      heading: `[${lines[0].customerId}] ${lines[0].customerName} · ${lines.length} registros`,
      rows: lines.map((line) => [formatDate(line.date), line.document, daysBetween(line.date, today), line.reference, line.ncf, line.exempt, line.taxed, line.itbis,
        line.cancelled ? 'NULO' : line.total]),
      subtotal: ['', '', null, '', 'Total cliente', ...recordTotals(lines)],
    })),
    total: ['', `${customers.length} clientes`, null, '', 'Total general', ...recordTotals(data.lines)],
  }
}

/** CXCREPREGISTROS003: detalle con referencia, vencimiento y vendedor. */
export function recordsDetailTable(data: CxcInvoiceRecordsReport): FrxTable {
  return {
    columns: [{ label: 'Fecha' }, { label: 'Registro', kind: 'code' }, { label: 'Referencia' }, { label: 'Vence' }, { label: 'Cliente' }, { label: 'Vendedor' },
      { label: 'NCF', kind: 'code' }, { label: 'Exento', kind: 'money' }, { label: 'Gravado', kind: 'money' }, { label: 'ITBIS', kind: 'money' }, { label: 'Monto', kind: 'money' }],
    groups: [{ rows: data.lines.map((line) => [formatDate(line.date), line.document, line.reference, formatDate(line.dueDate), `[${line.customerId}] ${line.customerName}`,
      line.sellerName, line.ncf, line.exempt, line.taxed, line.itbis, line.cancelled ? 'NULO' : line.total]) }],
    total: ['', `${data.activeCount} registros`, '', '', '', '', 'Total general', data.exempt, data.taxed, data.itbis, data.total],
  }
}

// ---------- Clientes ----------

type DirectoryLine = CxcCustomerDirectoryReport['lines'][number]

/** CXCREPCLIENTES004/008: plantilla (ficha) de cada cliente con sus catálogos. */
export function customerCards(lines: DirectoryLine[], profiles: CxcCustomerProfile[]): FrxCard[] {
  const byId = profileMap(profiles)
  const money = (value: number) => value.toLocaleString('es-DO', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
  return lines.map((line) => {
    const profile = byId.get(line.customerId)
    return {
      customerId: line.customerId, title: `[${line.customerId}] ${line.name}`, cancelled: line.cancelled,
      fields: [
        ['RNC', line.rnc], ['Dirección', [line.address, line.city].filter(Boolean).join(', ')], ['Teléfono', line.phone], ['Celular', line.cellphone],
        ['Fax', profile?.fax ?? ''], ['Correo', line.email], ['Condición', line.condition], ['Límite de crédito', money(line.creditLimit)],
        ['Balance en la empresa', money(profile?.companyBalance ?? 0)],
        ['NCF', `${profile?.ncfTypeName || 'Tipo'} [${String(line.ncfTypeId).padStart(2, '0')}]`], ['Tipo', line.customerType], ['Ruta', line.route],
        ['Vendedor', line.sellerName], ['Sector', line.sector], ['Representante', profile?.representative ?? ''],
        ['ITBIS', line.chargesItbis ? 'Sí ITBIS' : 'No ITBIS'], ['Cuenta', line.uncollectible ? 'Cuenta incobrable' : 'Cuenta cobrable'],
      ] as [string, string][],
    }
  })
}

/** CXCREPCLIENTES005: código, nombre y balance (de la empresa, no balcli compartido). */
export function customerBalanceTable(lines: DirectoryLine[], profiles: CxcCustomerProfile[]): FrxTable {
  const byId = profileMap(profiles)
  const rows = lines.map((line) => [line.customerId, line.name, byId.get(line.customerId)?.companyBalance ?? 0] as Cell[])
  return {
    columns: [{ label: 'Código', kind: 'code' }, { label: 'Nombre' }, { label: 'Balance', kind: 'money' }],
    groups: [{ rows }], total: ['', `${lines.length} clientes`, sum(rows.map((row) => Number(row[2])))],
    notes: ['Balance = suma de balreg de los registros activos del cliente en esta empresa.'],
  }
}

/** CXCREPCLIENTES009: clientes sin movimiento por vendedor con última venta y días transcurridos. */
export function inactiveCustomersTable(data: CxcCustomerDirectoryReport): FrxTable {
  const today = data.generatedAt.slice(0, 10)
  const sellers = [...groupBy(data.lines, (line) => line.sellerName || 'Sin vendedor').entries()].sort(([left], [right]) => left.localeCompare(right, 'es'))
  return {
    columns: [{ label: 'Código', kind: 'code' }, { label: 'Cliente' }, { label: 'Última venta' }, { label: 'Días transc.', kind: 'int' }, { label: 'Teléfono' }, { label: 'Estado' }],
    groups: sellers.map(([seller, lines]) => ({
      heading: seller,
      rows: lines.map((line) => [line.customerId, line.name, formatDate(line.lastInvoiceDate), line.lastInvoiceDate ? daysBetween(line.lastInvoiceDate, today) : null,
        line.phone, line.cancelled ? 'N U L O' : '']),
      subtotal: ['', 'Clientes activos', '', lines.filter((line) => !line.cancelled).length, '', ''],
    })),
    total: ['', 'Clientes activos', '', data.activeCount, '', ''],
  }
}

/** CXCREPETIQUETAS001: empresa, teléfono, código de barras del cliente (9 posiciones) y nombre en dos líneas de 26. */
export function customerLabels(lines: DirectoryLine[], company: CxcCompany, copies: number): FrxLabel[] {
  return lines.filter((line) => !line.cancelled).flatMap((line) => Array.from({ length: copies }, (_, copy) => ({
    key: `${line.customerId}-${copy}`, company: company.name.slice(0, 28), phone: company.phone.slice(0, 18),
    barcode: String(line.customerId), line1: line.name.slice(0, 26).trim(), line2: line.name.slice(26, 52).trim(),
  })))
}

// ---------- Historial y resumen ----------

/** CXCREPHISTORIALCLIENTE003 (ventas), 004 (notas) y 006 (pedidos). */
export function customerHistoryTable(data: CxcCustomerHistoryReport): FrxTable {
  const nulo = (line: CxcCustomerHistoryReport['lines'][number], value: number): Cell => (line.cancelled ? 'N' : value)
  if (data.section === 'notes') return {
    columns: [{ label: 'Documento', kind: 'code' }, { label: 'Fecha' }, { label: 'Tipo' }, { label: 'Factura', kind: 'code' }, { label: 'NCF', kind: 'code' },
      { label: 'Concepto' }, { label: 'Monto', kind: 'money' }],
    groups: [{ rows: data.lines.map((line) => [line.document, formatDate(line.date), line.type, line.related, line.ncf, line.concept, nulo(line, line.total)]) }],
    total: [`${data.activeCount} registros`, '', '', '', '', 'Total', data.total],
  }
  if (data.section === 'orders') return {
    columns: [{ label: 'Factura', kind: 'code' }, { label: 'Pedido', kind: 'code' }, { label: 'Fecha' }, { label: 'Sucursal' },
      { label: 'Sub total', kind: 'money' }, { label: 'Descuento', kind: 'money' }, { label: 'Total', kind: 'money' }],
    groups: [{ rows: data.lines.map((line) => [line.related, line.document, formatDate(line.date), line.branch, line.subtotal, line.discount, nulo(line, line.total)]) }],
    total: [`${data.activeCount} registros`, '', '', 'Total general', data.subtotal, data.discount, data.total],
  }
  return {
    columns: [{ label: 'Factura', kind: 'code' }, { label: 'Fecha' }, { label: 'Referencia' }, { label: 'NCF', kind: 'code' }, { label: 'Sucursal' }, { label: 'Total', kind: 'money' }],
    groups: [{ rows: data.lines.map((line) => [line.document, formatDate(line.date), line.reference, line.ncf, line.branch, nulo(line, line.total)]) }],
    total: [`${data.activeCount} registros`, '', '', '', 'Total', data.total],
  }
}

/** CXCREPCXCDETALLE: descripción y total; el balance final debe ser balance anterior + débitos − créditos. */
export function summaryTable(data: CxcSummaryReport): FrxTable {
  return {
    columns: [{ label: 'Descripción' }, { label: 'Total', kind: 'money' }],
    groups: [{ rows: data.lines.map((line) => [line.description, line.total]) }],
    notes: [data.difference === 0 ? 'El balance final cuadra con el balance anterior más los movimientos del período.'
      : `Diferencia sin explicar: ${data.difference.toFixed(2)} (documentos fuera del universo del procedimiento de balance).`],
  }
}

// ---------- CSV ----------

export function frxCsv(output: FrxOutput): string {
  if (output.type === 'table') {
    const { table } = output
    const rows: Cell[][] = []
    for (const group of table.groups) {
      if (group.heading) rows.push([group.heading])
      rows.push(...group.rows)
      if (group.subtotal) rows.push(group.subtotal)
      if (group.note) rows.push([group.note])
    }
    if (table.total) rows.push(table.total)
    if (table.percent) rows.push(table.percent)
    return toCsv(table.columns.map((column) => column.label), rows)
  }
  if (output.type === 'letters') {
    const headers = ['Código', 'Cliente', ...(output.letters[0]?.columns.map((column) => column.label) ?? [])]
    return toCsv(headers, output.letters.flatMap((letter) => letter.rows.map((row) => [letter.customerId, letter.name, ...row])))
  }
  if (output.type === 'cards') {
    const headers = ['Cliente', 'Estado', ...(output.cards[0]?.fields.map(([label]) => label) ?? [])]
    return toCsv(headers, output.cards.map((card) => [card.title, card.cancelled ? 'Nulo' : 'Activo', ...card.fields.map(([, value]) => value)]))
  }
  return toCsv(['Código', 'Línea 1', 'Línea 2'], output.labels.map((label) => [label.barcode, label.line1, label.line2]))
}
