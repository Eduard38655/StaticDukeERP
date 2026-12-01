import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { FiArrowRight, FiDownload, FiFileText, FiLoader, FiPrinter, FiRefreshCw, FiSliders, FiTag } from 'react-icons/fi'
import { Button } from '@/components/ui/button'
import { SearchableSelect } from '@/components/ui/SearchableSelect'
import { panelClass } from '@/modules/accounting/AccountingReadShared'
import { downloadCsv } from '@/modules/cxcReports/cxcReportFilters'
import '@/modules/cxcReports/cxcReports.css'
import { hasAccess } from '@/modules/security/access'
import { useAppStore } from '@/store/useAppStore'
import {
  defaultInvFilters, fieldsFor, invFilterError, invQuery, invReportCsv, invReportGroups, invReports, maxRangeDays,
  type InvFilterField, type InvFilters, type InvReportKey,
} from './invReportCatalog'
import { CatalogSelect, Check, Choice, EntityPicker, TextField, type PickedEntity } from './InvReportFields'
import { getInvCatalogs, getInvReport, type InvCatalogs, type InvReport } from './invReportsApi'
import { InvReportView } from './InvReportView'

const statusOptions = [['all', 'Todos'], ['active', 'Activos'], ['cancelled', 'Nulos']] as const
const saleTypeOptions = [['all', 'Todas'], ['cash', 'Contado'], ['credit', 'Crédito']] as const
const stockOptions = [['all', 'Todas'], ['positive', 'Mayor que cero'], ['zero', 'En cero'], ['nonPositive', 'Cero o negativa'], ['negative', 'Negativa'], ['nonZero', 'Diferente de cero']] as const
const orderOptions = [['description', 'Descripción'], ['code', 'Código']] as const
const operatorOptions = [['all', 'Todos'], ['gt', 'Mayor'], ['ge', 'Mayor o igual'], ['lt', 'Menor'], ['le', 'Menor o igual'], ['eq', 'Igual'], ['ne', 'Diferente']] as const

export default function InvReportsPage() {
  const session = useAppStore((state) => state.sesion)
  const allowed = useMemo(() => invReports.filter((report) => report.codes.some((code) => hasAccess(session, code))), [session])
  const canPrintLabels = hasAccess(session, 20)
  const [params, setParams] = useSearchParams()
  const requested = params.get('reporte') as InvReportKey | null
  const selected = allowed.find((report) => report.key === requested) ?? allowed[0]
  const [filters, setFilters] = useState<InvFilters>(() => defaultInvFilters(new Date()))
  const [catalogs, setCatalogs] = useState<InvCatalogs | null>(null)
  const [catalogError, setCatalogError] = useState('')
  const [picked, setPicked] = useState<Record<string, PickedEntity>>({})
  const [result, setResult] = useState<{ key: InvReportKey; report: InvReport; summary: string; filtersKey: string } | null>(null)
  const [error, setError] = useState<{ key: InvReportKey; message: string } | null>(null)
  const [loadingKey, setLoadingKey] = useState<InvReportKey | null>(null)
  const request = useRef<AbortController | null>(null)

  useEffect(() => {
    if (!allowed.length) return
    const controller = new AbortController()
    getInvCatalogs(controller.signal).then(setCatalogs).catch((failure: unknown) => {
      if (!controller.signal.aborted) setCatalogError(failure instanceof Error ? failure.message : 'No se pudieron cargar los catálogos.')
    })
    return () => controller.abort()
  }, [allowed.length])
  useEffect(() => () => { request.current?.abort(); request.current = null }, [selected?.key])

  if (!selected) return <section className={panelClass}><h1 className="text-xl font-semibold">Reportes de inventario</h1>
    <p className="mt-2 text-sm">No tienes permiso para ningún reporte de inventario, ventas o compras.</p>
    {canPrintLabels ? <p className="mt-3 text-sm"><Link className="text-primary underline" to="/inventario/reportes/etiquetas">Imprimir etiquetas</Link></p> : null}</section>

  const key = selected.key
  const format = filters.formats[key]
  const fields = fieldsFor(selected, format)
  const has = (field: InvFilterField) => fields.includes(field)
  const update = (patch: Partial<InvFilters>) => setFilters((current) => ({ ...current, ...patch }))
  const loading = loadingKey === key
  const visible = result?.key === key ? result : null
  const currentKey = JSON.stringify({ format, query: invQuery(selected, filters) })
  const changed = visible !== null && visible.filtersKey !== currentKey
  const name = (items: { code: number; description: string }[] | undefined, code: string) =>
    items?.find((item) => String(item.code) === code)?.description ?? code

  const selectReport = (next: string) => {
    if (!allowed.some((report) => report.key === next) || next === key) return
    request.current?.abort(); request.current = null
    setLoadingKey(null); setError(null)
    setParams({ reporte: next }, { replace: true })
  }
  const reset = () => {
    request.current?.abort(); request.current = null
    setLoadingKey(null); setError(null)
    setFilters((current) => ({ ...defaultInvFilters(new Date()), formats: current.formats }))
  }
  const describe = () => {
    const parts: string[] = []
    const lastSales = key === 'salesDetail' && format === 'lastSales'
    if (has('range') && !lastSales) parts.push(`Desde ${formatDay(filters.from)} hasta ${formatDay(filters.to)}`)
    if (has('asOf')) parts.push(lastSales ? `Última venta antes del ${formatDay(filters.asOf)}` : `Al ${formatDay(filters.asOf)}`)
    if (has('product') && filters.productId) parts.push(`Producto ${picked[`p${filters.productId}`]?.text ?? filters.productId}`)
    if (has('customer') && filters.customerId) parts.push(`Cliente ${picked[`c${filters.customerId}`]?.text ?? filters.customerId}`)
    if (has('department') && filters.departmentId) parts.push(`Departamento ${name(catalogs?.departamentos, filters.departmentId)}`)
    if (has('brand') && filters.brandId) parts.push(`Marca ${name(catalogs?.marcas, filters.brandId)}`)
    if (has('supplier') && filters.supplierId) parts.push(`Suplidor ${name(catalogs?.suplidores, filters.supplierId)}`)
    if (has('seller') && filters.sellerId) parts.push(`Vendedor ${name(catalogs?.vendedores, filters.sellerId)}`)
    if (has('route') && filters.routeId) parts.push(`Ruta ${name(catalogs?.rutas, filters.routeId)}`)
    if (has('warehouse') && filters.warehouseId) parts.push(`Almacén ${name(catalogs?.almacenes, filters.warehouseId)}`)
    if (has('adjustmentType') && filters.adjustmentTypeId) parts.push(`Tipo ${name(catalogs?.tiposAjuste, filters.adjustmentTypeId)}`)
    if (has('list') && filters.listId) parts.push(`Lista ${name(catalogs?.listasProductos, filters.listId)}`)
    if (has('saleType') && filters.saleType !== 'all') parts.push(filters.saleType === 'cash' ? 'Contado' : 'Crédito')
    if (has('stock') && filters.stock !== 'all') parts.push(`Existencia: ${stockOptions.find(([value]) => value === filters.stock)?.[1]}`)
    if (has('search') && filters.search.trim()) parts.push(`Contiene «${filters.search.trim()}»`)
    if (has('top')) parts.push(`Primeros ${filters.top}`)
    return parts.join(' · ')
  }

  const generate = async (event: FormEvent) => {
    event.preventDefault()
    if (loading) return
    const invalid = invFilterError(selected, filters)
    if (invalid) { setError({ key, message: invalid }); return }
    request.current?.abort()
    const controller = new AbortController()
    request.current = controller
    setError(null); setLoadingKey(key)
    try {
      const report = await getInvReport(selected.endpoint, invQuery(selected, filters), controller.signal)
      if (controller.signal.aborted || request.current !== controller) return
      setResult({ key, report, summary: describe(), filtersKey: currentKey })
    } catch (failure) {
      if (!controller.signal.aborted) setError({ key, message: failure instanceof Error ? failure.message : 'No se pudo generar el reporte.' })
    } finally {
      if (request.current === controller || request.current === null) setLoadingKey(null)
    }
  }
  const exportCsv = () => {
    if (!visible) return
    const { fileName, csv } = invReportCsv(visible.report)
    downloadCsv(fileName, csv)
  }
  const pick = (prefix: 'p' | 'c', code: string, entity?: PickedEntity) => {
    if (entity) setPicked((current) => ({ ...current, [`${prefix}${code}`]: entity }))
  }
  const pickedBy = (prefix: 'p' | 'c') => Object.fromEntries(Object.entries(picked).filter(([entry]) => entry.startsWith(prefix))
    .map(([entry, entity]) => [entry.slice(1), entity]))
  const range = maxRangeDays(selected, format)
  const formatInfo = selected.formats.find((item) => item.value === format) ?? selected.formats[0]

  return <section className="cxc-report-page">
    <header className="cxc-page-heading print:hidden">
      <div><p className="cxc-eyebrow">Inventario / Reportes</p><h1>Reportes de inventario, ventas y compras</h1></div>
      <p>Genera, imprime y exporta los reportes del menú de inventario con los formatos del sistema anterior.</p>
    </header>
    <div className="cxc-workspace">
      <aside className="cxc-report-index print:hidden">
        <div className="cxc-index-heading"><FiFileText aria-hidden="true" /><span>Biblioteca de reportes</span><span className="cxc-count">{allowed.length}</span></div>
        <nav aria-label="Reportes disponibles">
          {invReportGroups.map((group) => {
            const reports = allowed.filter((report) => report.group === group)
            return reports.length ? <div key={group} className="cxc-index-group"><p>{group}</p>
              {reports.map((report) => <button key={report.key} type="button" aria-current={report.key === key ? 'page' : undefined}
                aria-pressed={report.key === key} onClick={() => selectReport(report.key)} className="cxc-index-item">
                <span>{report.title}</span>{report.key === key ? <FiArrowRight aria-hidden="true" /> : null}
              </button>)}
              {group === 'Inventario' && canPrintLabels ? <Link to="/inventario/reportes/etiquetas" className="cxc-index-item"><span>Etiquetas</span><FiTag aria-hidden="true" /></Link> : null}
            </div> : null
          })}
        </nav>
      </aside>
      <div className="cxc-report-main">
        <div className="cxc-report-switcher print:hidden">
          <label className="cxc-eyebrow">Selecciona un reporte</label>
          <SearchableSelect label="Reporte" placeholder="Buscar reporte" value={key} onChange={selectReport}
            options={allowed.map((report) => ({ value: report.key, text: report.title, sheetTitle: report.title, sheetLines: [report.group] }))}
            sheet={{ title: 'Reportes de inventario', searchPlaceholder: 'Buscar reporte' }} />
          {canPrintLabels ? <Link to="/inventario/reportes/etiquetas" className="mt-3 inline-flex min-h-11 items-center gap-2 text-sm text-primary underline"><FiTag aria-hidden="true" />Imprimir etiquetas</Link> : null}
        </div>
        <form key={key} onSubmit={generate} className="cxc-filter-panel print:hidden" aria-labelledby="inv-filters-title" aria-busy={loading}>
          <header className="cxc-filter-heading"><div><p className="cxc-eyebrow">{selected.group}</p>
            <h2 id="inv-filters-title">{selected.title}</h2><p>{selected.description}</p></div><FiSliders aria-hidden="true" /></header>
          <div className="cxc-filter-body">
            {catalogError ? <p role="alert" className="cxc-alert cxc-alert-error">{catalogError}</p> : null}
            {selected.formats.length > 1 ? <div className="min-w-0 space-y-1.5"><span className="text-sm font-medium">Formato</span>
              <SearchableSelect label="Formato" placeholder="Formato" value={format}
                onChange={(value) => update({ formats: { ...filters.formats, [key]: value || selected.formats[0].value } })}
                options={selected.formats.map((item) => ({ value: item.value, text: item.label, sheetTitle: item.label, sheetLines: [item.frx] }))}
                sheet={{ title: 'Formato', searchPlaceholder: 'Buscar formato' }} /></div> : null}
            <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
              {has('asOf') ? <TextField label={key === 'salesDetail' ? 'Última venta antes del' : 'Fecha de corte'} type="date" required value={filters.asOf} onChange={(asOf) => update({ asOf })} /> : null}
              {has('range') ? <TextField label={key === 'salesDetail' && format === 'lastSales' ? 'Desde (opcional)' : 'Desde'} type="date"
                required={!(key === 'salesDetail' && format === 'lastSales')} value={filters.from} onChange={(from) => update({ from })} /> : null}
              {has('range') && !(key === 'salesDetail' && format === 'lastSales') ? <TextField label="Hasta" type="date" required value={filters.to} onChange={(to) => update({ to })} /> : null}
              {has('product') ? <EntityPicker kind="product" required={key === 'movements'} value={filters.productId} picked={pickedBy('p')}
                onChange={(code, entity) => { pick('p', code, entity); update({ productId: code }) }} /> : null}
              {has('customer') ? <EntityPicker kind="customer" value={filters.customerId} picked={pickedBy('c')}
                onChange={(code, entity) => { pick('c', code, entity); update({ customerId: code }) }} /> : null}
              {has('list') ? <CatalogSelect label="Lista de productos *" value={filters.listId} items={catalogs?.listasProductos} all={null} onChange={(listId) => update({ listId })} /> : null}
              {has('department') ? <CatalogSelect label="Departamento" value={filters.departmentId} items={catalogs?.departamentos} onChange={(departmentId) => update({ departmentId })} /> : null}
              {has('brand') ? <CatalogSelect label="Marca" value={filters.brandId} items={catalogs?.marcas} onChange={(brandId) => update({ brandId })} /> : null}
              {has('supplier') ? <CatalogSelect label="Suplidor" value={filters.supplierId} items={catalogs?.suplidores} onChange={(supplierId) => update({ supplierId })} /> : null}
              {has('seller') ? <CatalogSelect label="Vendedor" value={filters.sellerId} items={catalogs?.vendedores} onChange={(sellerId) => update({ sellerId })} /> : null}
              {has('route') ? <CatalogSelect label="Ruta" value={filters.routeId} items={catalogs?.rutas} onChange={(routeId) => update({ routeId })} /> : null}
              {has('warehouse') ? <CatalogSelect label="Almacén" value={filters.warehouseId} items={catalogs?.almacenes} onChange={(warehouseId) => update({ warehouseId })} /> : null}
              {has('adjustmentType') ? <CatalogSelect label="Tipo de ajuste" value={filters.adjustmentTypeId} items={catalogs?.tiposAjuste} onChange={(adjustmentTypeId) => update({ adjustmentTypeId })} /> : null}
              {has('search') ? <TextField label="Descripción, referencia o barra contiene" value={filters.search} max={60} onChange={(search) => update({ search })} /> : null}
              {has('top') ? <TextField label="Cantidad de productos" type="number" inputMode="numeric" value={filters.top} onChange={(top) => update({ top })} /> : null}
            </div>
            {has('status') ? <Choice legend="Estado" value={filters.status} options={statusOptions} onChange={(status) => update({ status })} /> : null}
            {has('saleType') ? <Choice legend="Tipo de venta" value={filters.saleType} options={saleTypeOptions} onChange={(saleType) => update({ saleType })} /> : null}
            {has('stock') ? <Choice legend="Existencia" value={filters.stock} options={stockOptions} onChange={(stock) => update({ stock })} /> : null}
            {has('stockCondition') ? <div className="grid min-w-0 gap-4 sm:grid-cols-2">
              <Choice legend="Existencia" value={filters.stockOperator} options={operatorOptions} onChange={(stockOperator) => update({ stockOperator })} />
              {filters.stockOperator !== 'all' ? <TextField label="Valor de existencia" type="number" inputMode="decimal" value={filters.stockValue} onChange={(stockValue) => update({ stockValue })} /> : null}
            </div> : null}
            {has('orderBy') ? <Choice legend="Ordenado por" value={filters.orderBy} options={orderOptions} onChange={(orderBy) => update({ orderBy })} /> : null}
            {has('movementTypes') ? <fieldset className="min-w-0"><legend className="mb-1.5 text-sm font-medium">Tipos de movimiento</legend>
              <div className="grid gap-x-4 sm:grid-cols-3">
                <Check label="Compras" checked={filters.purchases} onChange={(purchases) => update({ purchases })} />
                <Check label="Ventas" checked={filters.sales} onChange={(sales) => update({ sales })} />
                <Check label="Devoluciones de ventas" checked={filters.salesReturns} onChange={(salesReturns) => update({ salesReturns })} />
                <Check label="Devoluciones de compras" checked={filters.purchaseReturns} onChange={(purchaseReturns) => update({ purchaseReturns })} />
                <Check label="Ajustes de entrada" checked={filters.adjustmentsIn} onChange={(adjustmentsIn) => update({ adjustmentsIn })} />
                <Check label="Ajustes de salida" checked={filters.adjustmentsOut} onChange={(adjustmentsOut) => update({ adjustmentsOut })} />
              </div></fieldset> : null}
            {has('includeServices') ? <Check label="Incluir servicios" checked={filters.includeServices} onChange={(includeServices) => update({ includeServices })} /> : null}
            <p className="cxc-filter-note">Formato legacy {formatInfo.frx}.{range && has('range') ? ` Rango máximo: ${range} días.` : ''} Los documentos nulos se listan pero no suman en los totales.</p>
            {error?.key === key ? <p role="alert" className="cxc-alert cxc-alert-error">{error.message}</p> : null}
          </div>
          <footer className="cxc-filter-actions">
            <p>{loading ? 'Preparando el reporte con los filtros seleccionados…' : 'Los filtros se conservan al cambiar de reporte.'}</p>
            <div><Button type="button" variant="outline" onClick={reset} className="cxc-action-button" disabled={loading}>Restablecer</Button>
              <Button type="submit" className="cxc-action-button cxc-generate-button" disabled={loading}>
                {loading ? <FiLoader className="cxc-loading-icon" aria-hidden="true" /> : visible ? <FiRefreshCw aria-hidden="true" /> : <FiArrowRight aria-hidden="true" />}
                {loading ? 'Generando…' : visible ? 'Actualizar reporte' : 'Generar reporte'}
              </Button></div>
          </footer>
        </form>

        {loading ? <div className="cxc-progress print:hidden" role="status"><FiLoader className="cxc-loading-icon" aria-hidden="true" /><div><strong>Generando {selected.title.toLowerCase()}</strong><p>El reporte aparecerá aquí cuando termine la consulta.</p></div></div> : null}
        {visible ? <section className="cxc-result-section" aria-label="Resultado del reporte">
          <div className="cxc-result-toolbar print:hidden"><div><p className="cxc-eyebrow">Resultado</p><span>{visible.report.rowCount.toLocaleString('es-DO')} registros</span></div>
            <div className="cxc-export-actions"><Button variant="outline" className="cxc-action-button" onClick={exportCsv}><FiDownload aria-hidden="true" />Excel (CSV)</Button>
              <Button variant="outline" className="cxc-action-button" onClick={() => window.print()}><FiPrinter aria-hidden="true" />Imprimir / PDF</Button></div></div>
          {changed ? <p className="cxc-alert cxc-alert-changed print:hidden" role="status"><FiRefreshCw aria-hidden="true" /><span>Cambiaste los filtros. Actualiza el reporte para aplicarlos. La impresión y el CSV conservan el resultado generado.</span></p> : null}
          <article className="cxc-print-document" aria-live="polite">
            <header className="cxc-document-heading">
              <p className="cxc-eyebrow">DukeERP · Inventario</p><h2>{visible.report.title}</h2>
              <p>{[visible.summary, ...visible.report.criteria.filter((item) => !item.startsWith('Desde') && !item.startsWith('Al '))].filter(Boolean).join(' · ')}</p>
              <p className="cxc-document-date">Generado: {new Date(visible.report.generatedAt).toLocaleString('es-DO')}</p>
            </header>
            <InvReportView report={visible.report} />
            <style>{`@media print { @page { size: letter ${visible.report.orientation}; margin: 10mm; } }`}</style>
          </article>
        </section> : !loading ? <div className="cxc-report-placeholder print:hidden"><span className="cxc-placeholder-icon"><FiFileText aria-hidden="true" /></span>
          <div><h3>Tu reporte aparecerá aquí</h3><p>Revisa los filtros de {selected.title.toLowerCase()} y selecciona «Generar reporte».</p></div></div> : null}
      </div>
    </div>
  </section>
}

function formatDay(value: string): string {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value)
  return match ? `${match[3]}/${match[2]}/${match[1]}` : value
}
