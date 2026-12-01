import { z } from 'zod'
import { api, solicitar } from '@/lib/http'

/** Código legacy 800 (SECUENCIA NCF / catálogos e-CF): el legacy no tiene programa propio para e-CF. */
export const ECF_CODE = 800

const num = z.coerce.number().pipe(z.number().finite())
const fecha = z.string().min(1)

export const ecfOrigins = [
  { value: 'ventas', text: 'Facturas de venta' },
  { value: 'devoluciones', text: 'Devoluciones de venta' },
  { value: 'notas-credito', text: 'Notas de crédito CxC' },
  { value: 'notas-debito', text: 'Notas de débito CxC' },
  { value: 'facturas-cxc', text: 'Facturas CxC' },
  { value: 'compras', text: 'Compras' },
  { value: 'gastos-menores', text: 'Gastos menores' },
  { value: 'facturas-cxp', text: 'Facturas CxP' },
] as const

export type EcfOrigin = (typeof ecfOrigins)[number]['value']

export const ecfTypes = [
  { value: '31', text: 'E31 · Crédito fiscal' },
  { value: '32', text: 'E32 · Consumo' },
  { value: '33', text: 'E33 · Nota de débito' },
  { value: '34', text: 'E34 · Nota de crédito' },
  { value: '41', text: 'E41 · Compras' },
  { value: '43', text: 'E43 · Gastos menores' },
  { value: '44', text: 'E44 · Regímenes especiales' },
  { value: '45', text: 'E45 · Gubernamental' },
  { value: '46', text: 'E46 · Exportaciones' },
  { value: '47', text: 'E47 · Pagos al exterior' },
] as const

/** Estados que registra el legacy en encf_estatus; «En blanco» = nunca enviado. */
export const ecfStatuses = ['Aceptado', 'Aceptado Condicional', 'En Proceso', 'Rechazado', 'En blanco'] as const

export const ecfConfigSchema = z.object({
  habilitado: z.boolean(),
  ambiente: z.string(),
  certificadoConfigurado: z.boolean(),
  etapaLegacy: num.nullable(),
  tipoComprobanteLegacy: num.nullable(),
  noEnviarLegacy: z.boolean(),
})

export const ecfDocumentSchema = z.object({
  origen: z.string(),
  proceso: z.string(),
  documento: z.string(),
  fecha,
  ncf: z.string(),
  tipo: z.string(),
  rnc: z.string(),
  nombre: z.string(),
  moneda: z.string(),
  total: num,
  estatus: z.string(),
  trackId: z.string(),
  codigoSeguridad: z.string(),
  anulado: z.boolean(),
  emitido: z.boolean(),
})

export const ecfPageSchema = z.object({
  items: z.array(ecfDocumentSchema),
  page: num,
  pageSize: num,
  totalItems: num,
  totalPages: num,
})

export const ecfLogSchema = z.object({
  idRegistro: num,
  fecha,
  fechaUltimaActualizacion: z.string().nullable(),
  origen: z.string(),
  estado: z.string(),
  trackId: z.string(),
  url: z.string(),
  mensaje: z.string().nullable(),
  error: z.string().nullable(),
  codigoSeguridad: z.string(),
  fechaFirma: z.string().nullable(),
  fechaRecepcion: z.string().nullable(),
  secuenciaUtilizada: z.boolean().nullable(),
  tieneXml: z.boolean(),
})

export const ecfDetailSchema = z.object({
  documento: ecfDocumentSchema,
  bitacora: z.array(ecfLogSchema),
  configuracion: ecfConfigSchema,
})

export const ecfFindingSchema = z.object({
  severidad: z.union([z.literal('Error'), z.literal('Advertencia'), z.literal(0), z.literal(1)])
    .transform((value) => (value === 'Error' || value === 0 ? 'Error' : 'Advertencia') as 'Error' | 'Advertencia'),
  ruta: z.string(),
  mensaje: z.string(),
})

export const ecfXmlSchema = z.object({
  tipo: z.string(),
  ncf: z.string(),
  raiz: z.string(),
  xml: z.string(),
  xmlResumen: z.string().nullable(),
  valido: z.boolean(),
  hallazgos: z.array(ecfFindingSchema),
  notas: z.array(z.string()),
})

export const ecfSignedSchema = z.object({
  tipo: z.string(),
  ncf: z.string(),
  xml: z.string(),
  xmlResumen: z.string().nullable(),
  codigoSeguridad: z.string(),
  fechaHoraFirma: fecha,
  urlTimbre: z.string(),
  valido: z.boolean(),
  hallazgos: z.array(ecfFindingSchema),
})

export const ecfDgiiSchema = z.object({
  estado: z.string(),
  trackId: z.string().nullable(),
  codigo: z.string().nullable(),
  mensaje: z.string().nullable(),
  secuenciaUtilizada: z.boolean().nullable(),
  fechaRecepcion: z.string().nullable(),
})

export type EcfConfig = z.infer<typeof ecfConfigSchema>
export type EcfDocument = z.infer<typeof ecfDocumentSchema>
export type EcfPage = z.infer<typeof ecfPageSchema>
export type EcfDetail = z.infer<typeof ecfDetailSchema>
export type EcfXml = z.infer<typeof ecfXmlSchema>
export type EcfSigned = z.infer<typeof ecfSignedSchema>
export type EcfFinding = z.infer<typeof ecfFindingSchema>

export interface EcfFilters {
  desde: string
  hasta: string
  ncf: string
  tipo: string
  estatus: string
  origen: string
}

const iso = (date: Date) => {
  const local = new Date(date.getTime() - date.getTimezoneOffset() * 60_000)
  return local.toISOString().slice(0, 10)
}

/** Mes en curso por defecto (la API limita el rango a un año). */
export function defaultEcfFilters(today = new Date()): EcfFilters {
  return { desde: iso(new Date(today.getFullYear(), today.getMonth(), 1)), hasta: iso(today), ncf: '', tipo: '', estatus: '', origen: '' }
}

export function ecfFilterError(filters: EcfFilters): string | null {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(filters.desde) || !/^\d{4}-\d{2}-\d{2}$/.test(filters.hasta)) return 'Indica la fecha inicial y la final.'
  if (filters.desde > filters.hasta) return 'La fecha inicial no puede ser posterior a la final.'
  const days = (Date.parse(filters.hasta) - Date.parse(filters.desde)) / 86_400_000
  if (days > 366) return 'El rango máximo es de un año.'
  const ncf = filters.ncf.trim().toUpperCase()
  if (ncf && !/^E\d{12}$/.test(ncf)) return 'El e-NCF tiene 13 caracteres: E + tipo + 10 dígitos.'
  return null
}

export function ecfFilterParams(filters: EcfFilters, page: number, pageSize = 25) {
  return {
    desde: filters.desde,
    hasta: filters.hasta,
    ncf: filters.ncf.trim().toUpperCase() || undefined,
    tipo: filters.tipo || undefined,
    estatus: filters.estatus || undefined,
    origen: filters.origen || undefined,
    page,
    pageSize,
  }
}

export type StatusTone = 'success' | 'warning' | 'danger' | 'neutral'

export function ecfStatusTone(status: string): StatusTone {
  const value = status.trim().toLowerCase()
  if (!value) return 'neutral'
  if (value === 'aceptado') return 'success'
  if (value.startsWith('aceptado')) return 'warning'
  if (value.includes('rechaz') || value.includes('error')) return 'danger'
  return 'warning'
}

export const ecfStatusLabel = (status: string) => status.trim() || 'Sin enviar'

/**
 * Regla del botón Reenviar: deshabilitado si e-CF está apagado, el documento no lo emite la empresa,
 * está anulado o ya fue aceptado.
 */
export function ecfRetryState(document: Pick<EcfDocument, 'emitido' | 'anulado' | 'estatus'>, config: Pick<EcfConfig, 'habilitado'> | null) {
  if (!config?.habilitado) return { enabled: false, reason: 'e-CF deshabilitado: el envío a la DGII está apagado en la configuración del servidor.' }
  if (!document.emitido) return { enabled: false, reason: 'Comprobante recibido de un suplidor: no se envía desde aquí.' }
  if (document.anulado) return { enabled: false, reason: 'El documento está anulado.' }
  if (document.estatus.trim().toLowerCase().startsWith('aceptado')) return { enabled: false, reason: 'La DGII ya aceptó este comprobante.' }
  return { enabled: true, reason: '' }
}

export function findingSummary(findings: EcfFinding[]) {
  const errors = findings.filter((finding) => finding.severidad === 'Error').length
  return { errors, warnings: findings.length - errors }
}

/** Sangría legible del XML compacto, solo para mostrarlo (la descarga conserva el XML exacto). */
export function prettyXml(xml: string): string {
  const parts = xml.replace(/>\s+</g, '><').match(/<[^>]+>|[^<]+/g) ?? []
  const lines: string[] = []
  let depth = 0
  const pad = () => '  '.repeat(Math.max(depth, 0))
  for (let index = 0; index < parts.length; index += 1) {
    const part = parts[index]
    const next = parts[index + 1]
    const after = parts[index + 2]
    if (part.startsWith('</')) {
      depth -= 1
      lines.push(pad() + part)
    } else if (part.startsWith('<?') || part.endsWith('/>')) {
      lines.push(pad() + part)
    } else if (part.startsWith('<')) {
      if (next !== undefined && !next.startsWith('<') && after?.startsWith('</')) {
        lines.push(pad() + part + next + after)
        index += 2
      } else if (next?.startsWith('</')) {
        lines.push(pad() + part + next)
        index += 1
      } else {
        lines.push(pad() + part)
        depth += 1
      }
    } else if (part.trim()) {
      lines.push(pad() + part.trim())
    }
  }
  return lines.join('\n')
}

const base = '/api/tax/ecf'
const docUrl = (origin: string, document: string) => `${base}/documents/${encodeURIComponent(origin)}/${encodeURIComponent(document.trim())}`

export const ecfApi = {
  configuration: (signal?: AbortSignal) => solicitar({ method: 'GET', url: `${base}/configuration`, signal }, ecfConfigSchema),
  list: (filters: EcfFilters, page: number, signal?: AbortSignal) =>
    solicitar({ method: 'GET', url: `${base}/documents`, params: ecfFilterParams(filters, page), signal }, ecfPageSchema),
  detail: (origin: string, document: string, signal?: AbortSignal) => solicitar({ method: 'GET', url: docUrl(origin, document), signal }, ecfDetailSchema),
  xml: (origin: string, document: string, signal?: AbortSignal) => solicitar({ method: 'GET', url: `${docUrl(origin, document)}/xml`, signal }, ecfXmlSchema),
  sign: (origin: string, document: string) => solicitar({ method: 'POST', url: `${docUrl(origin, document)}/sign` }, ecfSignedSchema),
  send: (origin: string, document: string) => solicitar({ method: 'POST', url: `${docUrl(origin, document)}/send` }, ecfDgiiSchema),
  refreshStatus: (origin: string, document: string) => solicitar({ method: 'POST', url: `${docUrl(origin, document)}/status` }, ecfDgiiSchema),
}

async function saveBlob(url: string, params: Record<string, unknown>, fileName: string) {
  const response = await api.get<Blob>(url, { params, responseType: 'blob' })
  const href = URL.createObjectURL(response.data)
  const link = document.createElement('a')
  link.href = href
  link.download = fileName
  link.click()
  URL.revokeObjectURL(href)
}

export const downloadEcfXml = (origin: string, document: string, ncf: string, summary = false) =>
  saveBlob(`${docUrl(origin, document)}/xml/download`, { resumen: summary }, `${ncf}${summary ? '-RFCE' : ''}-sin-firma.xml`)

export const downloadLegacyXml = (origin: string, document: string, ncf: string) =>
  saveBlob(`${docUrl(origin, document)}/legacy-xml`, {}, `${ncf}-legacy.xml`)

/** Descarga un XML ya recibido (p. ej. la vista previa firmada, que no se guarda en el servidor). */
export function downloadText(content: string, fileName: string) {
  const href = URL.createObjectURL(new Blob([content], { type: 'application/xml' }))
  const link = document.createElement('a')
  link.href = href
  link.download = fileName
  link.click()
  URL.revokeObjectURL(href)
}
