import { useCallback, useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { SearchableSelect } from '@/components/ui/SearchableSelect'
import { ErrorApi } from '@/lib/http'
import { useAccess } from '@/modules/security/useAccess'
import { useAccountingRead } from '@/modules/accounting/useAccountingRead'
import { DisplayField, Field, inputClass, PageControls, panelClass, ReadState, tableClass } from '@/modules/accounting/AccountingReadShared'
import { formatearMonto } from '@/Views/contabilidad/lib/formato'
import {
  defaultEcfFilters, downloadEcfXml, downloadLegacyXml, downloadText, ECF_CODE, ecfApi, ecfFilterError, ecfOrigins, ecfRetryState,
  ecfStatuses, ecfStatusLabel, ecfStatusTone, ecfTypes, findingSummary, prettyXml,
  type EcfConfig, type EcfDocument, type EcfFilters, type EcfFinding, type EcfSigned, type EcfXml,
} from './ecfApi'

const message = (reason: unknown, fallback: string) => (reason instanceof ErrorApi || reason instanceof Error ? reason.message : fallback)
const dateText = (value: string | null) => (value ? value.slice(0, 10).split('-').reverse().join('-') : '—')
const stageText = (stage: number | null) => (stage === 1 ? 'Pre-certificación' : stage === 2 ? 'Certificación' : stage === 3 ? 'Producción' : 'Sin definir')
const all = (text: string) => [{ value: '', text }]

function StatusBadge({ status }: { status: string }) {
  return <span className={`badge badge-${ecfStatusTone(status)}`}>{ecfStatusLabel(status)}</span>
}

function ConfigBanner({ config }: { config: EcfConfig | null }) {
  if (!config) return null
  return <div role="note" className={`mt-4 rounded-lg border p-3 text-sm ${config.habilitado ? 'border-amber-300 bg-amber-50 text-amber-950' : 'border-border bg-muted/60'}`}>
    <p className="font-medium">{config.habilitado ? `Envío a la DGII ACTIVO (ambiente ${config.ambiente}).` : 'e-CF deshabilitado: no se envía nada a la DGII.'}</p>
    <p className="mt-1 text-muted-foreground">
      Generación y validación del XML disponibles. Firma local: {config.certificadoConfigurado ? 'certificado configurado' : 'sin certificado configurado'}.
      Sistema anterior: etapa {stageText(config.etapaLegacy)}{config.noEnviarLegacy ? ', marcado como «no enviar»' : ''}.
    </p>
  </div>
}

function Findings({ findings }: { findings: EcfFinding[] }) {
  if (findings.length === 0) return <p className="text-sm text-emerald-700">Estructura válida, sin observaciones.</p>
  return <ul className="space-y-1 text-sm">
    {findings.map((finding, index) => <li key={`${finding.ruta}-${index}`} className={finding.severidad === 'Error' ? 'text-red-700' : 'text-amber-700'}>
      <strong>{finding.severidad}</strong> · <code className="[overflow-wrap:anywhere]">{finding.ruta}</code>: {finding.mensaje}
    </li>)}
  </ul>
}

function XmlBlock({ title, xml }: { title: string; xml: string }) {
  return <details className="rounded-lg border border-border" open>
    <summary className="cursor-pointer px-3 py-2 text-sm font-medium">{title}</summary>
    <pre className="max-h-96 overflow-auto border-t border-border bg-muted/40 p-3 text-xs leading-relaxed">{prettyXml(xml)}</pre>
  </details>
}

function DocumentDetail({ origin, document, onClose }: { origin: string; document: string; onClose: () => void }) {
  const canSign = useAccess(ECF_CODE, 'create')
  const canSend = useAccess(ECF_CODE, 'modify')
  const [revision, setRevision] = useState(0)
  const load = useCallback((signal: AbortSignal) => ecfApi.detail(origin, document, signal), [origin, document])
  const detail = useAccountingRead(`ecf-detail:${origin}:${document}:${revision}`, load)
  const [xml, setXml] = useState<EcfXml | null>(null)
  const [signed, setSigned] = useState<EcfSigned | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const run = async (action: () => Promise<void>, fallback: string) => {
    if (busy) return
    setBusy(true); setError(''); setNotice('')
    try { await action() } catch (reason) { setError(message(reason, fallback)) } finally { setBusy(false) }
  }
  const data = detail.data
  const doc = data?.documento
  const config = data?.configuracion ?? null
  const retry = doc ? ecfRetryState(doc, config) : { enabled: false, reason: '' }
  const signReason = !doc?.emitido ? 'Comprobante recibido: no se firma aquí.' : !config?.certificadoConfigurado ? 'No hay certificado de firma configurado en el servidor.' : ''
  const hasLegacyXml = data?.bitacora.some((entry) => entry.tieneXml) ?? false

  return <article className={`${panelClass} space-y-4`} aria-labelledby="ecf-detail-title">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div className="min-w-0">
        <h3 id="ecf-detail-title" className="font-semibold">{doc ? `${doc.ncf} · ${doc.proceso} ${doc.documento}` : `Documento ${document}`}</h3>
        {doc ? <p className="mt-1 text-sm text-muted-foreground">{doc.nombre || 'Sin nombre'} · {dateText(doc.fecha)}</p> : null}
      </div>
      <Button type="button" variant="outline" className="min-h-11" onClick={onClose}>Cerrar</Button>
    </div>
    <ReadState loading={detail.loading} error={detail.error} retry={() => setRevision((value) => value + 1)} />
    {doc ? <>
      <dl className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <DisplayField label="Estado DGII" value={<StatusBadge status={doc.estatus} />} />
        <DisplayField label="Track ID" value={doc.trackId} />
        <DisplayField label="Código de seguridad" value={doc.codigoSeguridad} />
        <DisplayField label="Total" value={`${doc.moneda} ${formatearMonto(doc.total)}`} />
        <DisplayField label="RNC / cédula" value={doc.rnc} />
        <DisplayField label="Tipo" value={`E${doc.tipo}`} />
        <DisplayField label="Emitido por la empresa" value={doc.emitido ? 'Sí' : 'No (recibido)'} />
        <DisplayField label="Situación" value={doc.anulado ? 'Anulado' : 'Activo'} />
      </dl>

      <div className="flex flex-wrap gap-2">
        <Button type="button" className="min-h-11" disabled={busy || !doc.emitido} title={doc.emitido ? undefined : 'Comprobante recibido: no se genera aquí.'}
          onClick={() => void run(async () => { setSigned(null); setXml(await ecfApi.xml(origin, document)) }, 'No se pudo generar el XML.')}>
          {busy ? 'Procesando…' : 'Generar y validar XML'}
        </Button>
        <Button type="button" variant="outline" className="min-h-11" disabled={busy || !doc.emitido}
          onClick={() => void run(() => downloadEcfXml(origin, document, doc.ncf), 'No se pudo descargar el XML.')}>Descargar XML</Button>
        {doc.tipo === '32' && doc.total < 250000 ? <Button type="button" variant="outline" className="min-h-11" disabled={busy || !doc.emitido}
          onClick={() => void run(() => downloadEcfXml(origin, document, doc.ncf, true), 'No se pudo descargar el resumen.')}>Descargar resumen RFCE</Button> : null}
        {hasLegacyXml ? <Button type="button" variant="outline" className="min-h-11" disabled={busy}
          onClick={() => void run(() => downloadLegacyXml(origin, document, doc.ncf), 'No se pudo descargar el XML del sistema anterior.')}>XML del sistema anterior</Button> : null}
        {canSign ? <Button type="button" variant="outline" className="min-h-11" disabled={busy || Boolean(signReason)} title={signReason || undefined}
          onClick={() => void run(async () => { const result = await ecfApi.sign(origin, document); setSigned(result); setNotice('Firma generada en memoria: no se guardó ni se envió.') }, 'No se pudo firmar.')}>Firmar (vista previa)</Button> : null}
        {canSend ? <Button type="button" variant="outline" className="min-h-11" disabled={busy || !retry.enabled} title={retry.reason || undefined}
          onClick={() => {
            if (!window.confirm(`¿Enviar ${doc.ncf} a la DGII? Esta acción no se puede deshacer.`)) return
            void run(async () => { const result = await ecfApi.send(origin, document); setNotice(`DGII: ${result.estado}${result.trackId ? ` · Track ID ${result.trackId}` : ''}.`); setRevision((value) => value + 1) }, 'No se pudo enviar.')
          }}>{doc.estatus ? 'Reintentar envío' : 'Enviar a la DGII'}</Button> : null}
        {canSend ? <Button type="button" variant="outline" className="min-h-11" disabled={busy || !config?.habilitado || !doc.trackId}
          title={!config?.habilitado ? retry.reason : !doc.trackId ? 'Sin Track ID para consultar.' : undefined}
          onClick={() => void run(async () => { const result = await ecfApi.refreshStatus(origin, document); setNotice(`DGII: ${result.estado}.`); setRevision((value) => value + 1) }, 'No se pudo consultar el estado.')}>Consultar estado</Button> : null}
      </div>
      {!retry.enabled && retry.reason ? <p className="text-sm text-muted-foreground">{retry.reason}</p> : null}
      {error ? <p role="alert" className="rounded-lg border border-red-200 bg-red-50 p-3 text-sm text-red-900">{error}</p> : null}
      {notice ? <p role="status" className="rounded-lg border border-emerald-200 bg-emerald-50 p-3 text-sm text-emerald-900">{notice}</p> : null}

      {xml ? <section className="space-y-3" aria-label="XML generado">
        <p className="text-sm">{xml.valido ? 'XML válido' : 'XML con errores'} · {(() => { const summary = findingSummary(xml.hallazgos); return `${summary.errors} errores, ${summary.warnings} advertencias` })()}</p>
        <Findings findings={xml.hallazgos} />
        {xml.notas.map((note) => <p key={note} className="text-sm text-muted-foreground">{note}</p>)}
        <XmlBlock title={`ECF ${xml.ncf} (sin firma)`} xml={xml.xml} />
        {xml.xmlResumen ? <XmlBlock title="Resumen RFCE (sin firma)" xml={xml.xmlResumen} /> : null}
      </section> : null}

      {signed ? <section className="space-y-3" aria-label="XML firmado">
        <dl className="grid gap-3 sm:grid-cols-3">
          <DisplayField label="Código de seguridad" value={signed.codigoSeguridad} />
          <DisplayField label="Fecha y hora de firma" value={signed.fechaHoraFirma.replace('T', ' ')} />
          <DisplayField label="URL del timbre" value={<span className="[overflow-wrap:anywhere]">{signed.urlTimbre}</span>} />
        </dl>
        <Findings findings={signed.hallazgos} />
        <div className="flex flex-wrap gap-2">
          <Button type="button" variant="outline" className="min-h-11" onClick={() => downloadText(signed.xml, `${signed.ncf}-firmado.xml`)}>Descargar firmado</Button>
          {signed.xmlResumen ? <Button type="button" variant="outline" className="min-h-11" onClick={() => downloadText(signed.xmlResumen ?? '', `${signed.ncf}-RFCE-firmado.xml`)}>Descargar RFCE firmado</Button> : null}
        </div>
      </section> : null}

      <section aria-label="Bitácora DGII">
        <h4 className="text-sm font-semibold">Bitácora de envíos (sistema anterior y DukeERP)</h4>
        {data.bitacora.length === 0 ? <p className="mt-2 text-sm text-muted-foreground">Sin envíos registrados.</p> : <div className="mt-2 overflow-x-auto">
          <table className={tableClass}>
            <thead><tr><th>Fecha</th><th>Estado</th><th>Track ID</th><th>Recepción</th><th>Mensaje</th></tr></thead>
            <tbody>{data.bitacora.map((entry) => <tr key={entry.idRegistro}>
              <td>{dateText(entry.fecha)}</td><td><StatusBadge status={entry.estado} /></td>
              <td className="max-w-48 [overflow-wrap:anywhere]">{entry.trackId || '—'}</td><td>{dateText(entry.fechaRecepcion)}</td>
              <td className="max-w-md whitespace-pre-line [overflow-wrap:anywhere]">{(entry.mensaje ?? entry.error ?? '').trim() || '—'}</td>
            </tr>)}</tbody>
          </table>
        </div>}
      </section>
    </> : null}
  </article>
}

function DocumentCard({ doc, open }: { doc: EcfDocument; open: () => void }) {
  return <li className="rounded-lg border border-border p-3">
    <div className="flex items-start justify-between gap-2"><p className="font-medium">{doc.ncf}</p><StatusBadge status={doc.estatus} /></div>
    <p className="mt-1 text-sm text-muted-foreground">{doc.proceso} {doc.documento} · {dateText(doc.fecha)}</p>
    <p className="text-sm [overflow-wrap:anywhere]">{doc.nombre || '—'}</p>
    <div className="mt-2 flex items-center justify-between gap-2"><span className="text-sm font-semibold">{doc.moneda} {formatearMonto(doc.total)}</span>
      <Button type="button" variant="outline" className="min-h-11" onClick={open}>Ver</Button></div>
  </li>
}

/** Documentos e-CF dentro de /NCF: estado, XML generado, descarga y reintento (deshabilitado si e-CF está apagado). */
export function EcfDocumentsPanel() {
  const [draft, setDraft] = useState<EcfFilters>(() => defaultEcfFilters())
  const [query, setQuery] = useState<{ filters: EcfFilters; page: number; revision: number }>(() => ({ filters: defaultEcfFilters(), page: 1, revision: 0 }))
  const [formError, setFormError] = useState('')
  const [selected, setSelected] = useState<{ origin: string; document: string } | null>(null)
  const load = useCallback((signal: AbortSignal) => ecfApi.list(query.filters, query.page, signal), [query])
  const list = useAccountingRead(`ecf-list:${JSON.stringify(query)}`, load)
  const loadConfig = useCallback((signal: AbortSignal) => ecfApi.configuration(signal), [])
  const config = useAccountingRead('ecf-config', loadConfig)
  const submit = (event: FormEvent) => {
    event.preventDefault()
    const invalid = ecfFilterError(draft)
    setFormError(invalid ?? '')
    if (invalid) return
    setSelected(null)
    setQuery((current) => ({ filters: { ...draft }, page: 1, revision: current.revision + 1 }))
  }
  const page = list.data

  return <div className="space-y-4">
    <article className={panelClass} aria-labelledby="ecf-title">
      <h2 id="ecf-title" className="font-semibold">Documentos e-CF</h2>
      <p className="mt-1 text-sm text-muted-foreground">Comprobantes electrónicos por origen, con su estado ante la DGII, el XML generado y la validación de estructura.</p>
      <ConfigBanner config={config.data} />
      <form onSubmit={submit} className="mt-4 grid min-w-0 gap-3 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-6" role="search">
        <Field label="Desde"><input type="date" className={inputClass} value={draft.desde} max={draft.hasta || undefined} onChange={(event) => setDraft({ ...draft, desde: event.target.value })} /></Field>
        <Field label="Hasta"><input type="date" className={inputClass} value={draft.hasta} min={draft.desde || undefined} onChange={(event) => setDraft({ ...draft, hasta: event.target.value })} /></Field>
        <div className="space-y-1.5"><span className="text-sm font-medium">Tipo</span><SearchableSelect label="Tipo e-CF" value={draft.tipo} placeholder="Todos" options={[...all('Todos los tipos'), ...ecfTypes]} onChange={(value) => setDraft({ ...draft, tipo: value })} /></div>
        <div className="space-y-1.5"><span className="text-sm font-medium">Origen</span><SearchableSelect label="Origen" value={draft.origen} placeholder="Todos" options={[...all('Todos los orígenes'), ...ecfOrigins]} onChange={(value) => setDraft({ ...draft, origen: value })} /></div>
        <div className="space-y-1.5"><span className="text-sm font-medium">Estado</span><SearchableSelect label="Estado DGII" value={draft.estatus} placeholder="Todos" options={[...all('Todos los estados'), ...ecfStatuses.map((status) => ({ value: status, text: status }))]} onChange={(value) => setDraft({ ...draft, estatus: value })} /></div>
        <Field label="e-NCF"><input className={inputClass} value={draft.ncf} maxLength={13} placeholder="E310000000001" onChange={(event) => setDraft({ ...draft, ncf: event.target.value })} /></Field>
        <div className="flex flex-wrap items-end gap-2 sm:col-span-2 lg:col-span-3 xl:col-span-6">
          <Button type="submit" className="min-h-11" disabled={list.loading}>{list.loading ? 'Buscando…' : 'Buscar'}</Button>
          {formError ? <p role="alert" className="text-sm text-red-700">{formError}</p> : null}
        </div>
      </form>
      <ReadState loading={list.loading} error={list.error} retry={() => setQuery((current) => ({ ...current, revision: current.revision + 1 }))} />
      {page && page.items.length === 0 ? <p className="py-5 text-sm text-muted-foreground">No hay comprobantes electrónicos con esos filtros.</p> : null}
      {page && page.items.length > 0 ? <>
        <ul className="mt-4 grid gap-3 md:hidden">{page.items.map((doc) => <DocumentCard key={`${doc.origen}-${doc.documento}`} doc={doc} open={() => setSelected({ origin: doc.origen, document: doc.documento })} />)}</ul>
        <div className="mt-4 hidden overflow-x-auto md:block">
          <table className={tableClass}>
            <thead><tr><th>Fecha</th><th>Origen</th><th>Documento</th><th>e-NCF</th><th>Cliente / suplidor</th><th className="text-right">Total</th><th>Estado</th><th><span className="sr-only">Acciones</span></th></tr></thead>
            <tbody>{page.items.map((doc) => <tr key={`${doc.origen}-${doc.documento}`} className={doc.anulado ? 'text-muted-foreground line-through' : undefined}>
              <td>{dateText(doc.fecha)}</td><td>{doc.proceso}</td><td>{doc.documento}</td><td>{doc.ncf}</td>
              <td className="max-w-64 truncate" title={doc.nombre}>{doc.nombre || '—'}</td>
              <td className="text-right tabular-nums">{doc.moneda} {formatearMonto(doc.total)}</td><td><StatusBadge status={doc.estatus} /></td>
              <td><Button type="button" variant="outline" className="min-h-11" onClick={() => setSelected({ origin: doc.origen, document: doc.documento })}>Ver</Button></td>
            </tr>)}</tbody>
          </table>
        </div>
        <PageControls page={page.page} totalPages={page.totalPages} totalItems={page.totalItems} loading={list.loading}
          change={(next) => setQuery((current) => ({ ...current, page: next }))} />
      </> : null}
    </article>
    {selected ? <DocumentDetail key={`${selected.origin}:${selected.document}`} origin={selected.origin} document={selected.document} onClose={() => setSelected(null)} /> : null}
  </div>
}

export default EcfDocumentsPanel
