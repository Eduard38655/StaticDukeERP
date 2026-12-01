import type { CxcQuery } from './cxcReportsApi'
import type { AgingBuckets } from './cxcFrxFormats'

export type CxcReportKind = 'balance' | 'statement' | 'movements' | 'invoice-records' | 'collections' | 'notes' | 'other-income' | 'returned-checks'
  | 'advances' | 'deposits' | 'future-checks' | 'customer-directory' | 'payment-agreements'
  | 'collection-details' | 'customer-history' | 'cxc-summary' | 'customer-labels'
/** Formatos del balance a una fecha; cada uno reproduce uno o varios FRX (ver cxcFrxCatalog). */
export type BalanceFormat = 'detail' | 'aging' | 'summary' | 'agingBySeller' | 'agingSellerSummary' | 'agingByRoute' | 'agingRouteSummary'
  | 'lastPayment' | 'oldest' | 'dueList' | 'overdueCustomers' | 'movements' | 'movementsBySeller' | 'statementLetter' | 'collectionLetter'
  | 'depositLetter'

/** Códigos legacy de nomdbfpermisos que habilitan cada reporte (cualquiera basta). */
export const cxcReports: { kind: CxcReportKind; title: string; description: string; codes: number[] }[] = [
  { kind: 'customer-directory', title: 'Clientes', description: 'Directorio de clientes y clasificaciones, con agrupación y límite de crédito.', codes: [50] },
  { kind: 'payment-agreements', title: 'Acuerdo de pagos', description: 'Compromisos de pago por fecha y cliente.', codes: [55, 118] },
  { kind: 'balance', title: 'Balance a una fecha', description: 'Cuentas por cobrar, antigüedad de saldos y resumen por cliente.', codes: [56, 52] },
  { kind: 'statement', title: 'Estado de cuenta', description: 'Documentos pendientes de un cliente con balance acumulado.', codes: [55] },
  { kind: 'movements', title: 'Movimientos por cliente', description: 'Facturas, cobros y notas con balance anterior y acumulado.', codes: [118] },
  { kind: 'invoice-records', title: 'Registros de facturas', description: 'Facturas, registros CxC y cheques devueltos por período.', codes: [51] },
  { kind: 'collections', title: 'Cobros de facturas', description: 'Recibos de ingreso por período, forma de pago y retenciones.', codes: [53] },
  { kind: 'notes', title: 'Notas de débito / crédito', description: 'Notas por período con la factura y el NCF que modifican.', codes: [54] },
  { kind: 'other-income', title: 'Otros ingresos', description: 'Ingresos que no son cobros de facturas, por período o por tipo.', codes: [57] },
  { kind: 'returned-checks', title: 'Cheques devueltos', description: 'Cheques devueltos con banco, cargo y balance pendiente.', codes: [63, 49] },
  { kind: 'advances', title: 'Cobros por adelantado', description: 'Anticipos de clientes con lo aplicado a facturas y el balance pendiente.', codes: [108, 110, 106] },
  { kind: 'deposits', title: 'Depósitos por cobros', description: 'Depósitos bancarios de cobros en efectivo y cheques.', codes: [53, 60] },
  { kind: 'future-checks', title: 'Cheques futuros', description: 'Cheques posfechados por fecha de registro o de depósito.', codes: [107, 109, 104] },
  { kind: 'collection-details', title: 'Cobros detallados', description: 'Facturas cobradas en cada recibo: detalle, antigüedad, vendedor, período y comisión guardada.', codes: [53] },
  { kind: 'customer-history', title: 'Historial del cliente', description: 'Ventas, notas de débito/crédito y pedidos de un cliente.', codes: [118, 55] },
  { kind: 'cxc-summary', title: 'Estado de cuentas por cobrar', description: 'Balance anterior, movimientos del período y balance final de la cartera.', codes: [56, 52] },
  { kind: 'customer-labels', title: 'Etiquetas de clientes', description: 'Etiquetas con código de barras del cliente para expedientes y despachos.', codes: [50] },
]
export const cxcReportCodes = [...new Set(cxcReports.flatMap((report) => report.codes))]

export interface CustomerFilters {
  customerId: string; customerTypeId: string; sellerId: string; cityId: string; routeId: string; sectorId: string
  uncollectible: 'all' | 'yes' | 'no'; currency: string
}
export interface RecordTypeFilters { includeCxcRecords: boolean; includeSales: boolean; includeReturnedChecks: boolean }
export interface BalanceFilters extends CustomerFilters, RecordTypeFilters {
  asOf: string; dueFrom: string; dueTo: string; maturity: 'all' | 'overdue' | 'current'
  balance: 'all' | 'positive' | 'negative' | 'zero' | 'nonzero'; orderBy: 'name' | 'code'; format: BalanceFormat
  /** Tramos de antigüedad de la presentación y días de atraso (CXCREPBALANCEFECHA015): no se envían a la API. */
  buckets: AgingBuckets; lateDays: string
}
export interface StatementFilters { customerId: string; currency: string }
export interface MovementsFilters { customerId: string; from: string; to: string; currency: string }
export interface InvoiceRecordsFilters extends CustomerFilters, RecordTypeFilters {
  from: string; to: string; status: 'all' | 'active' | 'cancelled'; ncf: 'all' | 'with' | 'without'
  amountOperator: 'all' | 'greater' | 'less' | 'equal'; amount: string; orderBy: 'date' | 'document' | 'customer'
  layout: 'list' | 'byCustomer' | 'detail'
}
export interface CollectionsFilters extends CustomerFilters {
  from: string; to: string; status: 'all' | 'active' | 'cancelled'; returnedCheck: 'all' | 'yes' | 'no'
  onlyCash: boolean; onlyChecks: boolean; onlyTransfers: boolean; onlyCards: boolean; orderBy: 'date' | 'document' | 'customer'
  layout: 'list' | 'bySeller' | 'byPaymentNote'
}
export interface NotesFilters extends CustomerFilters {
  from: string; to: string; noteType: 'credit' | 'debit'; includeReturns: boolean; days: 'all' | 'upTo30' | 'over30'
  ncf: 'all' | 'with' | 'without'; status: 'all' | 'active' | 'cancelled'; orderBy: 'date' | 'document' | 'customer'
}
export interface OtherIncomeFilters {
  from: string; to: string; name: string; incomeTypeId: string; status: 'all' | 'active' | 'cancelled'; currency: string
  orderBy: 'date' | 'document' | 'name'; format: 'list' | 'byType'
}
export interface ReturnedChecksFilters extends CustomerFilters {
  from: string; to: string; status: 'all' | 'active' | 'cancelled'; orderBy: 'date' | 'document' | 'customer'
}
export interface AdvancesFilters {
  from: string; to: string; customerId: string; status: 'all' | 'active' | 'cancelled'; currency: string
  onlyWithBalance: boolean; orderBy: 'date' | 'document' | 'customer'
}
export interface DepositsFilters {
  from: string; to: string; accountId: string; currency: string; status: 'all' | 'active' | 'cancelled'; orderBy: 'date' | 'document'
}
export interface FutureChecksFilters extends CustomerFilters {
  from: string; to: string; dateField: 'registered' | 'deposit'; state: 'all' | 'pending' | 'cashed'
  status: 'all' | 'active' | 'cancelled'; orderBy: 'date' | 'deposit' | 'customer'
}
export type CustomerDirectoryGroup = 'none' | 'city' | 'type' | 'seller' | 'route' | 'priceLevel'
export interface CustomerDirectoryFilters extends Omit<CustomerFilters, 'currency'> {
  codeFrom: string; codeTo: string; joinedFrom: string; joinedTo: string; name: string; conditionId: string; ncfTypeId: string
  status: 'all' | 'active' | 'cancelled'; itbis: 'all' | 'yes' | 'no'; movement: 'all' | 'with' | 'without'
  groupBy: CustomerDirectoryGroup; orderBy: 'name' | 'code'
  layout: 'list' | 'card' | 'balance' | 'inactive'
}
export interface CustomerLabelsFilters extends Omit<CustomerDirectoryFilters, 'layout'> { copies: string }
export type CollectionDetailsFormat = 'detail' | 'aging' | 'bySeller' | 'byPeriod' | 'commission'
export interface CollectionDetailsFilters extends CustomerFilters {
  from: string; to: string; status: 'all' | 'active' | 'cancelled'; orderBy: 'date' | 'document' | 'customer' | 'seller'
  format: CollectionDetailsFormat
}
export interface CustomerHistoryFilters {
  customerId: string; from: string; to: string; section: 'sales' | 'notes' | 'orders'; status: 'all' | 'active' | 'cancelled'
}
export interface CxcSummaryFilters { from: string; to: string; currency: string }
export interface PaymentAgreementsFilters {
  from: string; to: string; customerId: string; name: string; status: 'all' | 'active' | 'cancelled'
  situation: 'all'; orderBy: 'date' | 'customer'
}
export interface CxcFilters {
  'customer-directory': CustomerDirectoryFilters; 'payment-agreements': PaymentAgreementsFilters
  balance: BalanceFilters; statement: StatementFilters; movements: MovementsFilters
  'invoice-records': InvoiceRecordsFilters; collections: CollectionsFilters; notes: NotesFilters
  'other-income': OtherIncomeFilters; 'returned-checks': ReturnedChecksFilters
  advances: AdvancesFilters; deposits: DepositsFilters; 'future-checks': FutureChecksFilters
  'collection-details': CollectionDetailsFilters; 'customer-history': CustomerHistoryFilters; 'cxc-summary': CxcSummaryFilters
  'customer-labels': CustomerLabelsFilters
}

export function isoDate(value: Date): string {
  const pad = (part: number) => String(part).padStart(2, '0')
  return `${value.getFullYear()}-${pad(value.getMonth() + 1)}-${pad(value.getDate())}`
}

const customerDefaults: CustomerFilters = {
  customerId: '', customerTypeId: '', sellerId: '', cityId: '', routeId: '', sectorId: '', uncollectible: 'all', currency: '1',
}
const recordDefaults: RecordTypeFilters = { includeCxcRecords: true, includeSales: true, includeReturnedChecks: true }

/** Valores iniciales tomados de las pantallas legacy (estatus «No canceladas», balance «Diferente de cero», moneda RD$). */
export function defaultCxcFilters(today: Date): CxcFilters {
  const day = isoDate(today)
  const firstOfMonth = isoDate(new Date(today.getFullYear(), today.getMonth(), 1))
  const directory = { customerId: '', customerTypeId: '', sellerId: '', cityId: '', routeId: '', sectorId: '', uncollectible: 'all' as const,
    codeFrom: '', codeTo: '', joinedFrom: '', joinedTo: '', name: '', conditionId: '', ncfTypeId: '',
    status: 'all' as const, itbis: 'all' as const, movement: 'all' as const, groupBy: 'none' as const, orderBy: 'name' as const }
  return {
    'customer-directory': { ...directory, layout: 'list' },
    'customer-labels': { ...directory, status: 'active', copies: '1' },
    'collection-details': { ...customerDefaults, from: firstOfMonth, to: day, status: 'active', orderBy: 'date', format: 'detail' },
    'customer-history': { customerId: '', from: '', to: day, section: 'sales', status: 'all' },
    'cxc-summary': { from: firstOfMonth, to: day, currency: '1' },
    'payment-agreements': { from: firstOfMonth, to: day, customerId: '', name: '', status: 'active', situation: 'all', orderBy: 'customer' },
    balance: { ...customerDefaults, ...recordDefaults, asOf: day, dueFrom: '', dueTo: '', maturity: 'all', balance: 'nonzero', orderBy: 'name', format: 'detail', buckets: 'standard', lateDays: '0' },
    statement: { customerId: '', currency: '1' },
    movements: { customerId: '', from: '', to: day, currency: '1' },
    'invoice-records': { ...customerDefaults, ...recordDefaults, from: firstOfMonth, to: day, status: 'active', ncf: 'all', amountOperator: 'all', amount: '', orderBy: 'date', layout: 'list' },
    collections: { ...customerDefaults, from: firstOfMonth, to: day, status: 'all', returnedCheck: 'all', onlyCash: false, onlyChecks: false, onlyTransfers: false, onlyCards: false, orderBy: 'date', layout: 'list' },
    notes: { ...customerDefaults, from: firstOfMonth, to: day, noteType: 'credit', includeReturns: true, days: 'all', ncf: 'all', status: 'all', orderBy: 'date' },
    'other-income': { from: firstOfMonth, to: day, name: '', incomeTypeId: '', status: 'all', currency: '1', orderBy: 'date', format: 'list' },
    'returned-checks': { ...customerDefaults, from: '', to: day, status: 'active', orderBy: 'date' },
    advances: { from: firstOfMonth, to: day, customerId: '', status: 'all', currency: '1', onlyWithBalance: false, orderBy: 'date' },
    deposits: { from: firstOfMonth, to: day, accountId: '', currency: '', status: 'active', orderBy: 'date' },
    'future-checks': { ...customerDefaults, from: firstOfMonth, to: day, dateField: 'registered', state: 'all', status: 'active', orderBy: 'deposit' },
  }
}

const validDate = (value: string) => /^\d{4}-\d{2}-\d{2}$/.test(value) && !Number.isNaN(Date.parse(`${value}T00:00:00`))
const days = (from: string, to: string) => Math.round((Date.parse(`${to}T00:00:00`) - Date.parse(`${from}T00:00:00`)) / 86_400_000)
const anyRecordType = (filters: RecordTypeFilters) => filters.includeCxcRecords || filters.includeSales || filters.includeReturnedChecks
function rangeError(from: string, to: string): string | null {
  if (!validDate(from) || !validDate(to)) return 'Indica la fecha inicial y la fecha final.'
  if (from > to) return 'La fecha inicial no puede ser posterior a la final.'
  if (days(from, to) > 365) return 'El rango máximo es de 366 días.'
  return null
}

export function cxcFilterError<K extends CxcReportKind>(kind: K, filters: CxcFilters[K]): string | null {
  switch (kind) {
    case 'customer-directory':
    case 'customer-labels': {
      const value = filters as CustomerDirectoryFilters
      if ((value.codeFrom && !/^[1-9]\d*$/.test(value.codeFrom)) || (value.codeTo && !/^[1-9]\d*$/.test(value.codeTo))) return 'Los códigos deben ser enteros mayores que cero.'
      if (value.codeFrom && value.codeTo && Number(value.codeFrom) > Number(value.codeTo)) return 'El código inicial no puede ser mayor que el final.'
      if ((value.joinedFrom && !validDate(value.joinedFrom)) || (value.joinedTo && !validDate(value.joinedTo))) return 'Revisa las fechas de ingreso.'
      if (value.joinedFrom && value.joinedTo && value.joinedFrom > value.joinedTo) return 'La fecha de ingreso inicial no puede ser posterior a la final.'
      if (value.name.trim().length > 100) return 'El nombre admite hasta 100 caracteres.'
      if (kind === 'customer-labels' && !/^([1-9]|[1-4]\d|50)$/.test((filters as CustomerLabelsFilters).copies)) return 'Indica de 1 a 50 copias por cliente.'
      return null
    }
    case 'customer-history': {
      const value = filters as CustomerHistoryFilters
      if (!value.customerId) return 'Selecciona el cliente.'
      if (!validDate(value.to) || (value.from && !validDate(value.from))) return 'Revisa las fechas.'
      return value.from && value.from > value.to ? 'La fecha inicial no puede ser posterior a la final.' : null
    }
    case 'payment-agreements': {
      const value = filters as PaymentAgreementsFilters
      if (value.situation !== 'all') return 'La situación disponible es Todos.'
      if (value.name.trim().length > 100) return 'El nombre admite hasta 100 caracteres.'
      return rangeError(value.from, value.to)
    }
    case 'balance': {
      const value = filters as BalanceFilters
      if (!validDate(value.asOf)) return 'Indica la fecha de corte.'
      if ((value.dueFrom && !validDate(value.dueFrom)) || (value.dueTo && !validDate(value.dueTo))) return 'Revisa las fechas de vencimiento.'
      if (value.dueFrom && value.dueTo && value.dueFrom > value.dueTo) return 'El vencimiento inicial no puede ser posterior al final.'
      if (value.format === 'overdueCustomers' && !/^\d{1,4}$/.test(value.lateDays)) return 'Indica los días de atraso (entero de 0 a 9999).'
      return anyRecordType(value) ? null : 'Selecciona al menos un tipo de registro.'
    }
    case 'statement':
      return (filters as StatementFilters).customerId ? null : 'Selecciona el cliente.'
    case 'movements': {
      const value = filters as MovementsFilters
      if (!value.customerId) return 'Selecciona el cliente.'
      if (!validDate(value.to) || (value.from && !validDate(value.from))) return 'Revisa las fechas.'
      return value.from && value.from > value.to ? 'La fecha inicial no puede ser posterior a la final.' : null
    }
    case 'invoice-records': {
      const value = filters as InvoiceRecordsFilters
      const range = rangeError(value.from, value.to)
      if (range) return range
      if (!anyRecordType(value)) return 'Selecciona al menos un tipo de registro.'
      if (value.amountOperator !== 'all' && !(Number(value.amount) >= 0 && value.amount.trim() !== '')) return 'Indica el monto a comparar.'
      return null
    }
    case 'collections':
    case 'notes':
    case 'other-income':
    case 'advances':
    case 'deposits':
    case 'future-checks':
    case 'collection-details':
    case 'cxc-summary': {
      const value = filters as { from: string; to: string }
      return rangeError(value.from, value.to)
    }
    case 'returned-checks': {
      const value = filters as ReturnedChecksFilters
      if (!validDate(value.to) || (value.from && !validDate(value.from))) return 'Revisa las fechas.'
      return value.from && value.from > value.to ? 'La fecha inicial no puede ser posterior a la final.' : null
    }
  }
  return null
}

/** Opciones solo de presentación (formato FRX, tramos, copias): la API no las recibe. */
const presentationKeys = new Set(['format', 'layout', 'buckets', 'lateDays', 'copies'])

/** Convierte los filtros en parámetros de consulta, omitiendo los vacíos y los campos solo de presentación. */
export function cxcQuery<K extends CxcReportKind>(kind: K, filters: CxcFilters[K]): CxcQuery {
  const query: CxcQuery = {}
  for (const [key, value] of Object.entries(filters)) {
    if (presentationKeys.has(key) || value === '' || value === null || value === undefined) continue
    if (['other-income', 'customer-directory', 'payment-agreements', 'customer-labels'].includes(kind) && key === 'name') { if (String(value).trim()) query[key] = String(value).trim(); continue }
    if (kind === 'invoice-records' && key === 'amount' && (filters as InvoiceRecordsFilters).amountOperator === 'all') continue
    query[key] = String(value)
  }
  return query
}

export function formatDate(value: string | null | undefined): string {
  if (!value) return ''
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(value)
  return match ? `${match[3]}/${match[2]}/${match[1]}` : value
}

export function formatAmount(value: number): string {
  return value.toLocaleString('es-DO', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
}

type CsvCell = string | number | boolean | null | undefined
/** CSV con BOM y separador coma: Excel lo abre con acentos y montos numéricos sin separador de miles. */
export function toCsv(headers: string[], rows: CsvCell[][]): string {
  const cell = (value: CsvCell) => {
    if (value === null || value === undefined) return ''
    if (typeof value === 'number') return String(Math.round(value * 100) / 100)
    // Un texto que empieza con = + - @ se neutraliza para que Excel no lo evalúe como fórmula.
    const text = typeof value === 'boolean' ? (value ? 'Sí' : 'No') : value.replace(/^([=+\-@])/, "'$1")
    return /[",\r\n]/.test(text) ? `"${text.replace(/"/g, '""')}"` : text
  }
  return '﻿' + [headers, ...rows].map((row) => row.map(cell).join(',')).join('\r\n')
}

export function downloadCsv(fileName: string, csv: string) {
  const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }))
  const link = document.createElement('a')
  link.href = url
  link.download = fileName
  link.click()
  setTimeout(() => URL.revokeObjectURL(url), 0)
}
