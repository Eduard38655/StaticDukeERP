import { useEffect, useMemo, useRef, useState, type FormEvent, type ReactNode } from 'react'
import { useSearchParams } from 'react-router-dom'
import { FiArrowRight, FiChevronDown, FiDownload, FiFileText, FiLoader, FiPrinter, FiRefreshCw, FiSliders } from 'react-icons/fi'
import { Button } from '@/components/ui/button'
import { ErrorNotice } from '@/components/ui/StatusViews'
import { ErrorApi } from '@/lib/http'
import { SearchableSelect, type SearchableSelectOption } from '@/components/ui/SearchableSelect'
import { Field, inputClass, panelClass } from '@/modules/accounting/AccountingReadShared'
import { useAppStore } from '@/store/useAppStore'
import { hasAccess } from '@/modules/security/access'
import {
  getCxcBalance, getCxcCatalogs, getCxcCollections, getCxcInvoiceRecords, getCxcMovements, getCxcNotes, getCxcOtherIncome,
  getCxcReturnedChecks, getCxcStatement, getCxcAdvances, getCxcDeposits, getCxcFutureChecks,
  searchCxcCustomers, type CxcCatalogs, type CxcCustomer,
} from './cxcReportsApi'
import {
  cxcFilterError, cxcQuery, cxcReports, defaultCxcFilters, downloadCsv, formatDate,
  type BalanceFilters, type CollectionsFilters, type CustomerFilters, type CxcFilters, type CxcReportKind,
  type InvoiceRecordsFilters, type MovementsFilters, type NotesFilters, type OtherIncomeFilters, type RecordTypeFilters,
  type ReturnedChecksFilters, type StatementFilters, type AdvancesFilters, type DepositsFilters, type FutureChecksFilters,
} from './cxcReportFilters'
import { cxcReportCsv, type CxcReportData } from './cxcReportExport'
import { CxcReportView } from './CxcReportViews'
import './cxcReports.css'
import { getCxcCustomerDirectory, getCxcPaymentAgreements } from './cxcReportsApi'
import type { CustomerDirectoryFilters, PaymentAgreementsFilters } from './cxcReportFilters'
import { getCxcCompany, type CxcCompany } from './cxcFrxApi'
import { frxCsv, type FrxOutput } from './cxcFrxFormats'
import { balanceFormatCatalog, runFrxReport } from './cxcFrxRun'
import { FrxOutputView } from './CxcFrxViews'
import { CollectionDetailsForm, CollectionsLayout, CustomerHistoryForm, CustomerLabelsOptions, DirectoryLayout, RecordsLayout, SummaryForm } from './CxcFrxForms'

const titles: Record<CxcReportKind, string> = Object.fromEntries(cxcReports.map((report) => [report.kind, report.title])) as Record<CxcReportKind, string>
const reportGroups: { title: string; kinds: CxcReportKind[] }[] = [
  { title: 'Clientes y saldos', kinds: ['customer-directory', 'customer-labels', 'balance', 'statement', 'movements', 'customer-history', 'payment-agreements', 'cxc-summary'] },
  { title: 'Documentos', kinds: ['invoice-records', 'notes', 'other-income'] },
  { title: 'Cobros', kinds: ['collections', 'collection-details', 'advances', 'deposits', 'returned-checks', 'future-checks'] },
]
const groupTitle = (kind: CxcReportKind) => reportGroups.find((group) => group.kinds.includes(kind))?.title ?? ''
const changedFields = <T extends object>(value: T, defaults: Partial<T>) =>
  Object.entries(defaults).filter(([key, initial]) => value[key as keyof T] !== initial).length
const reportRowCount = (report: CxcReportData) => report.kind === 'balance'
  ? report.format === 'detail' ? report.data.documentCount : report.data.customers.length
  : report.data.lines.length

export default function CxcReportsPage() {
  const session = useAppStore((state) => state.sesion)
  const allowed = useMemo(() => cxcReports.filter((report) => report.codes.some((code) => hasAccess(session, code))), [session])
  const [params, setParams] = useSearchParams()
  const requested = params.get('reporte') as CxcReportKind | null
  const kind = allowed.find((report) => report.kind === requested)?.kind ?? allowed[0]?.kind
  const [filters, setFilters] = useState<CxcFilters>(() => defaultCxcFilters(new Date()))
  const [catalogs, setCatalogs] = useState<CxcCatalogs | null>(null)
  const [catalogError, setCatalogError] = useState('')
  const [customers, setCustomers] = useState<Record<string, CxcCustomer>>({})
  const [result, setResult] = useState<{ kind: CxcReportKind; report?: CxcReportData; frx?: FrxOutput; generatedAt: string; rows: number; title: string; currency: string; summary: string; filtersKey: string } | null>(null)
  const company = useRef<CxcCompany | null>(null)
  // error: texto de validación o el error de la API (con traceId y Reintentar si vale la pena; QA-UI-003).
  const [error, setError] = useState<{ kind: CxcReportKind; error: unknown } | null>(null)
  const formRef = useRef<HTMLFormElement>(null)
  const [loadingKind, setLoadingKind] = useState<CxcReportKind | null>(null)
  const request = useRef<AbortController | null>(null)

  useEffect(() => {
    if (!allowed.length) return
    const controller = new AbortController()
    getCxcCatalogs(controller.signal).then(setCatalogs).catch((failure: unknown) => {
      if (!controller.signal.aborted) setCatalogError(failure instanceof Error ? failure.message : 'No se pudieron cargar los catálogos.')
    })
    return () => controller.abort()
  }, [allowed.length])
  const allowedKey = allowed.map((report) => report.kind).join(',')
  useEffect(() => () => { request.current?.abort(); request.current = null }, [kind, allowedKey])

  if (!kind) return <section className={panelClass}><h1 className="text-xl font-semibold">Reportes de cuentas por cobrar</h1><p className="mt-2 text-sm">No tienes permiso para ningún reporte de cuentas por cobrar.</p></section>

  const update = <K extends CxcReportKind>(target: K, patch: Partial<CxcFilters[K]>) =>
    setFilters((current) => ({ ...current, [target]: { ...current[target], ...patch } }))
  const currencyName = (code: string) => catalogs?.monedas.find((currency) => String(currency.code) === code)?.description ?? ''
  const customerName = (code: string) => (customers[code] ? `[${code}] ${customers[code].name}` : code)
  const selected = allowed.find((report) => report.kind === kind)!
  const loading = loadingKind === kind
  const visibleResult = result?.kind === kind ? result : null
  const resultChanged = visibleResult !== null && visibleResult.filtersKey !== JSON.stringify(filters[kind])
  const selectReport = (next: string) => {
    if (!allowed.some((report) => report.kind === next) || next === kind) return
    request.current?.abort()
    request.current = null
    setLoadingKind(null)
    setError(null)
    setParams({ reporte: next }, { replace: true })
  }
  const resetFilters = () => {
    request.current?.abort()
    request.current = null
    setLoadingKind(null)
    setError(null)
    setFilters((current) => ({ ...current, [kind]: defaultCxcFilters(new Date())[kind] }))
  }

  const generate = async (event: FormEvent) => {
    event.preventDefault()
    const current = filters[kind]
    const invalid = cxcFilterError(kind, current)
    if (invalid) { setError({ kind, error: invalid }); return }
    request.current?.abort()
    const controller = new AbortController()
    request.current = controller
    setError(null)
    setLoadingKind(kind)
    const query = cxcQuery(kind, current)
    const currency = currencyName((current as { currency?: string }).currency ?? '')
    const loadCompany = async () => company.current ?? (company.current = await getCxcCompany(controller.signal))
    try {
      // Formatos FRX de la tercera ola (spec cxc-reportes-frx-spec.md); null = formato de las fases anteriores.
      const frxRun = await runFrxReport(kind, current, query, controller.signal, loadCompany)
      if (frxRun) {
        if (controller.signal.aborted || request.current !== controller) return
        const range = 'from' in current && 'to' in current ? `${current.from ? `Desde ${formatDate(String(current.from))} ` : ''}hasta ${formatDate(String(current.to))}` : ''
        const asOf = 'asOf' in current ? `Al ${formatDate(String(current.asOf))}` : ''
        const customerId = 'customerId' in current ? String(current.customerId) : ''
        const summary = [asOf || range, customerId ? `Cliente ${customerName(customerId)}` : ''].filter(Boolean).join(' · ')
        setResult({ kind, frx: frxRun.frx, generatedAt: frxRun.generatedAt, rows: frxRun.rows, title: frxRun.title, currency,
          summary: `${summary}${currency ? `${summary ? ' · ' : ''}Moneda ${currency}` : ''}`, filtersKey: JSON.stringify(current) })
        return
      }
      let report: CxcReportData
      let summary: string
      if (kind === 'customer-directory') {
        const value = current as CustomerDirectoryFilters
        report = { kind, data: await getCxcCustomerDirectory(query, controller.signal) }
        summary = `${report.data.lines.length} clientes${value.name.trim() ? ` · Nombre contiene «${value.name.trim()}»` : ''}${value.movement === 'with' ? ' · Con registros CxC activos' : value.movement === 'without' ? ' · Sin registros CxC activos' : ''}`
      } else if (kind === 'payment-agreements') {
        const value = current as PaymentAgreementsFilters
        report = { kind, data: await getCxcPaymentAgreements(query, controller.signal), groupBy: value.orderBy }
        summary = `Desde ${formatDate(value.from)} hasta ${formatDate(value.to)} · Todos los acuerdos${value.customerId ? ` · Cliente ${customerName(value.customerId)}` : ''}`
      } else if (kind === 'balance') {
        const value = current as BalanceFilters
        report = { kind, data: await getCxcBalance(query, controller.signal), format: value.format, buckets: value.buckets }
        summary = `Al ${formatDate(value.asOf)}${value.customerId ? ` · Cliente ${customerName(value.customerId)}` : ''}`
      } else if (kind === 'statement') {
        report = { kind, data: await getCxcStatement(query, controller.signal) }
        summary = `Cliente [${report.data.customer.code}] ${report.data.customer.name} · Al ${formatDate(report.data.asOf)}`
      } else if (kind === 'movements') {
        const value = current as MovementsFilters
        report = { kind, data: await getCxcMovements(query, controller.signal) }
        summary = `Cliente [${report.data.customer.code}] ${report.data.customer.name} · ${value.from ? `Desde ${formatDate(value.from)} ` : ''}Hasta ${formatDate(value.to)}`
      } else if (kind === 'invoice-records') {
        const value = current as InvoiceRecordsFilters
        report = { kind, data: await getCxcInvoiceRecords(query, controller.signal) }
        summary = `Desde ${formatDate(value.from)} hasta ${formatDate(value.to)}`
      } else if (kind === 'collections') {
        const value = current as CollectionsFilters
        report = { kind, data: await getCxcCollections(query, controller.signal) }
        summary = `Desde ${formatDate(value.from)} hasta ${formatDate(value.to)}`
      } else if (kind === 'notes') {
        const value = current as NotesFilters
        report = { kind, data: await getCxcNotes(query, controller.signal) }
        summary = `Desde ${formatDate(value.from)} hasta ${formatDate(value.to)}${value.noteType === 'credit' && !value.includeReturns ? ' · Sin créditos por devolución' : ''}`
      } else if (kind === 'other-income') {
        const value = current as OtherIncomeFilters
        report = { kind, data: await getCxcOtherIncome(query, controller.signal), byType: value.format === 'byType' }
        summary = `Desde ${formatDate(value.from)} hasta ${formatDate(value.to)}${value.name.trim() ? ` · A nombre de «${value.name.trim()}»` : ''}`
      } else if (kind === 'returned-checks') {
        const value = current as ReturnedChecksFilters
        report = { kind, data: await getCxcReturnedChecks(query, controller.signal) }
        summary = `${value.from ? `Desde ${formatDate(value.from)} h` : 'H'}asta ${formatDate(value.to)}`
      } else if (kind === 'advances') {
        const value = current as AdvancesFilters
        report = { kind, data: await getCxcAdvances(query, controller.signal) }
        summary = `Desde ${formatDate(value.from)} hasta ${formatDate(value.to)}${value.customerId ? ` · Cliente ${customerName(value.customerId)}` : ''}${value.onlyWithBalance ? ' · Solo con balance' : ''}`
      } else if (kind === 'deposits') {
        const value = current as DepositsFilters
        report = { kind, data: await getCxcDeposits(query, controller.signal) }
        const account = catalogs?.cuentasBanco.find((item) => String(item.code) === value.accountId)?.description
        summary = `Desde ${formatDate(value.from)} hasta ${formatDate(value.to)}${account ? ` · Cuenta ${account}` : ''}`
      } else if (kind === 'future-checks') {
        const value = current as FutureChecksFilters
        report = { kind, data: await getCxcFutureChecks(query, controller.signal) }
        summary = `${value.dateField === 'deposit' ? 'A depositar' : 'Registrados'} desde ${formatDate(value.from)} hasta ${formatDate(value.to)}`
      } else return
      if (controller.signal.aborted || request.current !== controller) return
      const title = report.kind === 'balance' ? balanceFormatCatalog.find((entry) => entry.format === report.format)!.title
        : report.kind === 'notes' ? (report.data.noteType === 'debit' ? 'Listado de notas de débito' : 'Listado de notas de crédito')
          : report.kind === 'other-income' && report.byType ? 'Otros ingresos por tipo' : titles[kind]
      setResult({ kind, report, generatedAt: report.data.generatedAt, rows: reportRowCount(report), title, currency, summary: `${summary}${currency ? ` · Moneda ${currency}` : ''}`, filtersKey: JSON.stringify(current) })
    } catch (failure) {
      if (!controller.signal.aborted) setError({ kind, error: failure instanceof Error ? failure : new Error('No se pudo generar el reporte.') })
    } finally {
      if (request.current === controller || request.current === null) setLoadingKind(null)
    }
  }

  const exportCsv = () => {
    if (!visibleResult) return
    if (visibleResult.frx) { downloadCsv(visibleResult.frx.fileName, frxCsv(visibleResult.frx)); return }
    if (!visibleResult.report) return
    const { fileName, csv } = cxcReportCsv(visibleResult.report)
    downloadCsv(fileName, csv)
  }

  const customerPicker = (value: string, onChange: (value: string) => void, required = false) => (
    <CustomerPicker value={value} required={required} customers={customers}
      onChange={(code, customer) => { if (customer) setCustomers((current) => ({ ...current, [code]: customer })); onChange(code) }} />
  )

  return <section className="cxc-report-page">
    <header className="cxc-page-heading print:hidden">
      <div><p className="cxc-eyebrow">Financiero / Cuentas por cobrar</p><h1>Reportes</h1></div>
      <p>Consulta, imprime y exporta la información de tus cuentas por cobrar.</p>
    </header>
    <div className="cxc-workspace">
      <aside className="cxc-report-index print:hidden">
        <div className="cxc-index-heading"><FiFileText aria-hidden="true" /><span>Biblioteca de reportes</span><span className="cxc-count">{allowed.length}</span></div>
        <nav aria-label="Reportes disponibles">
          {reportGroups.map((group) => {
            const reports = group.kinds.flatMap((item) => allowed.filter((report) => report.kind === item))
            return reports.length ? <div key={group.title} className="cxc-index-group">
              <p>{group.title}</p>
              {reports.map((report) => <button key={report.kind} type="button" aria-current={report.kind === kind ? 'page' : undefined}
                aria-pressed={report.kind === kind} onClick={() => selectReport(report.kind)} className="cxc-index-item">
                <span>{report.title}</span>{report.kind === kind ? <FiArrowRight aria-hidden="true" /> : null}
              </button>)}
            </div> : null
          })}
        </nav>
      </aside>
      <div className="cxc-report-main">
        <div className="cxc-report-switcher print:hidden">
          <label className="cxc-eyebrow">Selecciona un reporte</label>
          <SearchableSelect label="Reporte" placeholder="Buscar reporte" value={kind} onChange={selectReport}
            options={reportGroups.flatMap((group) => group.kinds.flatMap((item) => allowed.filter((report) => report.kind === item).map((report) => ({
              value: report.kind, text: report.title, sheetTitle: report.title, sheetLines: [group.title],
            }))))} sheet={{ title: 'Reportes de cuentas por cobrar', searchPlaceholder: 'Buscar reporte' }} />
        </div>
        <form ref={formRef} key={kind} onSubmit={generate} className="cxc-filter-panel print:hidden" aria-labelledby="cxc-filters-title" aria-busy={loading}>
          <header className="cxc-filter-heading"><div><p className="cxc-eyebrow">{groupTitle(kind)}</p>
            <h2 id="cxc-filters-title">{selected.title}</h2><p>{selected.description}</p></div><FiSliders aria-hidden="true" /></header>
          <div className="cxc-filter-body">
      {catalogError ? <ErrorNotice error={catalogError} /> : null}

      {kind === 'customer-directory' ? <CustomerDirectoryForm value={filters['customer-directory']} catalogs={catalogs} change={(patch) => update('customer-directory', patch)} customerPicker={customerPicker} /> : null}
      {kind === 'payment-agreements' ? <PaymentAgreementsForm value={filters['payment-agreements']} catalogs={catalogs} change={(patch) => update('payment-agreements', patch)} customerPicker={customerPicker} /> : null}
      {kind === 'balance' ? <BalanceForm value={filters.balance} catalogs={catalogs} change={(patch) => update('balance', patch)} customerPicker={customerPicker} /> : null}
      {kind === 'statement' ? <StatementForm value={filters.statement} catalogs={catalogs} change={(patch) => update('statement', patch)} customerPicker={customerPicker} /> : null}
      {kind === 'movements' ? <MovementsForm value={filters.movements} catalogs={catalogs} change={(patch) => update('movements', patch)} customerPicker={customerPicker} /> : null}
      {kind === 'invoice-records' ? <InvoiceRecordsForm value={filters['invoice-records']} catalogs={catalogs} change={(patch) => update('invoice-records', patch)} customerPicker={customerPicker} /> : null}
      {kind === 'collections' ? <CollectionsForm value={filters.collections} catalogs={catalogs} change={(patch) => update('collections', patch)} customerPicker={customerPicker} /> : null}
      {kind === 'notes' ? <NotesForm value={filters.notes} catalogs={catalogs} change={(patch) => update('notes', patch)} customerPicker={customerPicker} /> : null}
      {kind === 'other-income' ? <OtherIncomeForm value={filters['other-income']} catalogs={catalogs} change={(patch) => update('other-income', patch)} customerPicker={customerPicker} /> : null}
      {kind === 'advances' ? <AdvancesForm value={filters.advances} catalogs={catalogs} change={(patch) => update('advances', patch)} customerPicker={customerPicker} /> : null}
      {kind === 'deposits' ? <DepositsForm value={filters.deposits} catalogs={catalogs} change={(patch) => update('deposits', patch)} customerPicker={customerPicker} /> : null}
      {kind === 'future-checks' ? <FutureChecksForm value={filters['future-checks']} catalogs={catalogs} change={(patch) => update('future-checks', patch)} customerPicker={customerPicker} /> : null}
      {kind === 'returned-checks' ? <ReturnedChecksForm value={filters['returned-checks']} catalogs={catalogs} change={(patch) => update('returned-checks', patch)} customerPicker={customerPicker} /> : null}
      {kind === 'collection-details' ? <CollectionDetailsForm value={filters['collection-details']} change={(patch) => update('collection-details', patch)}
        customerFields={<CustomerFields value={filters['collection-details']} catalogs={catalogs} change={(patch) => update('collection-details', patch)} customerPicker={customerPicker} />} /> : null}
      {kind === 'customer-history' ? <CustomerHistoryForm value={filters['customer-history']} change={(patch) => update('customer-history', patch)}
        customerPicker={customerPicker(filters['customer-history'].customerId, (customerId) => update('customer-history', { customerId }), true)} /> : null}
      {kind === 'cxc-summary' ? <SummaryForm value={filters['cxc-summary']} change={(patch) => update('cxc-summary', patch)}
        currency={<CatalogSelect label="Moneda" value={filters['cxc-summary'].currency} items={catalogs?.monedas} all={null} onChange={(currency) => update('cxc-summary', { currency })} />} /> : null}
      {kind === 'customer-labels' ? <><CustomerDirectoryForm value={{ ...filters['customer-labels'], layout: 'list' }} catalogs={catalogs} change={(patch) => update('customer-labels', patch)} customerPicker={customerPicker} presentation={false} />
        <CustomerLabelsOptions value={filters['customer-labels']} change={(patch) => update('customer-labels', patch)} /></> : null}

      {error?.kind === kind ? <ErrorNotice error={error.error} fallback="No se pudo generar el reporte."
        onRetry={error.error instanceof ErrorApi ? () => formRef.current?.requestSubmit() : undefined} retrying={loading} /> : null}
          </div>
          <footer className="cxc-filter-actions">
            <p>{loading ? 'Preparando el reporte con los filtros seleccionados…' : 'Los filtros se conservan al cambiar de reporte.'}</p>
            <div><Button type="button" variant="outline" onClick={resetFilters} className="cxc-action-button" disabled={loading}>Restablecer</Button>
              <Button type="submit" className="cxc-action-button cxc-generate-button" disabled={loading}>
                {loading ? <FiLoader className="cxc-loading-icon" aria-hidden="true" /> : visibleResult ? <FiRefreshCw aria-hidden="true" /> : <FiArrowRight aria-hidden="true" />}
                {loading ? 'Generando…' : visibleResult ? 'Actualizar reporte' : 'Generar reporte'}
              </Button></div>
          </footer>
        </form>

        {loading ? <div className="cxc-progress print:hidden" role="status"><FiLoader className="cxc-loading-icon" aria-hidden="true" /><div><strong>Generando {selected.title.toLowerCase()}</strong><p>El reporte aparecerá aquí cuando termine la consulta.</p></div></div> : null}
        {visibleResult ? <section className="cxc-result-section" aria-label="Resultado del reporte">
          <div className="cxc-result-toolbar print:hidden"><div><p className="cxc-eyebrow">Resultado</p><span>{visibleResult.rows.toLocaleString('es-DO')} registros</span></div>
            <div className="cxc-export-actions"><Button variant="outline" className="cxc-action-button" onClick={exportCsv}><FiDownload aria-hidden="true" />Excel (CSV)</Button>
              <Button variant="outline" className="cxc-action-button" onClick={() => window.print()}><FiPrinter aria-hidden="true" />Imprimir / PDF</Button></div></div>
          {resultChanged ? <p className="cxc-alert cxc-alert-changed print:hidden" role="status"><FiRefreshCw aria-hidden="true" /><span>Cambiaste los filtros. Actualiza el reporte para aplicar los cambios. La impresión y el CSV conservan el resultado generado.</span></p> : null}
          <article className="cxc-print-document" aria-live="polite">
            <header className="cxc-document-heading">
              <p className="cxc-eyebrow">DukeERP · Cuentas por cobrar</p><h2>{visibleResult.title}</h2>
              <p>{visibleResult.summary}</p><p className="cxc-document-date">Generado: {new Date(visibleResult.generatedAt).toLocaleString('es-DO')}</p>
            </header>
            {visibleResult.frx ? <FrxOutputView output={visibleResult.frx} />
              : visibleResult.report ? <CxcReportView report={visibleResult.report} currency={visibleResult.currency} /> : null}
            <style>{`@media print { @page { size: ${printSize(visibleResult)}; margin: 10mm; } }`}</style>
          </article>
        </section> : !loading ? <div className="cxc-report-placeholder print:hidden"><span className="cxc-placeholder-icon"><FiFileText aria-hidden="true" /></span>
          <div><h3>Tu reporte aparecerá aquí</h3><p>Revisa los filtros de {selected.title.toLowerCase()} y selecciona «Generar reporte».</p></div></div> : null}
      </div>
    </div>
  </section>
}

function printSize(result: { report?: CxcReportData; frx?: FrxOutput }) {
  if (result.frx) return result.frx.type === 'labels' ? 'auto' : `letter ${result.frx.type === 'table' && result.frx.landscape ? 'landscape' : 'portrait'}`
  return `letter ${result.report?.kind === 'balance' && result.report.format !== 'detail' ? 'portrait' : 'landscape'}`
}

type CustomerPickerRender = (value: string, onChange: (value: string) => void, required?: boolean) => ReactNode
interface FormProps<T> { value: T; catalogs: CxcCatalogs | null; change: (patch: Partial<T>) => void; customerPicker: CustomerPickerRender }

function CustomerPicker({ value, required, customers, onChange }: { value: string; required: boolean; customers: Record<string, CxcCustomer>; onChange: (code: string, customer?: CxcCustomer) => void }) {
  const found = useRef<Record<string, CxcCustomer>>({})
  const option = (customer: CxcCustomer): SearchableSelectOption => ({
    value: String(customer.code), text: `[${customer.code}] ${customer.name}${customer.rawStatus !== 0 ? ' (inactivo)' : ''}`,
    sheetTitle: customer.name, sheetLines: [`Código ${customer.code}${customer.rnc ? ` · RNC ${customer.rnc}` : ''}`],
  })
  const options = [
    ...(required ? [] : [{ value: '', text: 'Todos los clientes' }]),
    ...(value && customers[value] ? [option(customers[value])] : []),
  ]
  return <div className="min-w-0 space-y-1.5"><span className="text-sm font-medium">Cliente{required ? ' *' : ''}</span>
    <SearchableSelect label="Cliente" placeholder={required ? 'Busca por código, nombre o RNC' : 'Todos los clientes'} value={value}
      onChange={(code) => onChange(code, found.current[code] ?? customers[code])} options={options}
      searchOptions={async (search, signal) => {
        const items = await searchCxcCustomers(search.trim(), signal)
        for (const item of items) found.current[String(item.code)] = item
        return [...(required ? [] : [{ value: '', text: 'Todos los clientes' }]), ...items.map(option)]
      }}
      sheet={{ title: 'Cliente', searchPlaceholder: 'Código, nombre o RNC' }} /></div>
}

function CatalogSelect({ label, value, items, onChange, all = 'Todos' }: { label: string; value: string; items: { code: number; description: string }[] | undefined; onChange: (value: string) => void; all?: string | null }) {
  const options = [...(all === null ? [] : [{ value: '', text: all }]), ...(items ?? []).map((item) => ({ value: String(item.code), text: item.description }))]
  return <div className="min-w-0 space-y-1.5"><span className="text-sm font-medium">{label}</span>
    <SearchableSelect label={label} placeholder={all ?? label} value={value} onChange={onChange} options={options} sheet={{ title: label, searchPlaceholder: `Buscar ${label.toLowerCase()}` }} /></div>
}

function Choice<T extends string>({ legend, value, options, onChange }: { legend: string; value: T; options: readonly (readonly [T, string])[]; onChange: (value: T) => void }) {
  return <fieldset className="cxc-choice min-w-0"><legend className="mb-1.5 text-sm font-medium">{legend}</legend>
    <div className="flex flex-wrap gap-x-4">{options.map(([option, text]) => <label key={option} className="flex min-h-11 items-center gap-2 text-sm">
      <input type="radio" name={legend} checked={value === option} onChange={() => onChange(option)} />{text}</label>)}</div></fieldset>
}

function Check({ label, checked, onChange }: { label: string; checked: boolean; onChange: (value: boolean) => void }) {
  return <label className="cxc-check flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" checked={checked} onChange={(event) => onChange(event.target.checked)} />{label}</label>
}

function FilterDetails({ title = 'Más filtros', count = 0, children }: { title?: string; count?: number; children: ReactNode }) {
  return <details className="cxc-filter-details"><summary><FiSliders aria-hidden="true" /><span>{title}</span>
    {count > 0 ? <span className="cxc-filter-count">{count} {count === 1 ? 'modificado' : 'modificados'}</span> : <span className="cxc-filter-detail-hint">Opcional</span>}
    <FiChevronDown className="cxc-details-chevron" aria-hidden="true" /></summary><div className="cxc-filter-detail-body">{children}</div></details>
}

function CustomerFields<T extends Omit<CustomerFilters, 'currency'> & { currency?: string }>({ value, catalogs, change, customerPicker, seller = true, currency = true }: FormProps<T> & { seller?: boolean; currency?: boolean }) {
  const count = changedFields(value, { customerTypeId: '', sellerId: '', cityId: '', routeId: '', sectorId: '', uncollectible: 'all' } as Partial<T>)
  return <div className="space-y-4">
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      {customerPicker(value.customerId, (customerId) => change({ customerId } as Partial<T>))}
      {currency ? <CatalogSelect label="Moneda" value={value.currency ?? ''} items={catalogs?.monedas} all={null} onChange={(currency) => change({ currency } as Partial<T>)} /> : null}
    </div>
    <FilterDetails title="Clasificación del cliente" count={count}><CustomerClassification value={value} catalogs={catalogs} change={change} customerPicker={customerPicker} seller={seller} /></FilterDetails>
  </div>
}

function CustomerClassification<T extends Omit<CustomerFilters, 'currency'>>({ value, catalogs, change, seller = true }: FormProps<T> & { seller?: boolean }) {
  const set = (patch: Partial<CustomerFilters>) => change(patch as Partial<T>)
  return <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
    <CatalogSelect label="Tipo de cliente" value={value.customerTypeId} items={catalogs?.tiposCliente} onChange={(customerTypeId) => set({ customerTypeId })} />
    {seller ? <CatalogSelect label="Vendedor" value={value.sellerId} items={catalogs?.vendedores} onChange={(sellerId) => set({ sellerId })} /> : null}
    <CatalogSelect label="Ciudad" value={value.cityId} items={catalogs?.ciudades} onChange={(cityId) => set({ cityId })} />
    <CatalogSelect label="Ruta" value={value.routeId} items={catalogs?.rutas} onChange={(routeId) => set({ routeId })} />
    <CatalogSelect label="Sector" value={value.sectorId} items={catalogs?.sectores} onChange={(sectorId) => set({ sectorId })} />
    <Choice legend="Cuenta incobrable" value={value.uncollectible} options={[['all', 'Todas'], ['no', 'No'], ['yes', 'Sí']] as const} onChange={(uncollectible) => set({ uncollectible })} />
  </div>
}

function RecordTypes<T extends RecordTypeFilters>({ value, change }: { value: T; change: (patch: Partial<T>) => void }) {
  return <fieldset className="min-w-0"><legend className="mb-1.5 text-sm font-medium">Tipos de registro</legend><div className="flex flex-wrap gap-x-4">
    <Check label="Registros de facturas" checked={value.includeCxcRecords} onChange={(includeCxcRecords) => change({ includeCxcRecords } as Partial<T>)} />
    <Check label="Ventas" checked={value.includeSales} onChange={(includeSales) => change({ includeSales } as Partial<T>)} />
    <Check label="Cheques devueltos" checked={value.includeReturnedChecks} onChange={(includeReturnedChecks) => change({ includeReturnedChecks } as Partial<T>)} />
  </div></fieldset>
}

function BalanceForm(props: FormProps<BalanceFilters>) {
  const { value, change } = props
  const usesBuckets = ['detail', 'aging', 'agingBySeller', 'agingSellerSummary', 'agingByRoute', 'agingRouteSummary', 'movements', 'movementsBySeller'].includes(value.format)
  return <div className="space-y-5">
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <div className="min-w-0 space-y-1.5 sm:col-span-2"><span className="text-sm font-medium">Formato</span>
        <SearchableSelect label="Formato" placeholder="Formato" value={value.format}
          options={balanceFormatCatalog.map((entry) => ({ value: entry.format, text: entry.title, sheetTitle: entry.title }))}
          onChange={(format) => { const entry = balanceFormatCatalog.find((item) => item.format === format); if (entry) change({ format: entry.format, ...(entry.buckets ? { buckets: entry.buckets } : {}) }) }}
          sheet={{ title: 'Formato del balance', searchPlaceholder: 'Buscar formato' }} /></div>
      {value.format === 'overdueCustomers' ? <Field label="Días de atraso"><input type="number" min="0" max="9999" step="1" inputMode="numeric" value={value.lateDays} onChange={(event) => change({ lateDays: event.target.value })} className={inputClass} /></Field> : null}
    </div>
    {usesBuckets ? <Choice legend="Tramos de antigüedad" value={value.buckets} options={[['standard', '30 · 45 · 60 · 90 · 120'], ['quarter', '30 · 60 · 90'], ['fifteen', '15 · 30 · 45 · 60 · 90']] as const} onChange={(buckets) => change({ buckets })} /> : null}
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Field label="A la fecha *"><input type="date" required value={value.asOf} onChange={(event) => change({ asOf: event.target.value })} className={inputClass} /></Field>
      <Field label="Vencimiento desde"><input type="date" value={value.dueFrom} onChange={(event) => change({ dueFrom: event.target.value })} className={inputClass} /></Field>
      <Field label="Vencimiento hasta"><input type="date" value={value.dueTo} onChange={(event) => change({ dueTo: event.target.value })} className={inputClass} /></Field>
    </div>
    <CustomerFields {...props} />
    <RecordTypes value={value} change={change} />
    <div className="grid min-w-0 gap-4 lg:grid-cols-3">
      <Choice legend="Vencimiento" value={value.maturity} options={[['all', 'Todas'], ['overdue', 'Vencidas'], ['current', 'No vencidas']] as const} onChange={(maturity) => change({ maturity })} />
      <Choice legend="Balance del cliente" value={value.balance} options={[['nonzero', 'Diferente de cero'], ['positive', 'Mayor que cero'], ['negative', 'Menor que cero'], ['zero', 'Igual a cero'], ['all', 'Todos']] as const} onChange={(balance) => change({ balance })} />
      <Choice legend="Ordenado por" value={value.orderBy} options={[['name', 'Nombre'], ['code', 'Código']] as const} onChange={(orderBy) => change({ orderBy })} />
    </div>
  </div>
}

function StatementForm({ value, catalogs, change, customerPicker }: FormProps<StatementFilters>) {
  return <div className="grid min-w-0 gap-4 sm:grid-cols-2">
    {customerPicker(value.customerId, (customerId) => change({ customerId }), true)}
    <CatalogSelect label="Moneda" value={value.currency} items={catalogs?.monedas} all={null} onChange={(currency) => change({ currency })} />
    <p className="text-sm text-muted-foreground sm:col-span-2">Muestra los documentos con balance pendiente a la fecha de hoy.</p>
  </div>
}

function MovementsForm({ value, catalogs, change, customerPicker }: FormProps<MovementsFilters>) {
  return <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-4">
    {customerPicker(value.customerId, (customerId) => change({ customerId }), true)}
    <Field label="Desde"><input type="date" value={value.from} onChange={(event) => change({ from: event.target.value })} className={inputClass} /></Field>
    <Field label="Hasta *"><input type="date" required value={value.to} onChange={(event) => change({ to: event.target.value })} className={inputClass} /></Field>
    <CatalogSelect label="Moneda" value={value.currency} items={catalogs?.monedas} all={null} onChange={(currency) => change({ currency })} />
    <p className="text-sm text-muted-foreground sm:col-span-2 lg:col-span-4">Sin fecha inicial se muestra todo el historial; con ella, lo anterior se resume en el balance anterior.</p>
  </div>
}

function InvoiceRecordsForm(props: FormProps<InvoiceRecordsFilters>) {
  const { value, change } = props
  return <div className="space-y-5">
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Field label="Fecha inicial *"><input type="date" required value={value.from} onChange={(event) => change({ from: event.target.value })} className={inputClass} /></Field>
      <Field label="Hasta *"><input type="date" required value={value.to} onChange={(event) => change({ to: event.target.value })} className={inputClass} /></Field>
    </div>
    <CustomerFields {...props} />
    <RecordTypes value={value} change={change} />
    <div className="grid min-w-0 gap-4 lg:grid-cols-3">
      <Choice legend="Estatus" value={value.status} options={[['active', 'No canceladas'], ['cancelled', 'Canceladas'], ['all', 'Todas']] as const} onChange={(status) => change({ status })} />
      <Choice legend="NCF" value={value.ncf} options={[['all', 'Todos'], ['with', 'Con NCF'], ['without', 'Sin NCF']] as const} onChange={(ncf) => change({ ncf })} />
      <Choice legend="Ordenado por" value={value.orderBy} options={[['date', 'Fecha'], ['document', 'Documento'], ['customer', 'Cliente']] as const} onChange={(orderBy) => change({ orderBy })} />
    </div>
    <RecordsLayout value={value.layout} onChange={(layout) => change({ layout })} />
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Choice legend="Monto" value={value.amountOperator} options={[['all', 'Todos'], ['greater', 'Mayor que'], ['less', 'Menor que'], ['equal', 'Igual a']] as const} onChange={(amountOperator) => change({ amountOperator })} />
      {value.amountOperator !== 'all' ? <Field label="Monto a comparar *"><input type="number" inputMode="decimal" min="0" step="0.01" value={value.amount} onChange={(event) => change({ amount: event.target.value })} className={inputClass} /></Field> : null}
    </div>
  </div>
}

function CollectionsForm(props: FormProps<CollectionsFilters>) {
  const { value, change } = props
  return <div className="space-y-5">
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Field label="Fecha inicial *"><input type="date" required value={value.from} onChange={(event) => change({ from: event.target.value })} className={inputClass} /></Field>
      <Field label="Hasta *"><input type="date" required value={value.to} onChange={(event) => change({ to: event.target.value })} className={inputClass} /></Field>
    </div>
    <CustomerFields {...props} />
    <fieldset className="min-w-0"><legend className="mb-1.5 text-sm font-medium">Solo pagos en</legend><div className="flex flex-wrap gap-x-4">
      <Check label="Efectivo" checked={value.onlyCash} onChange={(onlyCash) => change({ onlyCash })} />
      <Check label="Cheques" checked={value.onlyChecks} onChange={(onlyChecks) => change({ onlyChecks })} />
      <Check label="Transferencias" checked={value.onlyTransfers} onChange={(onlyTransfers) => change({ onlyTransfers })} />
      <Check label="Tarjeta" checked={value.onlyCards} onChange={(onlyCards) => change({ onlyCards })} />
    </div></fieldset>
    <div className="grid min-w-0 gap-4 lg:grid-cols-3">
      <Choice legend="Estatus" value={value.status} options={[['all', 'Todas'], ['active', 'No canceladas'], ['cancelled', 'Canceladas']] as const} onChange={(status) => change({ status })} />
      <Choice legend="Cheque devuelto" value={value.returnedCheck} options={[['all', 'Todos'], ['yes', 'Sí'], ['no', 'No']] as const} onChange={(returnedCheck) => change({ returnedCheck })} />
      <Choice legend="Ordenado por" value={value.orderBy} options={[['date', 'Fecha'], ['document', 'Documento'], ['customer', 'Cliente']] as const} onChange={(orderBy) => change({ orderBy })} />
    </div>
    <CollectionsLayout value={value.layout} onChange={(layout) => change({ layout })} />
  </div>
}

function NotesForm(props: FormProps<NotesFilters>) {
  const { value, change } = props
  return <div className="space-y-5">
    <div className="grid min-w-0 gap-4 lg:grid-cols-3">
      <Choice legend="Notas de" value={value.noteType} options={[['credit', 'Crédito (−)'], ['debit', 'Débito (+)']] as const} onChange={(noteType) => change({ noteType })} />
      {value.noteType === 'credit' ? <fieldset className="min-w-0"><legend className="mb-1.5 text-sm font-medium">Origen</legend><Check label="Incluir créditos por devolución" checked={value.includeReturns} onChange={(includeReturns) => change({ includeReturns })} /></fieldset> : null}
      <Choice legend="Días desde la factura" value={value.days} options={[['all', 'Todas'], ['upTo30', 'Hasta 30'], ['over30', 'Más de 30']] as const} onChange={(days) => change({ days })} />
    </div>
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Field label="Fecha inicial *"><input type="date" required value={value.from} onChange={(event) => change({ from: event.target.value })} className={inputClass} /></Field>
      <Field label="Hasta *"><input type="date" required value={value.to} onChange={(event) => change({ to: event.target.value })} className={inputClass} /></Field>
    </div>
    <CustomerFields {...props} />
    <div className="grid min-w-0 gap-4 lg:grid-cols-3">
      <Choice legend="NCF" value={value.ncf} options={[['all', 'Todos'], ['with', 'Con NCF'], ['without', 'Sin NCF']] as const} onChange={(ncf) => change({ ncf })} />
      <Choice legend="Estatus" value={value.status} options={[['all', 'Todas'], ['active', 'No canceladas'], ['cancelled', 'Canceladas']] as const} onChange={(status) => change({ status })} />
      <Choice legend="Ordenado por" value={value.orderBy} options={[['date', 'Fecha'], ['document', 'Documento'], ['customer', 'Cliente']] as const} onChange={(orderBy) => change({ orderBy })} />
    </div>
  </div>
}

function OtherIncomeForm({ value, catalogs, change }: FormProps<OtherIncomeFilters>) {
  return <div className="space-y-5">
    <Choice legend="Formato" value={value.format} options={[['list', 'Otros ingresos'], ['byType', 'Por tipo de ingreso']] as const} onChange={(format) => change({ format })} />
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Field label="Fecha inicial *"><input type="date" required value={value.from} onChange={(event) => change({ from: event.target.value })} className={inputClass} /></Field>
      <Field label="Hasta *"><input type="date" required value={value.to} onChange={(event) => change({ to: event.target.value })} className={inputClass} /></Field>
      <Field label="A nombre de"><input value={value.name} maxLength={60} placeholder="Contiene…" onChange={(event) => change({ name: event.target.value })} className={inputClass} /></Field>
      <CatalogSelect label="Tipo de ingreso" value={value.incomeTypeId} items={catalogs?.tiposIngreso} all="Todos" onChange={(incomeTypeId) => change({ incomeTypeId })} />
      <CatalogSelect label="Moneda" value={value.currency} items={catalogs?.monedas} all={null} onChange={(currency) => change({ currency })} />
    </div>
    <div className="grid min-w-0 gap-4 lg:grid-cols-3">
      <Choice legend="Estatus" value={value.status} options={[['all', 'Todas'], ['active', 'No canceladas'], ['cancelled', 'Canceladas']] as const} onChange={(status) => change({ status })} />
      <Choice legend="Ordenado por" value={value.orderBy} options={[['date', 'Fecha'], ['document', 'Documento'], ['name', 'Nombre']] as const} onChange={(orderBy) => change({ orderBy })} />
    </div>
  </div>
}

function ReturnedChecksForm(props: FormProps<ReturnedChecksFilters>) {
  const { value, change } = props
  return <div className="space-y-5">
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Field label="Fecha inicial"><input type="date" value={value.from} onChange={(event) => change({ from: event.target.value })} className={inputClass} /></Field>
      <Field label="Hasta *"><input type="date" required value={value.to} onChange={(event) => change({ to: event.target.value })} className={inputClass} /></Field>
    </div>
    <CustomerFields {...props} />
    <div className="grid min-w-0 gap-4 lg:grid-cols-3">
      <Choice legend="Estatus" value={value.status} options={[['active', 'No canceladas'], ['cancelled', 'Canceladas'], ['all', 'Todas']] as const} onChange={(status) => change({ status })} />
      <Choice legend="Ordenado por" value={value.orderBy} options={[['date', 'Fecha'], ['document', 'Documento'], ['customer', 'Cliente']] as const} onChange={(orderBy) => change({ orderBy })} />
    </div>
    <p className="text-sm text-muted-foreground">Sin fecha inicial se listan todos los cheques devueltos hasta la fecha final.</p>
  </div>
}

function AdvancesForm({ value, catalogs, change, customerPicker }: FormProps<AdvancesFilters>) {
  return <div className="space-y-5">
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Field label="Fecha inicial *"><input type="date" required value={value.from} onChange={(event) => change({ from: event.target.value })} className={inputClass} /></Field>
      <Field label="Hasta *"><input type="date" required value={value.to} onChange={(event) => change({ to: event.target.value })} className={inputClass} /></Field>
      {customerPicker(value.customerId, (customerId) => change({ customerId }))}
      <CatalogSelect label="Moneda" value={value.currency} items={catalogs?.monedas} all={null} onChange={(currency) => change({ currency })} />
      <fieldset className="min-w-0"><legend className="mb-1.5 text-sm font-medium">Balance</legend><Check label="Solo con balance pendiente" checked={value.onlyWithBalance} onChange={(onlyWithBalance) => change({ onlyWithBalance })} /></fieldset>
    </div>
    <div className="grid min-w-0 gap-4 lg:grid-cols-3">
      <Choice legend="Estatus" value={value.status} options={[['all', 'Todas'], ['active', 'No canceladas'], ['cancelled', 'Canceladas']] as const} onChange={(status) => change({ status })} />
      <Choice legend="Ordenado por" value={value.orderBy} options={[['date', 'Fecha'], ['document', 'Documento'], ['customer', 'Cliente']] as const} onChange={(orderBy) => change({ orderBy })} />
    </div>
  </div>
}

function DepositsForm({ value, catalogs, change }: FormProps<DepositsFilters>) {
  return <div className="space-y-5">
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Field label="Fecha inicial *"><input type="date" required value={value.from} onChange={(event) => change({ from: event.target.value })} className={inputClass} /></Field>
      <Field label="Hasta *"><input type="date" required value={value.to} onChange={(event) => change({ to: event.target.value })} className={inputClass} /></Field>
      <CatalogSelect label="Cuenta" value={value.accountId} items={catalogs?.cuentasBanco} all="Todas las cuentas" onChange={(accountId) => change({ accountId })} />
      <CatalogSelect label="Moneda" value={value.currency} items={catalogs?.monedas} all="Todas" onChange={(currency) => change({ currency })} />
    </div>
    <div className="grid min-w-0 gap-4 lg:grid-cols-3">
      <Choice legend="Estatus" value={value.status} options={[['active', 'No canceladas'], ['cancelled', 'Canceladas'], ['all', 'Todas']] as const} onChange={(status) => change({ status })} />
      <Choice legend="Ordenado por" value={value.orderBy} options={[['date', 'Fecha'], ['document', 'Registro']] as const} onChange={(orderBy) => change({ orderBy })} />
    </div>
  </div>
}

function FutureChecksForm(props: FormProps<FutureChecksFilters>) {
  const { value, change } = props
  return <div className="space-y-5">
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Choice legend="Rango por" value={value.dateField} options={[['registered', 'Fecha de registro'], ['deposit', 'Fecha a depositar']] as const} onChange={(dateField) => change({ dateField })} />
      <Field label="Desde *"><input type="date" required value={value.from} onChange={(event) => change({ from: event.target.value })} className={inputClass} /></Field>
      <Field label="Hasta *"><input type="date" required value={value.to} onChange={(event) => change({ to: event.target.value })} className={inputClass} /></Field>
    </div>
    <CustomerFields {...props} />
    <div className="grid min-w-0 gap-4 lg:grid-cols-3">
      <Choice legend="Situación" value={value.state} options={[['all', 'Todos'], ['pending', 'Pendientes'], ['cashed', 'Cobrados']] as const} onChange={(state) => change({ state })} />
      <Choice legend="Estatus" value={value.status} options={[['active', 'No canceladas'], ['cancelled', 'Canceladas'], ['all', 'Todas']] as const} onChange={(status) => change({ status })} />
      <Choice legend="Ordenado por" value={value.orderBy} options={[['deposit', 'Fecha a depositar'], ['date', 'Fecha de registro'], ['customer', 'Cliente']] as const} onChange={(orderBy) => change({ orderBy })} />
    </div>
  </div>
}

function CustomerDirectoryForm(props: FormProps<CustomerDirectoryFilters> & { presentation?: boolean }) {
  const { value, catalogs, change, customerPicker, presentation = true } = props
  const count = changedFields(value, { joinedFrom: '', joinedTo: '', conditionId: '', customerTypeId: '', sellerId: '', cityId: '', routeId: '', sectorId: '', uncollectible: 'all', ncfTypeId: '', status: 'all', itbis: 'all', movement: 'all' })
  return <div className="space-y-5">
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Field label="Nombre"><input value={value.name} maxLength={100} placeholder="Contiene…" onChange={(event) => change({ name: event.target.value })} className={inputClass} /></Field>
      <Field label="Código desde"><input type="number" min="1" step="1" inputMode="numeric" value={value.codeFrom} onChange={(event) => change({ codeFrom: event.target.value })} className={inputClass} /></Field>
      <Field label="Código hasta"><input type="number" min="1" step="1" inputMode="numeric" value={value.codeTo} onChange={(event) => change({ codeTo: event.target.value })} className={inputClass} /></Field>
      {customerPicker(value.customerId, (customerId) => change({ customerId }))}
    </div>
    <FilterDetails count={count}>
      <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Field label="Ingreso desde"><input type="date" value={value.joinedFrom} onChange={(event) => change({ joinedFrom: event.target.value })} className={inputClass} /></Field>
      <Field label="Ingreso hasta"><input type="date" value={value.joinedTo} onChange={(event) => change({ joinedTo: event.target.value })} className={inputClass} /></Field>
      <CatalogSelect label="Condición" value={value.conditionId} items={catalogs?.condiciones} onChange={(conditionId) => change({ conditionId })} />
      </div>
      <CustomerClassification {...props} />
      <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <CatalogSelect label="Tipo NCF" value={value.ncfTypeId} items={catalogs?.tiposNcf} onChange={(ncfTypeId) => change({ ncfTypeId })} />
      <Choice legend="Estatus" value={value.status} options={[['all', 'Todos'], ['active', 'Activos'], ['cancelled', 'Anulados']] as const} onChange={(status) => change({ status })} />
      <Choice legend="Sujeto a ITBIS" value={value.itbis} options={[['all', 'Todos'], ['yes', 'Sí'], ['no', 'No']] as const} onChange={(itbis) => change({ itbis })} />
      <Choice legend="Movimiento en la empresa" value={value.movement} options={[['all', 'Todos'], ['with', 'Con movimiento'], ['without', 'Sin movimiento']] as const} onChange={(movement) => change({ movement })} />
      </div>
      <p className="cxc-filter-note">Movimiento significa tener al menos un registro de cuentas por cobrar activo en la empresa seleccionada. La última venta corresponde a esa empresa. El nivel de precio muestra el código guardado en el cliente.</p>
    </FilterDetails>
    {presentation ? <DirectoryLayout value={value.layout} onChange={(layout) => change({ layout })} /> : null}
    <section className="cxc-presentation-options" aria-label="Presentación"><h3>Presentación</h3><div className="grid min-w-0 gap-4 sm:grid-cols-2">
      <div className="min-w-0 space-y-1.5"><span className="text-sm font-medium">Agrupar por</span>
        <SearchableSelect label="Agrupar por" placeholder="Sin agrupar" value={value.groupBy}
          options={[['none', 'Sin agrupar'], ['city', 'Ciudad'], ['type', 'Tipo de cliente'], ['seller', 'Vendedor'], ['route', 'Ruta'], ['priceLevel', 'Nivel de precio']].map(([code, text]) => ({ value: code, text }))}
          onChange={(groupBy) => change({ groupBy: groupBy as CustomerDirectoryFilters['groupBy'] })} sheet={{ title: 'Agrupar por', searchPlaceholder: 'Buscar agrupación' }} /></div>
      <Choice legend="Ordenado por" value={value.orderBy} options={[['name', 'Nombre'], ['code', 'Código']] as const} onChange={(orderBy) => change({ orderBy })} />
    </div></section>
  </div>
}

function PaymentAgreementsForm({ value, change, customerPicker }: FormProps<PaymentAgreementsFilters>) {
  return <div className="space-y-5">
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Field label="Desde *"><input type="date" required value={value.from} onChange={(event) => change({ from: event.target.value })} className={inputClass} /></Field>
      <Field label="Hasta *"><input type="date" required value={value.to} onChange={(event) => change({ to: event.target.value })} className={inputClass} /></Field>
      {customerPicker(value.customerId, (customerId) => change({ customerId }))}
      <Field label="Nombre"><input value={value.name} maxLength={100} placeholder="Contiene…" onChange={(event) => change({ name: event.target.value })} className={inputClass} /></Field>
    </div>
    <div className="grid min-w-0 gap-4 lg:grid-cols-3">
      <Choice legend="Estatus" value={value.status} options={[['active', 'No cancelados'], ['cancelled', 'Cancelados'], ['all', 'Todos']] as const} onChange={(status) => change({ status })} />
      <Choice legend="Situación" value={value.situation} options={[['all', 'Todos']] as const} onChange={(situation) => change({ situation })} />
      <Choice legend="Ordenado por" value={value.orderBy} options={[['customer', 'Cliente'], ['date', 'Fecha']] as const} onChange={(orderBy) => change({ orderBy })} />
    </div>
    <p className="text-sm text-muted-foreground">Los filtros Abiertos y Cerrados estarán disponibles cuando se confirme su correspondencia con los estados de los acuerdos. Por ahora se incluyen todas las situaciones.</p>
  </div>
}
