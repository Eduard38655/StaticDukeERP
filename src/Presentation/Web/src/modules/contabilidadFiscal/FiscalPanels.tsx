import { useCallback, useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { Button } from '@/components/ui/button'
import { SearchableSelect } from '@/components/ui/SearchableSelect'
import { ErrorApi } from '@/lib/http'
import { useAccess } from '@/modules/security/useAccess'
import { useAccountingRead } from '@/modules/accounting/useAccountingRead'
import { Field, inputClass, panelClass, ReadState, tableClass } from '@/modules/accounting/AccountingReadShared'
import { formatearMonto } from '@/Views/contabilidad/lib/formato'
import { rangoMes } from '@/Views/contabilidad/lib/fechas'
import { secuenciasNcfApi } from '@/Views/NCF/ncfApi'
import {
  downloadFiscalTxt, fiscalCodes, fiscalColumns, formatCell, generateFiscal, periodError, previewFiscal, sequenceFormError, storedFiscal,
  type FiscalData, type FiscalFormat, type SequenceForm,
} from './fiscalApi'

const message = (reason: unknown, fallback: string) => reason instanceof ErrorApi || reason instanceof Error ? reason.message : fallback
const today = () => new Date().toISOString().slice(0, 10)
const blankSequence = (): SequenceForm => ({ fechaSolicitud: today(), numeroSolicitud: '', numeroAutorizacion: '', tipoNcf: '31', serie: 'E', inicio: '1', fin: '', fechaVencimiento: '' })

// ---------------- 800 ----------------

export function FiscalSequencePanel() {
  const canCreate = useAccess(800, 'create')
  const canModify = useAccess(800, 'modify')
  const [revision, setRevision] = useState(0)
  const load = useCallback((signal: AbortSignal) => secuenciasNcfApi.listar('', 1, 100, signal), [])
  const list = useAccountingRead(`fiscal-sequences:${revision}`, load)
  const [editing, setEditing] = useState<number | null>(null)
  const [form, setForm] = useState<SequenceForm>(blankSequence)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const submit = async (event: FormEvent) => {
    event.preventDefault()
    if (busy) return
    const invalid = sequenceFormError(form, editing !== null)
    if (invalid) { setError(invalid); return }
    setBusy(true); setError(''); setNotice('')
    try {
      if (editing !== null) { await secuenciasNcfApi.actualizar(editing, form); setNotice('Rango modificado.') }
      else { const created = await secuenciasNcfApi.crear(form); setNotice(`Rango registrado (#${created.idRegistro}).`) }
      setEditing(null); setForm(blankSequence()); setRevision((value) => value + 1)
    } catch (reason) { setError(message(reason, 'No se pudo guardar el rango.')) }
    finally { setBusy(false) }
  }
  return <article className={panelClass}><h2 className="font-semibold">Secuencias NCF (e-CF)</h2><p className="mt-1 text-sm text-muted-foreground">Rangos autorizados por la DGII. El último número usado lo actualiza la facturación.</p>
    {canCreate || editing !== null ? <form onSubmit={submit} className="mt-4 grid min-w-0 gap-3 sm:grid-cols-2 lg:grid-cols-4">
      {editing === null ? <>
        <Field label="Fecha de solicitud"><input type="date" className={inputClass} value={form.fechaSolicitud} onChange={(event) => setForm({ ...form, fechaSolicitud: event.target.value })} /></Field>
        <Field label="Tipo (2 dígitos)"><input className={inputClass} maxLength={2} inputMode="numeric" value={form.tipoNcf} onChange={(event) => setForm({ ...form, tipoNcf: event.target.value })} /></Field>
        <Field label="Serie"><input className={inputClass} maxLength={1} value={form.serie} onChange={(event) => setForm({ ...form, serie: event.target.value.toUpperCase() })} /></Field>
        <Field label="Inicio"><input className={inputClass} inputMode="numeric" value={form.inicio} onChange={(event) => setForm({ ...form, inicio: event.target.value })} /></Field>
      </> : <p className="text-sm sm:col-span-2 lg:col-span-4">Modificando el rango #{editing}: tipo, serie e inicio no cambian.</p>}
      <Field label="Final"><input className={inputClass} inputMode="numeric" value={form.fin} onChange={(event) => setForm({ ...form, fin: event.target.value })} /></Field>
      <Field label="No. solicitud"><input className={inputClass} maxLength={editing === null ? 10 : 15} value={form.numeroSolicitud} onChange={(event) => setForm({ ...form, numeroSolicitud: event.target.value })} /></Field>
      <Field label="No. autorización"><input className={inputClass} maxLength={editing === null ? 10 : 15} value={form.numeroAutorizacion} onChange={(event) => setForm({ ...form, numeroAutorizacion: event.target.value })} /></Field>
      <Field label="Vencimiento"><input type="date" className={inputClass} value={form.fechaVencimiento} onChange={(event) => setForm({ ...form, fechaVencimiento: event.target.value })} /></Field>
      <div className="flex flex-wrap gap-2 sm:col-span-2 lg:col-span-4"><Button type="submit" className="min-h-11" disabled={busy}>{busy ? 'Guardando…' : editing === null ? 'Registrar rango' : 'Salvar cambios'}</Button>{editing !== null ? <Button type="button" variant="outline" className="min-h-11" onClick={() => { setEditing(null); setForm(blankSequence()) }}>Cancelar edición</Button> : null}</div>
    </form> : null}
    {error ? <p role="alert" className="mt-3 text-sm text-destructive">{error}</p> : null}
    {notice ? <p role="status" className="mt-3 text-sm text-emerald-700">{notice}</p> : null}
    <ReadState loading={list.loading} error={list.error} retry={() => setRevision((value) => value + 1)} />
    {list.data ? <div className="mt-4 max-h-96 overflow-auto" role="region" aria-label="Rangos de comprobantes" tabIndex={0}><table className={`${tableClass} min-w-[760px]`}><thead><tr><th>#</th><th>Tipo</th><th>Rango</th><th>Último usado</th><th>Vence</th><th>Autorización</th><th>Estado</th><th /></tr></thead><tbody>
      {list.data.items.map((item) => <tr key={item.idRegistro}><td>{item.idRegistro}</td><td>{item.serie}{item.tipoNcf}</td><td className="tabular-nums">{item.inicio} – {item.fin}</td><td className="tabular-nums">{item.secuencia}</td><td>{item.fecVenNcf.toLocaleDateString('es-DO')}</td><td>{item.numeroAutorizacion}</td><td>{item.nulo === 0 ? 'Activo' : 'Anulado'}</td>
        <td>{canModify && item.nulo === 0 ? <Button type="button" variant="outline" className="min-h-11" onClick={() => { setEditing(item.idRegistro); setForm({ ...blankSequence(), numeroSolicitud: item.numeroSolicitud.trim(), numeroAutorizacion: item.numeroAutorizacion.trim(), inicio: String(item.inicio), fin: String(item.fin), fechaVencimiento: item.fecVenNcf.toISOString().slice(0, 10) }) }}>Modificar</Button> : null}</td></tr>)}
    </tbody></table></div> : null}
  </article>
}

// ---------------- 825/826/827 · 875/876/877 · 850/852/853 ----------------

export function FiscalTable({ format, data }: { format: FiscalFormat; data: FiscalData }) {
  const columns = fiscalColumns[format]
  return <div className="space-y-3">
    {data.warnings.length ? <ul className="list-disc space-y-1 rounded-lg border border-amber-300 bg-amber-50 p-3 pl-7 text-sm text-amber-950">{data.warnings.map((warning) => <li key={warning}>{warning}</li>)}</ul> : null}
    <p className="text-sm">RNC {data.company.rnc || '—'} · Período {data.period} · {data.count} registros{format !== 608 ? ` · Facturado ${formatearMonto(data.totalAmount)} · ITBIS ${formatearMonto(data.totalItbis)}` : ''}</p>
    <div className="max-h-[28rem] overflow-auto" role="region" aria-label={`Detalle ${format}`} tabIndex={0}><table className={`${tableClass} min-w-[900px] text-xs`}><thead><tr><th>#</th>{columns.map((column) => <th key={column.key} className={column.money ? 'text-right' : ''}>{column.label}</th>)}</tr></thead><tbody>
      {data.rows.map((row, index) => <tr key={index}><td>{index + 1}</td>{columns.map((column) => <td key={column.key} className={column.money ? 'text-right tabular-nums' : 'whitespace-normal [overflow-wrap:anywhere]'}>{formatCell(row[column.key], column)}</td>)}</tr>)}
    </tbody></table></div>
    {!data.rows.length ? <p className="text-sm text-muted-foreground">No hay registros.</p> : null}
  </div>
}

export function FiscalPeriodPanel() {
  const navigate = useNavigate()
  const [format, setFormat] = useState<FiscalFormat>(606)
  const codes = fiscalCodes[format]
  const canPreview = useAccess(codes.process)
  const canGenerate = useAccess(codes.process, 'create')
  const canConsult = useAccess(codes.consult)
  const canReport = useAccess(codes.report, 'print')
  const [period, setPeriod] = useState(() => rangoMes(new Date()).desde.slice(0, 7))
  const [data, setData] = useState<{ kind: 'preview' | 'stored'; value: FiscalData } | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const run = async (work: () => Promise<void>, fallback: string) => {
    if (busy) return
    const invalid = periodError(period)
    if (invalid) { setError(invalid); return }
    setBusy(true); setError(''); setNotice('')
    try { await work() } catch (reason) { setError(message(reason, fallback)) } finally { setBusy(false) }
  }
  return <article className={panelClass}><h2 className="font-semibold">Formatos DGII 606 · 607 · 608</h2><p className="mt-1 text-sm text-muted-foreground">Genera el período desde compras, ventas y anulaciones; consulta lo guardado, imprime y descarga el TXT de envío.</p>
    <div className="mt-4 grid min-w-0 gap-3 sm:grid-cols-[12rem_12rem_1fr] sm:items-end">
      <div className="space-y-1.5"><span className="text-sm font-medium">Formato</span><SearchableSelect label="Formato DGII" value={String(format)} placeholder="Formato" options={[{ value: '606', text: '606 · Compras' }, { value: '607', text: '607 · Ventas' }, { value: '608', text: '608 · Anulados' }]} onChange={(value) => { setFormat(Number(value) as FiscalFormat); setData(null) }} /></div>
      <Field label="Período"><input type="month" className={inputClass} value={period} onChange={(event) => { setPeriod(event.target.value); setData(null) }} /></Field>
      <div className="flex flex-wrap gap-2">
        {canPreview ? <Button type="button" variant="outline" className="min-h-11" disabled={busy} onClick={() => void run(async () => setData({ kind: 'preview', value: await previewFiscal(format, period) }), 'No se pudo calcular el período.')}>Vista previa</Button> : null}
        {canGenerate ? <Button type="button" className="min-h-11" disabled={busy} onClick={() => { if (window.confirm(`¿Generar y guardar el ${format} del período ${period}?`)) void run(async () => { const result = await generateFiscal(format, period); setNotice(`${format} guardado (registro ${result.numreg}, ${result.count} líneas, ${result.process === 'INSERTAR' ? 'nuevo' : 'reemplazado'}).`); setData({ kind: 'stored', value: await storedFiscal(format, period).catch(() => previewFiscal(format, period)) }) }, 'No se pudo generar el período.') }}>Generar</Button> : null}
        {canConsult ? <Button type="button" variant="outline" className="min-h-11" disabled={busy} onClick={() => void run(async () => setData({ kind: 'stored', value: await storedFiscal(format, period) }), 'No se pudo consultar el período.')}>Consultar guardado</Button> : null}
        {canReport ? <Button type="button" variant="outline" className="min-h-11" disabled={busy} onClick={() => { if (!periodError(period)) navigate(`/NCF/reportes/${format}/imprimir?period=${period.replace('-', '')}`) }}>Imprimir</Button> : null}
        {canReport ? <Button type="button" variant="outline" className="min-h-11" disabled={busy} onClick={() => void run(() => downloadFiscalTxt(format, period), 'No se pudo descargar el TXT (¿el período está generado?).')}>Descargar TXT DGII</Button> : null}
      </div>
    </div>
    {busy ? <p role="status" className="mt-3 text-sm text-muted-foreground">Procesando…</p> : null}
    {error ? <p role="alert" className="mt-3 text-sm text-destructive">{error}</p> : null}
    {notice ? <p role="status" className="mt-3 text-sm text-emerald-700">{notice}</p> : null}
    {data ? <div className="mt-4"><p className="mb-2 text-xs uppercase tracking-wide text-muted-foreground">{data.kind === 'preview' ? 'Vista previa calculada (sin guardar)' : 'Datos guardados'}{data.value.stored.length ? ` · Guardado el ${data.value.stored[0].fecreg.slice(0, 10)}` : ''}</p><FiscalTable format={format} data={data.value} /></div> : null}
  </article>
}

// ---------------- 851 ----------------

export function CreditNotesPanel() {
  const allowed = useAccess(851, 'print')
  const navigate = useNavigate()
  const [range, setRange] = useState(() => { const value = rangoMes(new Date()); return { from: value.desde, to: value.hasta } })
  const [error, setError] = useState('')
  if (!allowed) return null
  return <article className={panelClass}><h2 className="font-semibold">Notas de crédito [04]</h2><p className="mt-1 text-sm text-muted-foreground">Devoluciones de ventas y notas de crédito de CxC con NCF, por fecha.</p>
    <form className="mt-4 flex flex-wrap items-end gap-3" onSubmit={(event) => {
      event.preventDefault()
      if (!range.from || !range.to || range.from > range.to) { setError('Revisa el rango de fechas.'); return }
      navigate(`/NCF/reportes/notas-credito/imprimir?${new URLSearchParams(range)}`)
    }}>
      <Field label="Desde"><input type="date" className={inputClass} value={range.from} onChange={(event) => setRange({ ...range, from: event.target.value })} /></Field>
      <Field label="Hasta"><input type="date" className={inputClass} value={range.to} onChange={(event) => setRange({ ...range, to: event.target.value })} /></Field>
      <Button type="submit" className="min-h-11">Abrir reporte</Button>
    </form>
    {error ? <p role="alert" className="mt-3 text-sm text-destructive">{error}</p> : null}
  </article>
}
