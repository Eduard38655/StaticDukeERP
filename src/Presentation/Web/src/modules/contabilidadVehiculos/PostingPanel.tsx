import { useCallback, useState, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { ErrorApi } from '@/lib/http'
import { useAccess } from '@/modules/security/useAccess'
import { formatearMonto } from '@/Views/contabilidad/lib/formato'
import { rangoMes } from '@/Views/contabilidad/lib/fechas'
import { useAccountingRead } from '@/modules/accounting/useAccountingRead'
import { Field, inputClass, panelClass, ReadState, tableClass } from '@/modules/accounting/AccountingReadShared'
import { formatAccountingDate } from '@/modules/accounting/accountingReadFormatting'
import { getPendingPostings } from '@/modules/contabilidadFiscal/accountingMaintenanceApi'
import { getPostingPreview, getPostingRules, postDay, type RuleLabel } from './postingApi'
import { isPostableClass, postingSubmitError, ruleLabelText } from './contabilidadVehiculos'

function Section({ title, description, children }: { title: string; description: string; children: ReactNode }) {
  return <section className={`${panelClass} space-y-4`}><div><h3 className="font-semibold">{title}</h3><p className="mt-1 text-sm text-muted-foreground">{description}</p></div>{children}</section>
}

function LabelBadge({ label, evidence }: { label: RuleLabel; evidence: string }) {
  return <span title={evidence} className={`whitespace-nowrap rounded-md px-2 py-1 text-xs ${label === 0 ? 'bg-emerald-50 text-emerald-800' : 'bg-amber-50 text-amber-900'}`}>{ruleLabelText(label)}</span>
}

/** 633 Pase a contabilidad: pendientes por día y clase, vista previa del asiento y posteo vía pa_con_registros. */
export function PostingPanel({ changed }: { changed?: () => void }) {
  const [range, setRange] = useState(() => { const value = rangoMes(new Date()); return { from: value.desde, to: value.hasta } })
  const [applied, setApplied] = useState(range)
  const [retry, setRetry] = useState(0)
  const [selected, setSelected] = useState<{ source: string; date: string } | null>(null)
  const [postedNotice, setPostedNotice] = useState('')
  const loadPending = useCallback((signal: AbortSignal) => getPendingPostings(applied.from, applied.to, signal), [applied])
  const rows = useAccountingRead(`posting-pending:${applied.from}:${applied.to}:${retry}`, loadPending)
  return <div className="space-y-4">
    <Section title="Pase a contabilidad" description="Documentos activos sin asiento contable, agrupados por día y clase. Ventas, compras, cobros y devoluciones generan su asiento «PASE ... DEL DIA» con las reglas reconstruidas del legacy; las demás clases registran su asiento con el propio documento.">
      <form className="flex flex-wrap items-end gap-3" onSubmit={(event) => { event.preventDefault(); if (range.from && range.to && range.from <= range.to) { setApplied(range); setSelected(null) } }}>
        <Field label="Desde"><input type="date" className={inputClass} value={range.from} onChange={(event) => setRange({ ...range, from: event.target.value })} /></Field>
        <Field label="Hasta"><input type="date" className={inputClass} value={range.to} onChange={(event) => setRange({ ...range, to: event.target.value })} /></Field>
        <Button type="submit" variant="outline" className="min-h-11">Consultar</Button>
      </form>
      <ReadState loading={rows.loading} error={rows.error} retry={() => setRetry((value) => value + 1)} />
      {rows.data ? rows.data.length ? <div className="max-h-96 overflow-auto" role="region" aria-label="Documentos pendientes de pase" tabIndex={0}><table className={`${tableClass} min-w-[560px]`}><thead><tr><th>Fecha</th><th>Clase</th><th className="text-right">Documentos</th><th className="text-right">Monto</th><th>Asiento</th></tr></thead><tbody>
        {rows.data.map((row) => {
          const date = row.date.slice(0, 10)
          const active = selected?.source === row.source && selected.date === date
          return <tr key={`${row.source}:${row.date}`} className={active ? 'bg-primary/5' : ''}><td>{formatAccountingDate(row.date)}</td><td>{row.description}</td><td className="text-right tabular-nums">{row.documents}</td><td className="text-right tabular-nums">{formatearMonto(row.amount)}</td>
            <td>{isPostableClass(row.source) ? <Button type="button" variant="outline" className="min-h-11" aria-pressed={active} onClick={() => { setPostedNotice(''); setSelected({ source: row.source, date }) }}>Vista previa</Button> : <span className="text-xs text-muted-foreground">Sin regla de pase</span>}</td></tr>
        })}
      </tbody></table></div> : <p className="text-sm text-muted-foreground">No hay documentos pendientes de pase en el rango.</p> : null}
      {postedNotice ? <p role="status" className="text-sm text-emerald-700">{postedNotice}</p> : null}
    </Section>
    {selected ? <PostingPreviewSection key={`${selected.source}:${selected.date}`} source={selected.source} date={selected.date} posted={(text) => { setPostedNotice(text); setSelected(null); setRetry((value) => value + 1); changed?.() }} /> : null}
    <PostingRulesSection />
  </div>
}

function PostingPreviewSection({ source, date, posted }: { source: string; date: string; posted: (notice: string) => void }) {
  const canPost = useAccess(633, 'create')
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => getPostingPreview(source, date, signal), [source, date])
  const preview = useAccountingRead(`posting-preview:${source}:${date}:${retry}`, load)
  const [acceptInferred, setAcceptInferred] = useState(false)
  const [confirmed, setConfirmed] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const data = preview.data
  const submitError = postingSubmitError(data, acceptInferred, confirmed)
  const submit = async () => {
    if (busy || !data || submitError) { if (submitError) setError(submitError); return }
    setBusy(true); setError('')
    try {
      const result = await postDay(data, acceptInferred)
      posted(`Asiento ${result.entryNumber} creado; ${result.documents} documento(s) enlazados.`)
    } catch (reason) {
      setError(reason instanceof ErrorApi || reason instanceof Error ? reason.message : 'No se pudo postear el pase.')
      setRetry((value) => value + 1)
    } finally { setBusy(false) }
  }
  return <Section title="Vista previa del asiento" description="Revise cuentas, importes y la etiqueta de cada regla antes de postear. Las reglas inferidas usan la cuenta configurada hoy.">
    <ReadState loading={preview.loading} error={preview.error} retry={() => setRetry((value) => value + 1)} />
    {data ? <div className="space-y-3">
      <p className="text-sm"><span className="font-medium">{data.concept}</span> · Tipo {data.entryType} · {data.documents} documento(s)</p>
      {data.blockers.length ? <ul className="list-disc space-y-1 rounded-lg border border-amber-300 bg-amber-50 p-3 pl-7 text-sm text-amber-950" aria-label="Bloqueos">{data.blockers.map((text) => <li key={text}>{text}</li>)}</ul> : null}
      <div className="max-h-96 overflow-auto" role="region" aria-label="Renglones del asiento" tabIndex={0}><table className={`${tableClass} min-w-[720px]`}><thead><tr><th>#</th><th>Cuenta</th><th>Concepto de la regla</th><th className="text-right">Débito</th><th className="text-right">Crédito</th><th>Regla</th></tr></thead><tbody>
        {data.lines.map((line) => <tr key={line.order}><td className="tabular-nums">{line.order}</td><td><span className="font-mono text-xs">{line.accountCode || '—'}</span><span className="block text-xs text-muted-foreground">{line.accountDescription || `Configuración ${line.configNumber}`}</span></td><td className="whitespace-normal">{line.description}</td><td className="text-right tabular-nums">{formatearMonto(line.debit)}</td><td className="text-right tabular-nums">{formatearMonto(line.credit)}</td><td><LabelBadge label={line.label} evidence={line.evidence} /></td></tr>)}
      </tbody><tfoot className="font-semibold"><tr><td colSpan={3}>Totales</td><td className="text-right tabular-nums">{formatearMonto(data.totalDebits)}</td><td className="text-right tabular-nums">{formatearMonto(data.totalCredits)}</td><td /></tr></tfoot></table></div>
      {data.notes.length ? <ul className="list-disc space-y-1 pl-5 text-xs text-muted-foreground">{data.notes.map((note) => <li key={note}>{note}</li>)}</ul> : null}
      {canPost && data.canPost ? <form className="space-y-3" onSubmit={(event) => { event.preventDefault(); void submit() }}>
        {data.hasInferredRules ? <label className="flex min-h-11 items-start gap-3 text-sm"><input type="checkbox" className="mt-1 size-4" checked={acceptInferred} onChange={(event) => setAcceptInferred(event.target.checked)} />Acepto las reglas marcadas como inferidas (cuenta tomada de la configuración actual).</label> : null}
        <label className="flex min-h-11 items-start gap-3 text-sm"><input type="checkbox" className="mt-1 size-4" checked={confirmed} onChange={(event) => setConfirmed(event.target.checked)} />Confirmo que deseo crear el asiento y enlazar los {data.documents} documento(s) del día.</label>
        <Button type="submit" className="min-h-11" disabled={busy || Boolean(submitError)}>{busy ? 'Posteando…' : 'Postear asiento'}</Button>
      </form> : null}
    </div> : null}
    {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
  </Section>
}

function PostingRulesSection() {
  const [open, setOpen] = useState(false)
  const load = useCallback((signal: AbortSignal) => getPostingRules(signal), [])
  return <section className={panelClass}>
    <Button type="button" variant="outline" className="min-h-11" aria-expanded={open} onClick={() => setOpen((value) => !value)}>{open ? 'Ocultar reglas del pase' : 'Ver reglas del pase y clases bloqueadas'}</Button>
    {open ? <PostingRulesBody load={load} /> : null}
  </section>
}

function PostingRulesBody({ load }: { load: (signal: AbortSignal) => ReturnType<typeof getPostingRules> }) {
  const [retry, setRetry] = useState(0)
  const rules = useAccountingRead(`posting-rules:${retry}`, load)
  const account = (number: number) => rules.data?.config.find((item) => item.number === number)?.account || 'sin configurar'
  return <div className="mt-4 space-y-4">
    <ReadState loading={rules.loading} error={rules.error} retry={() => setRetry((value) => value + 1)} />
    {rules.data ? <>
      {rules.data.classes.map((rule) => <div key={rule.class} className="min-w-0 space-y-2">
        <h4 className="font-semibold">{rule.class} · {rule.description} <span className="text-sm font-normal text-muted-foreground">(«{rule.conceptPrefix}:dd/mm/aaaa», tipo {rule.entryType})</span></h4>
        <div className="overflow-x-auto"><table className={`${tableClass} min-w-[640px]`}><thead><tr><th>Lado</th><th>Config.</th><th>Cuenta</th><th>Importe</th><th>Regla</th></tr></thead><tbody>
          {rule.lines.map((line) => <tr key={line.order}><td>{line.side === 0 ? 'Débito' : 'Crédito'}</td><td className="tabular-nums">{line.configNumber}</td><td className="font-mono text-xs">{account(line.configNumber)}</td><td className="whitespace-normal">{line.description}</td><td><LabelBadge label={line.label} evidence={line.evidence} /></td></tr>)}
        </tbody></table></div>
      </div>)}
      <div><h4 className="font-semibold">Clases bloqueadas</h4><ul className="mt-2 space-y-2 text-sm">{rules.data.blocked.map((item) => <li key={item.class}><span className="font-medium">{item.description}</span> <span className="text-muted-foreground">({item.procedure})</span>: {item.reason}</li>)}</ul></div>
    </> : null}
  </div>
}
