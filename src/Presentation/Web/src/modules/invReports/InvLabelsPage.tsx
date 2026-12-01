import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { FiArrowLeft, FiArrowRight, FiLoader, FiPrinter, FiRefreshCw, FiTag } from 'react-icons/fi'
import { Button } from '@/components/ui/button'
import { panelClass } from '@/modules/accounting/AccountingReadShared'
import { formatAmount } from '@/modules/cxcReports/cxcReportFilters'
import '@/modules/cxcReports/cxcReports.css'
import './invLabels.css'
import { hasAccess } from '@/modules/security/access'
import { useAppStore } from '@/store/useAppStore'
import { code128Bars } from './code128'
import { CatalogSelect, Choice, EntityPicker, TextField, type PickedEntity } from './InvReportFields'
import { getInvCatalogs, getInvLabels, type InvCatalogs, type InvLabels } from './invReportsApi'
import { labelError, labelQuery, labelSheets, type LabelFilters, type LabelFormat } from './invLabels'

const formatOptions = [['monarch', 'Monarch'], ['small', 'Label pequeño'], ['large', 'Label grande']] as const
const sourceOptions = [['products', 'Productos'], ['purchase', 'Factura de compra']] as const
const priceOptions = [['cash', 'Contado'], ['credit', 'Crédito'], ['none', 'Sin precio']] as const

function Barcode({ value, height = 34 }: { value: string; height?: number }) {
  const { bars, modules } = code128Bars(value)
  if (!modules) return null
  return <svg className="inv-label-barcode" viewBox={`0 0 ${modules} ${height}`} preserveAspectRatio="none" role="img" aria-label={`Código de barras ${value}`}>
    {bars.map((bar) => <rect key={bar.x} x={bar.x} y={0} width={bar.width} height={height} />)}
  </svg>
}

export default function InvLabelsPage() {
  const session = useAppStore((state) => state.sesion)
  const allowed = hasAccess(session, 20)
  const [filters, setFilters] = useState<LabelFilters>({ source: 'products', purchaseNumber: '', productId: '', departmentId: '', brandId: '', supplierId: '', search: '', copies: '1', format: 'monarch', price: 'cash' })
  const [catalogs, setCatalogs] = useState<InvCatalogs | null>(null)
  const [picked, setPicked] = useState<Record<string, PickedEntity>>({})
  const [result, setResult] = useState<{ data: InvLabels; format: LabelFormat; price: LabelFilters['price'] } | null>(null)
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)
  const request = useRef<AbortController | null>(null)

  useEffect(() => {
    if (!allowed) return
    const controller = new AbortController()
    getInvCatalogs(controller.signal).then(setCatalogs).catch(() => undefined)
    return () => { controller.abort(); request.current?.abort() }
  }, [allowed])

  if (!allowed) return <section className={panelClass}><h1 className="text-xl font-semibold">Etiquetas</h1><p className="mt-2 text-sm">No tienes permiso para imprimir etiquetas (código 20).</p></section>
  const update = (patch: Partial<LabelFilters>) => setFilters((current) => ({ ...current, ...patch }))
  const generate = async (event: FormEvent) => {
    event.preventDefault()
    if (loading) return
    const invalid = labelError(filters)
    if (invalid) { setError(invalid); return }
    request.current?.abort()
    const controller = new AbortController()
    request.current = controller
    setError(''); setLoading(true)
    try {
      const data = await getInvLabels(labelQuery(filters), controller.signal)
      if (!controller.signal.aborted) setResult({ data, format: filters.format, price: filters.price })
    } catch (failure) {
      if (!controller.signal.aborted) setError(failure instanceof Error ? failure.message : 'No se pudieron preparar las etiquetas.')
    } finally {
      if (request.current === controller) setLoading(false)
    }
  }
  const sheets = result ? labelSheets(result.data.labels) : []

  return <section className="cxc-report-page inv-labels-page">
    <header className="cxc-page-heading print:hidden">
      <div><p className="cxc-eyebrow">Inventario / Reportes</p><h1>Etiquetas de productos</h1></div>
      <p><Link to="/inventario/reportes" className="inline-flex min-h-11 items-center gap-2 text-primary underline"><FiArrowLeft aria-hidden="true" />Volver a reportes</Link></p>
    </header>
    <form onSubmit={generate} className="cxc-filter-panel print:hidden" aria-labelledby="inv-labels-title" aria-busy={loading}>
      <header className="cxc-filter-heading"><div><p className="cxc-eyebrow">Inventario</p><h2 id="inv-labels-title">Etiquetas con código de barras</h2>
        <p>Imprime etiquetas de los productos filtrados o de los artículos de una factura de compra (una por unidad comprada).</p></div><FiTag aria-hidden="true" /></header>
      <div className="cxc-filter-body">
        <Choice legend="Origen" value={filters.source} options={sourceOptions} onChange={(source) => update({ source })} />
        <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {filters.source === 'purchase'
            ? <TextField label="Número de compra" required value={filters.purchaseNumber} max={20} onChange={(purchaseNumber) => update({ purchaseNumber })} />
            : <>
              <EntityPicker kind="product" value={filters.productId} picked={picked}
                onChange={(code, entity) => { if (entity) setPicked((current) => ({ ...current, [code]: entity })); update({ productId: code }) }} />
              <CatalogSelect label="Departamento" value={filters.departmentId} items={catalogs?.departamentos} onChange={(departmentId) => update({ departmentId })} />
              <CatalogSelect label="Marca" value={filters.brandId} items={catalogs?.marcas} onChange={(brandId) => update({ brandId })} />
              <CatalogSelect label="Suplidor" value={filters.supplierId} items={catalogs?.suplidores} onChange={(supplierId) => update({ supplierId })} />
              <TextField label="Descripción, referencia o barra contiene" value={filters.search} max={60} onChange={(search) => update({ search })} />
              <TextField label="Copias por producto" type="number" inputMode="numeric" value={filters.copies} onChange={(copies) => update({ copies })} />
            </>}
        </div>
        <Choice legend="Formato" value={filters.format} options={formatOptions} onChange={(format) => update({ format })} />
        <Choice legend="Precio en la etiqueta" value={filters.price} options={priceOptions} onChange={(price) => update({ price })} />
        {error ? <p role="alert" className="cxc-alert cxc-alert-error">{error}</p> : null}
      </div>
      <footer className="cxc-filter-actions"><p>Máximo 2 000 etiquetas por lote.</p>
        <div><Button type="submit" className="cxc-action-button cxc-generate-button" disabled={loading}>
          {loading ? <FiLoader className="cxc-loading-icon" aria-hidden="true" /> : result ? <FiRefreshCw aria-hidden="true" /> : <FiArrowRight aria-hidden="true" />}
          {loading ? 'Preparando…' : result ? 'Actualizar etiquetas' : 'Preparar etiquetas'}</Button></div></footer>
    </form>
    {result ? <section className="cxc-result-section" aria-label="Etiquetas">
      <div className="cxc-result-toolbar print:hidden"><div><p className="cxc-eyebrow">Resultado</p>
        <span>{result.data.labels.length} productos · {result.data.totalCopies} etiquetas</span></div>
        <div className="cxc-export-actions"><Button variant="outline" className="cxc-action-button" onClick={() => window.print()} disabled={!result.data.labels.length}><FiPrinter aria-hidden="true" />Imprimir</Button></div></div>
      {result.data.labels.length === 0 ? <p className="cxc-report-placeholder">No hay productos con los filtros seleccionados.</p>
        : <div className={`inv-label-sheet inv-label-${result.format}`}>
          {sheets.map(({ key, label }) => <article key={key} className="inv-label">
            <p className="inv-label-name">{label.description}</p>
            <Barcode value={label.barcode} height={result.format === 'large' ? 40 : 30} />
            <p className="inv-label-code">{label.barcode}{label.reference ? ` · ${label.reference}` : ''}</p>
            {result.price !== 'none' ? <p className="inv-label-price">RD$ {formatAmount(result.price === 'cash' ? label.cashPrice : label.creditPrice)}</p> : null}
          </article>)}
        </div>}
      <style>{'@media print { @page { size: auto; margin: 5mm; } }'}</style>
    </section> : null}
  </section>
}
