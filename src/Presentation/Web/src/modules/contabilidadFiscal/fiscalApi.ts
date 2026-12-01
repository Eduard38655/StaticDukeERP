import { z } from 'zod'
import { api, solicitar } from '@/lib/http'

const num = z.coerce.number().pipe(z.number().finite())

// ---------- 800 Secuencias e-CF ----------
export interface SequenceForm {
  fechaSolicitud: string
  numeroSolicitud: string
  numeroAutorizacion: string
  tipoNcf: string
  serie: string
  inicio: string
  fin: string
  fechaVencimiento: string
}

/** Reglas de FiscalSequenceService (la API revalida y comprueba solapes bajo bloqueo). */
export function sequenceFormError(form: SequenceForm, editing = false): string | null {
  if (!editing && !/^\d{2}$/.test(form.tipoNcf.trim())) return 'El tipo de comprobante debe tener dos dígitos (p. ej. 31).'
  if (!editing && !/^[A-Za-z]$/.test(form.serie.trim())) return 'La serie debe ser una letra (p. ej. E).'
  const max = editing ? 15 : 10
  if (form.numeroSolicitud.trim().length > max || form.numeroAutorizacion.trim().length > max) return `Solicitud y autorización admiten hasta ${max} caracteres.`
  if (!/^\d+$/.test(form.inicio.trim()) || !/^\d+$/.test(form.fin.trim())) return 'Inicio y fin deben ser números enteros.'
  if (Number(form.inicio) < 1 || Number(form.fin) < Number(form.inicio)) return 'El final no puede ser menor que el inicio.'
  if (!/^\d{4}-\d{2}-\d{2}$/.test(form.fechaVencimiento) || (!editing && !/^\d{4}-\d{2}-\d{2}$/.test(form.fechaSolicitud))) return 'Indica fechas válidas.'
  if (!editing && form.fechaVencimiento < form.fechaSolicitud) return 'El vencimiento no puede ser anterior a la solicitud.'
  return null
}

export const createSequence = (form: SequenceForm) => solicitar({
  method: 'POST', url: '/api/tax/sequences', data: {
    fechaSolicitud: `${form.fechaSolicitud}T00:00:00`, numeroSolicitud: form.numeroSolicitud.trim(), numeroAutorizacion: form.numeroAutorizacion.trim(),
    tipoNcf: form.tipoNcf.trim(), serie: form.serie.trim().toUpperCase(), inicio: Number(form.inicio), fin: Number(form.fin),
    fechaVencimiento: `${form.fechaVencimiento}T00:00:00`,
  },
}, z.object({ idRegistro: num }))

export const updateSequence = (id: number, form: SequenceForm) => solicitar({
  method: 'PUT', url: `/api/tax/sequences/${id}`, data: {
    numeroSolicitud: form.numeroSolicitud.trim(), numeroAutorizacion: form.numeroAutorizacion.trim(), fin: Number(form.fin),
    fechaVencimiento: `${form.fechaVencimiento}T00:00:00`,
  },
}, z.unknown())

// ---------- 606 / 607 / 608 ----------
export type FiscalFormat = 606 | 607 | 608
export const fiscalCodes: Record<FiscalFormat, { process: number; consult: number; report: number }> = {
  606: { process: 825, consult: 875, report: 850 },
  607: { process: 826, consult: 876, report: 852 },
  608: { process: 827, consult: 877, report: 853 },
}

const cell = z.union([z.string(), z.number(), z.boolean(), z.null()])
export const fiscalDataSchema = z.object({
  format: num, period: z.string(), company: z.object({ rnc: z.string(), name: z.string() }),
  rows: z.array(z.record(z.string(), cell)), count: num, totalAmount: num, totalItbis: num, totalItbisRetained: num, totalIsrRetained: num,
  stored: z.array(z.object({ numreg: num, fecreg: z.string(), perenv: z.string(), canreg: num, totreg: num, totitb: num, codusu: num })),
  warnings: z.array(z.string()),
})
export type FiscalData = z.infer<typeof fiscalDataSchema>

export function periodError(period: string): string | null {
  const text = period.replace('-', '')
  if (!/^\d{6}$/.test(text)) return 'Indica el período (año y mes).'
  const month = Number(text.slice(4))
  return month < 1 || month > 12 ? 'El mes del período no es válido.' : null
}

export const toPeriod = (month: string) => month.replace('-', '')

export const previewFiscal = (format: FiscalFormat, period: string, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `/api/fiscal/${format}/preview`, params: { period: toPeriod(period) }, signal }, fiscalDataSchema)
export const storedFiscal = (format: FiscalFormat, period: string, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `/api/fiscal/${format}/stored`, params: { period: toPeriod(period) }, signal }, fiscalDataSchema)
export const reportFiscal = (format: FiscalFormat, period: string, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: `/api/fiscal/${format}/report`, params: { period: toPeriod(period) }, signal }, fiscalDataSchema)
export const generateFiscal = (format: FiscalFormat, period: string) =>
  solicitar({ method: 'POST', url: `/api/fiscal/${format}/generate`, data: { periodo: toPeriod(period) } },
    z.object({ numreg: num, process: z.string(), count: num }))

/** Descarga el TXT de envío DGII generado por la API. */
export async function downloadFiscalTxt(format: FiscalFormat, period: string) {
  const response = await api.get<Blob>(`/api/fiscal/${format}/txt`, { params: { period: toPeriod(period) }, responseType: 'blob' })
  const url = URL.createObjectURL(response.data)
  const link = document.createElement('a')
  link.href = url
  link.download = `DGII_F_${format}_${toPeriod(period)}.txt`
  link.click()
  URL.revokeObjectURL(url)
}

/** Columnas visibles por formato (orden del formato DGII). */
export const fiscalColumns: Record<FiscalFormat, { key: string; label: string; money?: boolean; date?: boolean }[]> = {
  606: [
    { key: 'rncsup', label: 'RNC/Cédula' }, { key: 'nomsup', label: 'Suplidor' }, { key: 'tipobs', label: 'Tipo bien/serv.' },
    { key: 'ncfreg', label: 'NCF' }, { key: 'commod', label: 'NCF modificado' }, { key: 'fecfac', label: 'Fecha', date: true },
    { key: 'fecpag', label: 'Pago', date: true }, { key: 'montoser', label: 'Servicios', money: true }, { key: 'montobie', label: 'Bienes', money: true },
    { key: 'monfac', label: 'Facturado', money: true }, { key: 'monitb', label: 'ITBIS', money: true }, { key: 'itbret', label: 'ITBIS ret.', money: true },
    { key: 'isrret', label: 'ISR ret.', money: true }, { key: 'forpag', label: 'Forma pago' },
  ],
  607: [
    { key: 'rnccli', label: 'RNC/Cédula' }, { key: 'nomcli', label: 'Cliente' }, { key: 'ncfreg', label: 'NCF' }, { key: 'ncfmod', label: 'NCF modificado' },
    { key: 'fecfac', label: 'Fecha', date: true }, { key: 'monfac', label: 'Facturado', money: true }, { key: 'monitb', label: 'ITBIS', money: true },
    { key: 'venta_efectivo', label: 'Efectivo', money: true }, { key: 'venta_cheque', label: 'Cheque/transf.', money: true },
    { key: 'venta_tarjeta', label: 'Tarjeta', money: true }, { key: 'venta_credito', label: 'Crédito', money: true },
    { key: 'venta_bonos', label: 'Bonos', money: true }, { key: 'venta_otras_formas', label: 'Otras', money: true },
  ],
  608: [
    { key: 'ncfreg', label: 'NCF' }, { key: 'fecfac', label: 'Fecha comprobante', date: true }, { key: 'numfac', label: 'Documento' },
    { key: 'codtip', label: 'Tipo anulación' }, { key: 'nomncf', label: 'Tipo NCF' }, { key: 'feccan', label: 'Fecha anulación', date: true },
    { key: 'notcan', label: 'Nota' },
  ],
}

export function formatCell(value: string | number | boolean | null | undefined, column: { money?: boolean; date?: boolean }) {
  if (value === null || value === undefined || value === '') return '—'
  if (column.date) {
    const text = String(value).slice(0, 10)
    return text.startsWith('1900-01-01') ? '—' : text.split('-').reverse().join('/')
  }
  if (column.money) return Number(value).toLocaleString('es-DO', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
  return String(value)
}

// ---------- 851 Notas de crédito ----------
export const creditNotesSchema = z.object({
  from: z.string(), to: z.string(),
  rows: z.array(z.object({ date: z.string(), number: z.string(), invoice: z.string(), customer: z.string(), rnc: z.string(), ncf: z.string(),
    modifiedNcf: z.string(), amount: num, itbis: num, total: num, kind: num })),
  totalAmount: num, totalItbis: num, total: num,
})
export type CreditNotes = z.infer<typeof creditNotesSchema>
export const getCreditNotes = (from: string, to: string, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/fiscal/credit-notes', params: { from, to }, signal }, creditNotesSchema)
