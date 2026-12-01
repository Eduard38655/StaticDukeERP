import { formatAmount, formatDate, toCsv } from '@/modules/cxcReports/cxcReportFilters'
import type { InvQuery, InvReport, InvReportColumn } from './invReportsApi'

/** Campos de filtro que puede mostrar un reporte (se conservan al cambiar de reporte). */
export type InvFilterField =
  | 'range' | 'asOf' | 'product' | 'department' | 'brand' | 'supplier' | 'customer' | 'seller' | 'route' | 'warehouse'
  | 'adjustmentType' | 'list' | 'status' | 'saleType' | 'stock' | 'search' | 'orderBy' | 'top' | 'stockCondition'
  | 'movementTypes' | 'includeServices'

export interface InvFormat { value: string; label: string; frx: string }

export type InvReportKey =
  | 'products' | 'sales' | 'salesDetail' | 'salesReturns' | 'dailyCash' | 'purchases' | 'purchaseDetail'
  | 'purchaseReturns' | 'purchaseOrders' | 'stockAsOf' | 'movements' | 'adjustments' | 'quotes' | 'salesOrders'
  | 'deliveryNotes'

export interface InvReportDefinition {
  key: InvReportKey
  endpoint: string
  /** Código legacy de invdbfprogramas; los alternativos también abren el reporte. */
  codes: number[]
  title: string
  description: string
  group: 'Inventario' | 'Ventas' | 'Compras'
  formats: InvFormat[]
  fields: InvFilterField[]
}

export const MAX_RANGE_DAYS = 366
export const MAX_MONTHLY_RANGE_DAYS = 1830

const documentFields: InvFilterField[] = ['range', 'status']

export const invReports: InvReportDefinition[] = [
  {
    key: 'products', endpoint: 'products', codes: [19], title: 'Productos', group: 'Inventario',
    description: 'Listados del maestro de productos: existencia, precios, costo, toma de inventario y mínimos.',
    formats: [
      { value: 'list', label: 'Listado de productos', frx: 'INVREPPRODUCTOS001' },
      { value: 'byDepartment', label: 'Productos por departamentos', frx: 'INVREPPRODUCTOS002' },
      { value: 'countSheet', label: 'Hojas para inventario (toma física)', frx: 'INVREPPRODUCTOS003' },
      { value: 'cost', label: 'Costo de inventario', frx: 'INVREPPRODUCTOS004' },
      { value: 'byBrand', label: 'Productos por marca', frx: 'INVREPPRODUCTOS005' },
      { value: 'stockVsSold', label: 'Existencia y cantidad vendida', frx: 'INVREPPRODUCTOS006' },
      { value: 'minimum', label: 'Existencia mínima', frx: 'INVREPPRODUCTOS007' },
      { value: 'belowMinimum', label: 'Por debajo de la existencia mínima', frx: 'INVREPPRODUCTOS0010' },
      { value: 'bySupplier', label: 'Productos por suplidores', frx: 'INVREPPRODUCTOS008' },
      { value: 'listPrices', label: 'Lista de productos (precios)', frx: 'INVREPLISTAPRODUCTOS001' },
      { value: 'listCost', label: 'Lista de productos (inventario)', frx: 'INVREPLISTAPRODUCTOS002' },
      { value: 'saleCosts', label: 'Costos por ventas', frx: 'INVREPCOSTOINVENTARIOS001' },
    ],
    fields: ['department', 'brand', 'supplier', 'product', 'search', 'stock', 'status', 'orderBy'],
  },
  {
    key: 'sales', endpoint: 'sales', codes: [21], title: 'Ventas', group: 'Ventas',
    description: 'Facturas de venta por rango de fechas con sus totales por forma de pago, cliente, vendedor o ruta.',
    formats: [
      { value: 'list', label: 'Listado de ventas', frx: 'INVREPVENTAS001' },
      { value: 'ncf', label: 'Ventas por NCF', frx: 'INVREPVENTAS002' },
      { value: 'byCustomer', label: 'Ventas por clientes', frx: 'INVREPVENTAS003' },
      { value: 'bySeller', label: 'Ventas por vendedor', frx: 'INVREPVENTAS004' },
      { value: 'profit', label: 'Reporte de utilidad', frx: 'INVREPVENTAS005' },
      { value: 'byDay', label: 'Ventas por día', frx: 'INVREPVENTAS006' },
      { value: 'byRoute', label: 'Ventas por ruta', frx: 'INVREPVENTAS007' },
      { value: 'byMonth', label: 'Ventas por mes', frx: 'INVREPVENTAS008' },
      { value: 'byNcfType', label: 'Ventas resumido por tipo de NCF', frx: 'INVREPVENTAS009' },
      { value: 'byPaymentType', label: 'Ventas por tipo de cobro', frx: 'INVREPVENTAS010' },
      { value: 'reception', label: 'Recepción de facturas', frx: 'INVREPVENTAS011' },
    ],
    fields: ['range', 'customer', 'seller', 'route', 'warehouse', 'saleType', 'status'],
  },
  {
    key: 'salesDetail', endpoint: 'sales-detail', codes: [22], title: 'Detalle de ventas', group: 'Ventas',
    description: 'Ventas por producto, resúmenes, ventas y devoluciones, productos más vendidos y últimas ventas por cliente.',
    formats: [
      { value: 'byProduct', label: 'Ventas por productos', frx: 'INVREPDETVENTAS001' },
      { value: 'productSummary', label: 'Resumen de ventas por productos', frx: 'INVREPDETVENTAS002' },
      { value: 'salesAndReturns', label: 'Ventas y devoluciones por productos', frx: 'INVREPDETVENTAS003' },
      { value: 'salesAndReturnsSummary', label: 'Ventas y devoluciones resumido', frx: 'INVREPDETVENTAS004' },
      { value: 'zeroStock', label: 'Existencia en cero con ventas', frx: 'INVREPVARIOS001' },
      { value: 'topQuantity', label: 'Más vendidos (cantidad)', frx: 'INVREPVARIOS002' },
      { value: 'topAmount', label: 'Más vendidos (monto)', frx: 'INVREPVARIOS003' },
      { value: 'topFrequency', label: 'Más vendidos (frecuencia)', frx: 'INVREPVARIOS004' },
      { value: 'lastSales', label: 'Listado de últimas ventas', frx: 'INVREPVARIOS005' },
    ],
    fields: ['range', 'product', 'department', 'brand', 'customer', 'seller', 'status'],
  },
  {
    key: 'salesReturns', endpoint: 'sales-returns', codes: [23], title: 'Devoluciones de ventas', group: 'Ventas',
    description: 'Notas de devolución de ventas con NCF, NCF afectado e ITBIS.',
    formats: [
      { value: 'list', label: 'Devoluciones de ventas', frx: 'INVREPDEVVENTAS001' },
      { value: 'compact', label: 'Devoluciones (pequeño)', frx: 'INVREPDEVVENTAS002' },
    ],
    fields: ['range', 'customer', 'seller', 'warehouse', 'status'],
  },
  {
    key: 'dailyCash', endpoint: 'daily-cash', codes: [24], title: 'Cuadre diario', group: 'Ventas',
    description: 'Ventas, cobros, otros ingresos, egresos y devoluciones del día con el total por forma de pago.',
    formats: [
      { value: 'daily', label: 'Cuadre diario', frx: 'INVREPCUADRE001' },
      { value: 'general', label: 'Cuadre diario general', frx: 'INVREPCUADRE002' },
    ],
    fields: documentFields,
  },
  {
    key: 'quotes', endpoint: 'quotes', codes: [31], title: 'Cotizaciones', group: 'Ventas',
    description: 'Cotizaciones emitidas en el rango con descuento, ITBIS y neto.',
    formats: [{ value: 'list', label: 'Listado de cotizaciones', frx: 'INVREPCOTIZACIONES001' }],
    fields: ['range', 'customer', 'seller', 'status'],
  },
  {
    key: 'salesOrders', endpoint: 'sales-orders', codes: [33], title: 'Pedidos', group: 'Ventas',
    description: 'Pedidos de clientes con totales de contado y crédito.',
    formats: [{ value: 'list', label: 'Listado de pedidos', frx: 'INVREPPEDIDOS001' }],
    fields: ['range', 'customer', 'seller', 'route', 'saleType', 'status'],
  },
  {
    key: 'deliveryNotes', endpoint: 'delivery-notes', codes: [36, 21], title: 'Conduces', group: 'Ventas',
    description: 'Conduces de entrega por documento, producto, cliente o factura con lo entregado y lo pendiente.',
    formats: [
      { value: 'list', label: 'Listado de conduces', frx: 'INVREPCONDUCES001' },
      { value: 'byProduct', label: 'Conduces por producto', frx: 'INVREPCONDUCES002' },
      { value: 'byCustomer', label: 'Conduces por cliente', frx: 'INVREPCONDUCES003' },
      { value: 'byInvoice', label: 'Detalle de conduces por factura', frx: 'INVREPCONDUCES004' },
    ],
    fields: ['range', 'customer', 'product', 'status'],
  },
  {
    key: 'purchases', endpoint: 'purchases', codes: [25], title: 'Compras', group: 'Compras',
    description: 'Facturas de compra por suplidor con subtotal, descuento, flete, ITBIS y total.',
    formats: [
      { value: 'list', label: 'Listado de compras', frx: 'INVREPCOMPRAS001' },
      { value: 'ncf', label: 'Compras N.C.F.', frx: 'INVREPCOMPRAS002' },
    ],
    fields: ['range', 'supplier', 'warehouse', 'status'],
  },
  {
    key: 'purchaseDetail', endpoint: 'purchase-detail', codes: [26], title: 'Detalle de compras', group: 'Compras',
    description: 'Productos comprados agrupados por producto con cantidad, precio e importe.',
    formats: [{ value: 'byProduct', label: 'Compras por productos', frx: 'INVREPDETCOMPRAS001' }],
    fields: ['range', 'supplier', 'product', 'department', 'brand', 'warehouse', 'status'],
  },
  {
    key: 'purchaseReturns', endpoint: 'purchase-returns', codes: [27], title: 'Devoluciones de compras', group: 'Compras',
    description: 'Devoluciones a suplidores con NCF, ITBIS y neto.',
    formats: [{ value: 'list', label: 'Devoluciones de compras', frx: 'INVREPDEVCOMPRAS001' }],
    fields: ['range', 'supplier', 'warehouse', 'status'],
  },
  {
    key: 'purchaseOrders', endpoint: 'purchase-orders', codes: [28], title: 'Órdenes de compras', group: 'Compras',
    description: 'Órdenes de compra en listado o con su detalle de productos.',
    formats: [
      { value: 'list', label: 'Órdenes de compra', frx: 'INVREPORDENES001' },
      { value: 'detail', label: 'Detalle de orden de compra', frx: 'INVREPORDENES002' },
    ],
    fields: ['range', 'supplier', 'status'],
  },
  {
    key: 'stockAsOf', endpoint: 'stock-as-of', codes: [29], title: 'Inventario a la fecha', group: 'Inventario',
    description: 'Existencia y costo del inventario a una fecha de corte (pa_inv_inventario_fecha).',
    formats: [
      { value: 'total', label: 'Inventario a una fecha', frx: 'INVREPBALANCEFECHA001' },
      { value: 'byWarehouse', label: 'Inventario a una fecha por almacén', frx: 'INVREPBALANCEFECHA002' },
    ],
    fields: ['asOf', 'warehouse', 'department', 'brand', 'product', 'stockCondition', 'orderBy'],
  },
  {
    key: 'movements', endpoint: 'movements', codes: [29, 19], title: 'Movimientos de productos', group: 'Inventario',
    description: 'Kárdex de un producto: balance anterior, entradas, salidas y acumulado (pa_inv_movimientos_inventario).',
    formats: [
      { value: 'summary', label: 'Movimientos de productos', frx: 'INVREPMOVIMIENTOS001' },
      { value: 'detailed', label: 'Movimientos de productos (detallado)', frx: 'INVREPMOVIMIENTOS002' },
    ],
    fields: ['product', 'range', 'warehouse', 'movementTypes', 'includeServices'],
  },
  {
    key: 'adjustments', endpoint: 'adjustments', codes: [30], title: 'Ajustes de inventario', group: 'Inventario',
    description: 'Ajustes de entrada y salida por tipo con su valor.',
    formats: [{ value: 'list', label: 'Ajustes', frx: 'INVREPAJUSTES001' }],
    fields: ['range', 'adjustmentType', 'warehouse', 'status'],
  },
]

export const invReportGroups = ['Inventario', 'Ventas', 'Compras'] as const
/** Códigos que abren la página de reportes (incluye etiquetas, 20, que tiene su propia ruta). */
export const invReportCodes = [...new Set([...invReports.flatMap((report) => report.codes), 20])].sort((a, b) => a - b)

export interface InvFilters {
  formats: Record<InvReportKey, string>
  from: string
  to: string
  asOf: string
  productId: string
  departmentId: string
  brandId: string
  supplierId: string
  customerId: string
  sellerId: string
  routeId: string
  warehouseId: string
  adjustmentTypeId: string
  listId: string
  status: 'all' | 'active' | 'cancelled'
  saleType: 'all' | 'cash' | 'credit'
  stock: 'all' | 'positive' | 'zero' | 'negative' | 'nonPositive' | 'nonZero'
  search: string
  orderBy: 'description' | 'code'
  top: string
  stockOperator: 'all' | 'gt' | 'lt' | 'ge' | 'le' | 'eq' | 'ne'
  stockValue: string
  includeServices: boolean
  purchases: boolean
  sales: boolean
  salesReturns: boolean
  purchaseReturns: boolean
  adjustmentsIn: boolean
  adjustmentsOut: boolean
}

export function isoDate(value: Date): string {
  const pad = (part: number) => String(part).padStart(2, '0')
  return `${value.getFullYear()}-${pad(value.getMonth() + 1)}-${pad(value.getDate())}`
}

export function defaultInvFilters(today: Date): InvFilters {
  const first = new Date(today.getFullYear(), today.getMonth(), 1)
  return {
    formats: Object.fromEntries(invReports.map((report) => [report.key, report.formats[0].value])) as Record<InvReportKey, string>,
    from: isoDate(first), to: isoDate(today), asOf: isoDate(today), productId: '', departmentId: '', brandId: '',
    supplierId: '', customerId: '', sellerId: '', routeId: '', warehouseId: '', adjustmentTypeId: '', listId: '',
    status: 'all', saleType: 'all', stock: 'all', search: '', orderBy: 'description', top: '50', stockOperator: 'all',
    stockValue: '0', includeServices: false, purchases: true, sales: true, salesReturns: true, purchaseReturns: true,
    adjustmentsIn: true, adjustmentsOut: true,
  }
}

/** Campos visibles para un reporte y formato (algunos formatos agregan o quitan filtros). */
export function fieldsFor(report: InvReportDefinition, format: string): InvFilterField[] {
  if (report.key === 'products') {
    const extra: InvFilterField[] = format === 'stockVsSold' || format === 'saleCosts' ? ['range'] : []
    if (format === 'listPrices' || format === 'listCost') return ['list']
    if (format === 'saleCosts') return ['range', 'status']
    return [...extra, ...report.fields]
  }
  if (report.key === 'salesDetail') {
    if (format === 'lastSales') return ['asOf', 'range', 'customer', 'seller', 'route']
    const aggregated = ['productSummary', 'zeroStock', 'topQuantity', 'topAmount', 'topFrequency'].includes(format)
    const fields = report.fields.filter((field) => !(aggregated && field === 'status'))
    return format.startsWith('top') ? [...fields, 'top'] : fields
  }
  if (report.key === 'sales' && ['byDay', 'byMonth', 'byNcfType', 'byPaymentType'].includes(format))
    return report.fields.filter((field) => field !== 'status')
  return report.fields
}

export function maxRangeDays(report: InvReportDefinition, format: string): number | null {
  if (report.key === 'movements') return null
  return report.key === 'sales' && format === 'byMonth' ? MAX_MONTHLY_RANGE_DAYS : MAX_RANGE_DAYS
}

const dayNumber = (value: string) => {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value)
  return match ? Date.UTC(Number(match[1]), Number(match[2]) - 1, Number(match[3])) / 86_400_000 : null
}

/** Valida en el cliente lo mismo que la API, para no enviar consultas que serán rechazadas. */
export function invFilterError(report: InvReportDefinition, filters: InvFilters): string | null {
  const format = filters.formats[report.key]
  const fields = fieldsFor(report, format)
  const lastSales = report.key === 'salesDetail' && format === 'lastSales'
  if (fields.includes('range') && !lastSales) {
    const from = dayNumber(filters.from)
    const to = dayNumber(filters.to)
    if (from === null || to === null) return 'Indique la fecha inicial y la fecha final.'
    if (from > to) return 'La fecha inicial no puede ser mayor que la final.'
    const max = maxRangeDays(report, format)
    if (max !== null && to - from >= max) return `El rango no puede superar ${max} días.`
  }
  if (lastSales && filters.from && filters.asOf && filters.from > filters.asOf)
    return 'La fecha inicial no puede ser mayor que la fecha de corte.'
  if (fields.includes('asOf') && dayNumber(filters.asOf) === null) return 'Indique la fecha de corte.'
  if (report.key === 'movements') {
    if (!filters.productId) return 'Seleccione el producto del kárdex.'
    if (!(filters.purchases || filters.sales || filters.salesReturns || filters.purchaseReturns || filters.adjustmentsIn || filters.adjustmentsOut))
      return 'Seleccione al menos un tipo de movimiento.'
  }
  if (fields.includes('list') && !filters.listId) return 'Seleccione la lista de productos.'
  if (fields.includes('top')) {
    const top = Number(filters.top)
    if (!Number.isInteger(top) || top < 1 || top > 1000) return 'La cantidad de productos debe estar entre 1 y 1000.'
  }
  if (fields.includes('stockCondition') && filters.stockOperator !== 'all' && !Number.isFinite(Number(filters.stockValue)))
    return 'Indique el valor de existencia a comparar.'
  if (filters.search.trim().length > 60) return 'La búsqueda no puede superar 60 caracteres.'
  return null
}

/** Convierte los filtros visibles del reporte en parámetros de consulta (omite vacíos y campos ocultos). */
export function invQuery(report: InvReportDefinition, filters: InvFilters): InvQuery {
  const format = filters.formats[report.key]
  const fields = fieldsFor(report, format)
  const query: InvQuery = { format }
  const set = (key: string, value: string | boolean) => {
    if (typeof value === 'boolean') query[key] = String(value)
    else if (value.trim() !== '') query[key] = value.trim()
  }
  for (const field of fields) {
    switch (field) {
      case 'range':
        if (report.key === 'salesDetail' && format === 'lastSales') { set('from', filters.from); break }
        set('from', filters.from); set('to', filters.to); break
      case 'asOf': set('asOf', filters.asOf); break
      case 'product': set('productId', filters.productId); break
      case 'department': set('departmentId', filters.departmentId); break
      case 'brand': set('brandId', filters.brandId); break
      case 'supplier': set('supplierId', filters.supplierId); break
      case 'customer': set('customerId', filters.customerId); break
      case 'seller': set('sellerId', filters.sellerId); break
      case 'route': set('routeId', filters.routeId); break
      case 'warehouse': set('warehouseId', filters.warehouseId); break
      case 'adjustmentType': set('adjustmentTypeId', filters.adjustmentTypeId); break
      case 'list': set('listId', filters.listId); break
      case 'status': set('status', filters.status); break
      case 'saleType': set('saleType', filters.saleType); break
      case 'stock': set('stock', filters.stock); break
      case 'search': set('search', filters.search); break
      case 'orderBy': set('orderBy', filters.orderBy); break
      case 'top': set('top', filters.top); break
      case 'stockCondition':
        set('stockOperator', filters.stockOperator)
        if (filters.stockOperator !== 'all') set('stockValue', filters.stockValue)
        break
      case 'includeServices': set('includeServices', filters.includeServices); break
      case 'movementTypes':
        set('purchases', filters.purchases); set('sales', filters.sales); set('salesReturns', filters.salesReturns)
        set('purchaseReturns', filters.purchaseReturns); set('adjustmentsIn', filters.adjustmentsIn)
        set('adjustmentsOut', filters.adjustmentsOut)
        break
    }
  }
  return query
}

/** Formato de una celda según el tipo de columna del FRX. */
export function formatCell(column: Pick<InvReportColumn, 'kind'>, value: unknown): string {
  if (value === null || value === undefined || value === '') return ''
  switch (column.kind) {
    case 'date': return formatDate(String(value))
    case 'amount': return typeof value === 'number' ? formatAmount(value) : String(value)
    case 'quantity': return typeof value === 'number'
      ? value.toLocaleString('es-DO', { minimumFractionDigits: 2, maximumFractionDigits: 3 }) : String(value)
    case 'integer': return typeof value === 'number' ? value.toLocaleString('es-DO', { maximumFractionDigits: 0 }) : String(value)
    case 'percent': return typeof value === 'number' ? `${value.toFixed(2)} %` : String(value)
    default: return String(value)
  }
}

export function formatSummaryValue(kind: string, value: number): string {
  return formatCell({ kind: kind === 'integer' || kind === 'percent' || kind === 'quantity' ? kind : 'amount' }, value)
}

/** CSV del resultado: una fila por línea, con la columna de grupo cuando el FRX agrupa y el estado al final. */
export function invReportCsv(report: InvReport): { fileName: string; csv: string } {
  const grouped = report.groups.length > 1 || report.groups.some((group) => group.title !== '')
  const headers = [...(grouped ? ['Grupo'] : []), ...report.columns.map((column) => column.label), 'Estado']
  const rows = report.groups.flatMap((group) => group.rows.map((row) => [
    ...(grouped ? [group.title] : []),
    ...report.columns.map((column) => {
      const value = row[column.key]
      if (column.kind === 'date') return formatDate(typeof value === 'string' ? value : null)
      return value === null || value === undefined ? '' : typeof value === 'boolean' ? (value ? 'Sí' : 'No') : value
    }),
    row.cancelled === true ? 'Nulo' : 'Activo',
  ]))
  const stamp = report.generatedAt.slice(0, 10)
  return { fileName: `inventario-${report.report}-${report.format}-${stamp}.csv`, csv: toCsv(headers, rows) }
}
