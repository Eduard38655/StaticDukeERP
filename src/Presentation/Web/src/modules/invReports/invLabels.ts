import type { InvLabels, InvQuery } from './invReportsApi'

export type LabelFormat = 'monarch' | 'small' | 'large'

export interface LabelFilters {
  source: 'products' | 'purchase'
  purchaseNumber: string
  productId: string
  departmentId: string
  brandId: string
  supplierId: string
  search: string
  copies: string
  format: LabelFormat
  price: 'cash' | 'credit' | 'none'
}

export const MAX_LABELS = 2000

export function labelError(filters: LabelFilters): string | null {
  if (filters.source === 'purchase') {
    const number = filters.purchaseNumber.trim()
    return !number ? 'Indique el número de la factura de compra.' : number.length > 20 ? 'El número de compra no puede superar 20 caracteres.' : null
  }
  const copies = Number(filters.copies)
  if (!Number.isInteger(copies) || copies < 1 || copies > 500) return 'Las copias por producto deben estar entre 1 y 500.'
  if (filters.search.trim().length > 60) return 'La búsqueda no puede superar 60 caracteres.'
  if (!filters.productId && !filters.departmentId && !filters.brandId && !filters.supplierId && !filters.search.trim())
    return 'Seleccione un producto, departamento, marca, suplidor o escriba una búsqueda.'
  return null
}

export function labelQuery(filters: LabelFilters): InvQuery {
  const query: InvQuery = { format: filters.format }
  if (filters.source === 'purchase') { query.purchaseNumber = filters.purchaseNumber.trim(); return query }
  const entries: [string, string][] = [['productId', filters.productId], ['departmentId', filters.departmentId],
    ['brandId', filters.brandId], ['supplierId', filters.supplierId], ['search', filters.search.trim()], ['copies', filters.copies]]
  for (const [key, value] of entries) if (value) query[key] = value
  return query
}

/** Expande cada producto en tantas etiquetas como copias tenga, en el orden recibido. */
export function labelSheets(labels: InvLabels['labels']): { key: string; label: InvLabels['labels'][number] }[] {
  return labels.flatMap((label, index) => Array.from({ length: Math.min(label.copies, MAX_LABELS) }, (_, copy) => ({
    key: `${index}-${label.productId}-${copy}`, label,
  }))).slice(0, MAX_LABELS)
}
