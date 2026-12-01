import { getCxcBalance, getCxcCollections, getCxcCustomerDirectory, getCxcInvoiceRecords, type CxcQuery } from './cxcReportsApi'
import {
  getCxcBalanceMovements, getCxcBalanceProfiles, getCxcCollectionDetails, getCxcCustomerCards, getCxcCustomerHistory,
  getCxcSummary, type CxcCompany,
} from './cxcFrxApi'
import {
  agingTable, balanceLetters, balanceMovementsTable, collectionAgingTable, collectionCommissionTable, collectionDetailTable,
  collectionPeriodTable, collectionSellerTable, collectionsByPaymentNoteTable, collectionsBySellerTable, customerBalanceTable, customerCards,
  customerHistoryTable, customerLabels, dueListTable, inactiveCustomersTable, lastPaymentTable, oldestTable, overdueCustomersTable,
  recordsByCustomerTable, recordsDetailTable, summaryTable, type AgingBuckets, type FrxOutput, type FrxTable,
} from './cxcFrxFormats'
import type {
  BalanceFilters, BalanceFormat, CollectionDetailsFilters, CollectionDetailsFormat, CollectionsFilters, CustomerDirectoryFilters,
  CustomerLabelsFilters, CxcFilters, CxcReportKind, InvoiceRecordsFilters,
} from './cxcReportFilters'

/** Formatos del balance a una fecha con el FRX legacy que reproducen. */
export const balanceFormatCatalog: { format: BalanceFormat; title: string; frx: (buckets: AgingBuckets) => string; buckets?: AgingBuckets }[] = [
  { format: 'detail', title: 'Balance a una fecha (detalle)', frx: (buckets) => buckets === 'fifteen' ? 'CXCREPHISTORIALCLIENTE005' : 'CXCREPBALANCEFECHA001' },
  { format: 'aging', title: 'Antigüedad de saldos por cliente', frx: (buckets) => ({ standard: 'CXCREPBALANCEFECHA002', quarter: 'CXCBALANCEFECHA002', fifteen: 'CXCREPANTIGUEDA001' })[buckets] },
  { format: 'summary', title: 'Resumido por cliente (vencido / no vencido)', frx: () => 'CXCREPBALANCEFECHA003' },
  { format: 'agingBySeller', title: 'Antigüedad por vendedor', frx: (buckets) => buckets === 'quarter' ? 'CXCBALANCEFECHA006 · CXCREPCXC006 · CXCREPCXC0066' : 'CXCREPBALANCEFECHA006' },
  { format: 'agingSellerSummary', title: 'Antigüedad resumida por vendedor', frx: (buckets) => buckets === 'quarter' ? 'CXCBALANCEFECHA007 · CXCREPCXC007' : 'CXCREPBALANCEFECHA007' },
  { format: 'agingByRoute', title: 'Antigüedad por ruta', frx: () => 'CXCREPBALANCEFECHA008 · CXCBALANCEFECHA008 · CXCREPCXC008', buckets: 'quarter' },
  { format: 'agingRouteSummary', title: 'Antigüedad resumida por ruta', frx: () => 'CXCREPBALANCEFECHA009 · CXCBALANCEFECHA009 · CXCREPCXC009', buckets: 'quarter' },
  { format: 'lastPayment', title: 'Balance y último pago por cliente', frx: () => 'CXCREPBALANCEFECHA005' },
  { format: 'oldest', title: 'Factura más antigua y último pago', frx: () => 'CXCREPCXC010' },
  { format: 'dueList', title: 'Facturas por fecha de vencimiento', frx: () => 'CXCREPBALANCEFECHA010' },
  { format: 'overdueCustomers', title: 'Resumido con límite y monto en atraso', frx: () => 'CXCREPBALANCEFECHA015' },
  { format: 'movements', title: 'Pendientes con sus movimientos', frx: () => 'CXCREPBALANCEFECHA013' },
  { format: 'movementsBySeller', title: 'Pendientes con movimientos por vendedor', frx: () => 'CXCREPBALANCEFECHA014' },
  { format: 'statementLetter', title: 'Balance por cliente (carta con firmas)', frx: () => 'CXCREPBALANCEFECHA004 · CXCREPCXC004' },
  { format: 'collectionLetter', title: 'Carta de cobro', frx: () => 'CXCREPCARTA001' },
  { format: 'depositLetter', title: 'Relación de facturas depositadas para cobro', frx: () => 'CXCREPHISTORIALCLIENTE002 · CXCREPHISTORIALCLIENTE010' },
]
export const collectionDetailFormats: [CollectionDetailsFormat, string, string][] = [
  ['detail', 'Cobros detallados por recibo', 'CXCREPCOBROS010'],
  ['aging', 'Cobros por antigüedad de la factura', 'CXCREPCOBROS011'],
  ['bySeller', 'Cobros por vendedor y días', 'CXCREPCOBROS014'],
  ['byPeriod', 'Cobros por período', 'CXCREPCOBROS013'],
  ['commission', 'Cobros con comisión guardada', 'CXCREPCOBROS012 · CXCREPCOBROS003'],
]
export const collectionLayouts: [CollectionsFilters['layout'], string, string][] = [
  ['list', 'Listado de cobros', 'CXCREPCOBROS001'], ['bySeller', 'Cobros por vendedor', 'CXCREPCOBROS002'], ['byPaymentNote', 'Cobros por tipo de pago', 'CXCREPCOBROS004'],
]
export const recordLayouts: [InvoiceRecordsFilters['layout'], string, string][] = [
  ['list', 'Listado de registros', 'CXCREPREGISTROS001'], ['byCustomer', 'Registros por cliente', 'CXCREPREGISTROS002'], ['detail', 'Detalle con vencimiento y vendedor', 'CXCREPREGISTROS003'],
]
export const directoryLayouts: [CustomerDirectoryFilters['layout'], string, string][] = [
  ['list', 'Listado (general o agrupado)', 'CXCREPCLIENTES001/002/003/007'], ['card', 'Plantilla de clientes', 'CXCREPCLIENTES004 · CXCREPCLIENTES008'],
  ['balance', 'Clientes con balance', 'CXCREPCLIENTES005'], ['inactive', 'Sin movimiento por vendedor', 'CXCREPCLIENTES009'],
]

const table = (frx: string, fileName: string, value: FrxTable, landscape = true): FrxOutput => ({ type: 'table', frx, fileName, landscape, table: value })
const stamp = (generatedAt: string) => generatedAt.slice(0, 10)

export interface FrxRun { frx: FrxOutput; generatedAt: string; rows: number; title: string }

/**
 * Ejecuta los formatos FRX que no cubren las vistas originales. Devuelve null cuando el formato elegido es el de la
 * fase anterior (detalle, antigüedad estándar, resumido, listados), que siguen con CxcReportView.
 */
export async function runFrxReport(kind: CxcReportKind, filters: CxcFilters[CxcReportKind], query: CxcQuery, signal: AbortSignal,
  company: () => Promise<CxcCompany>): Promise<FrxRun | null> {
  if (kind === 'balance') {
    const value = filters as BalanceFilters
    const entry = balanceFormatCatalog.find((item) => item.format === value.format)!
    const frx = entry.frx(value.buckets)
    if (value.format === 'detail' || value.format === 'summary' || (value.format === 'aging' && value.buckets === 'standard')) return null
    if (value.format === 'movements' || value.format === 'movementsBySeller') {
      const data = await getCxcBalanceMovements(query, signal)
      return { frx: table(frx, `cxc-balance-movimientos-${data.balance.asOf}.csv`, balanceMovementsTable(data, value.format === 'movementsBySeller', value.buckets)),
        generatedAt: data.balance.generatedAt, rows: data.balance.documentCount, title: entry.title }
    }
    if (value.format === 'dueList' || value.format === 'overdueCustomers' || value.format === 'depositLetter') {
      const data = await getCxcBalanceProfiles(query, signal)
      if (value.format === 'depositLetter') return { frx: { type: 'letters', frx, fileName: `cxc-relacion-cobro-${data.balance.asOf}.csv`, letter: 'deposit', company: await company(),
        asOf: data.balance.asOf, letters: balanceLetters(data.balance, 'deposit', data.profiles) }, generatedAt: data.balance.generatedAt, rows: data.balance.customers.length, title: entry.title }
      const result = value.format === 'dueList' ? dueListTable(data.balance, data.profiles)
        : overdueCustomersTable(data.balance, data.profiles, Number(value.lateDays) || 0)
      return { frx: table(frx, `cxc-${value.format === 'dueList' ? 'vencimientos' : 'atraso'}-${data.balance.asOf}.csv`, result),
        generatedAt: data.balance.generatedAt, rows: value.format === 'dueList' ? data.balance.documentCount : data.balance.customers.length, title: entry.title }
    }
    const data = await getCxcBalance(query, signal)
    const base = { generatedAt: data.generatedAt, title: entry.title }
    if (value.format === 'statementLetter' || value.format === 'collectionLetter') return { ...base, rows: data.customers.length,
      frx: { type: 'letters', frx, fileName: `cxc-cartas-${data.asOf}.csv`, letter: value.format === 'statementLetter' ? 'statement' : 'collection',
        company: await company(), asOf: data.asOf, letters: balanceLetters(data, value.format === 'statementLetter' ? 'statement' : 'collection') } }
    const builders: Partial<Record<BalanceFormat, () => FrxTable>> = {
      aging: () => agingTable(data, 'customer', false, value.buckets),
      agingBySeller: () => agingTable(data, 'seller', false, value.buckets),
      agingSellerSummary: () => agingTable(data, 'seller', true, value.buckets),
      agingByRoute: () => agingTable(data, 'route', false, value.buckets),
      agingRouteSummary: () => agingTable(data, 'route', true, value.buckets),
      lastPayment: () => lastPaymentTable(data),
      oldest: () => oldestTable(data),
    }
    return { ...base, rows: data.customers.length, frx: table(frx, `cxc-${value.format}-${data.asOf}.csv`, builders[value.format]!(), value.format !== 'lastPayment') }
  }
  if (kind === 'collections') {
    const value = filters as CollectionsFilters
    if (value.layout === 'list') return null
    const data = await getCxcCollections(query, signal)
    const [, title, frx] = collectionLayouts.find(([layout]) => layout === value.layout)!
    return { frx: table(frx, `cxc-cobros-${value.layout}-${data.from}-${data.to}.csv`, value.layout === 'bySeller' ? collectionsBySellerTable(data) : collectionsByPaymentNoteTable(data)),
      generatedAt: data.generatedAt, rows: data.lines.length, title }
  }
  if (kind === 'invoice-records') {
    const value = filters as InvoiceRecordsFilters
    if (value.layout === 'list') return null
    const data = await getCxcInvoiceRecords(query, signal)
    const [, title, frx] = recordLayouts.find(([layout]) => layout === value.layout)!
    return { frx: table(frx, `cxc-registros-${value.layout}-${data.from}-${data.to}.csv`, value.layout === 'byCustomer' ? recordsByCustomerTable(data) : recordsDetailTable(data)),
      generatedAt: data.generatedAt, rows: data.lines.length, title }
  }
  if (kind === 'customer-directory') {
    const value = filters as CustomerDirectoryFilters
    if (value.layout === 'list') return null
    const [, title, frx] = directoryLayouts.find(([layout]) => layout === value.layout)!
    if (value.layout === 'inactive') {
      const data = await getCxcCustomerDirectory(query, signal)
      return { frx: table(frx, `cxc-clientes-sin-movimiento-${stamp(data.generatedAt)}.csv`, inactiveCustomersTable(data), false), generatedAt: data.generatedAt, rows: data.lines.length, title }
    }
    const data = await getCxcCustomerCards(query, signal)
    const generatedAt = data.directory.generatedAt
    return value.layout === 'card'
      ? { frx: { type: 'cards', frx, fileName: `cxc-plantilla-clientes-${stamp(generatedAt)}.csv`, cards: customerCards(data.directory.lines, data.profiles) }, generatedAt, rows: data.directory.lines.length, title }
      : { frx: table(frx, `cxc-clientes-balance-${stamp(generatedAt)}.csv`, customerBalanceTable(data.directory.lines, data.profiles), false), generatedAt, rows: data.directory.lines.length, title }
  }
  if (kind === 'customer-labels') {
    const value = filters as CustomerLabelsFilters
    const data = await getCxcCustomerDirectory(query, signal)
    const labels = customerLabels(data.lines, await company(), Number(value.copies) || 1)
    return { frx: { type: 'labels', frx: 'CXCREPETIQUETAS001', fileName: `cxc-etiquetas-${stamp(data.generatedAt)}.csv`, labels }, generatedAt: data.generatedAt, rows: labels.length, title: 'Etiquetas de clientes' }
  }
  if (kind === 'collection-details') {
    const value = filters as CollectionDetailsFilters
    const data = await getCxcCollectionDetails(query, signal)
    const [, title, frx] = collectionDetailFormats.find(([format]) => format === value.format)!
    const builders: Record<CollectionDetailsFormat, () => FrxTable> = {
      detail: () => collectionDetailTable(data), aging: () => collectionAgingTable(data), bySeller: () => collectionSellerTable(data),
      byPeriod: () => collectionPeriodTable(data), commission: () => collectionCommissionTable(data),
    }
    return { frx: table(frx, `cxc-cobros-${value.format}-${data.from}-${data.to}.csv`, builders[value.format]()), generatedAt: data.generatedAt, rows: data.lines.length, title }
  }
  if (kind === 'customer-history') {
    const data = await getCxcCustomerHistory(query, signal)
    const titles = { sales: ['Listado de ventas', 'CXCREPHISTORIALCLIENTE003'], notes: ['Listado de notas de débito / crédito', 'CXCREPHISTORIALCLIENTE004'], orders: ['Listado de pedidos', 'CXCREPHISTORIALCLIENTE006'] } as const
    const [title, frx] = titles[data.section]
    return { frx: table(frx, `cxc-historial-${data.customer.customerId}-${data.section}.csv`, customerHistoryTable(data), false), generatedAt: data.generatedAt, rows: data.lines.length,
      title: `${title} · [${data.customer.customerId}] ${data.customer.name}` }
  }
  if (kind === 'cxc-summary') {
    const data = await getCxcSummary(query, signal)
    return { frx: table('CXCREPCXCDETALLE', `cxc-estado-cartera-${data.from}-${data.to}.csv`, summaryTable(data), false), generatedAt: data.generatedAt, rows: data.lines.length, title: 'Estado de cuentas por cobrar' }
  }
  return null
}
