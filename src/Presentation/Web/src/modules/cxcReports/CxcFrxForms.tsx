import type { ReactNode } from 'react'
import { Field, inputClass } from '@/modules/accounting/AccountingReadShared'
import type {
  CollectionDetailsFilters, CollectionsFilters, CustomerDirectoryFilters, CustomerHistoryFilters, CustomerLabelsFilters, CxcSummaryFilters,
  InvoiceRecordsFilters,
} from './cxcReportFilters'
import { collectionDetailFormats, collectionLayouts, directoryLayouts, recordLayouts } from './cxcFrxRun'

// Filtros de los formatos FRX de la tercera ola. Mismo estilo que los formularios de CxcReportsPage.

function Choice<T extends string>({ legend, value, options, onChange }: { legend: string; value: T; options: readonly (readonly [T, string, string?])[]; onChange: (value: T) => void }) {
  return <fieldset className="cxc-choice min-w-0"><legend className="mb-1.5 text-sm font-medium">{legend}</legend>
    <div className="flex flex-wrap gap-x-4">{options.map(([option, text]) => <label key={option} className="flex min-h-11 items-center gap-2 text-sm">
      <input type="radio" name={legend} checked={value === option} onChange={() => onChange(option)} />{text}</label>)}</div></fieldset>
}

export function CollectionsLayout({ value, onChange }: { value: CollectionsFilters['layout']; onChange: (value: CollectionsFilters['layout']) => void }) {
  return <div><Choice legend="Formato" value={value} options={collectionLayouts} onChange={onChange} /></div>
}

export function RecordsLayout({ value, onChange }: { value: InvoiceRecordsFilters['layout']; onChange: (value: InvoiceRecordsFilters['layout']) => void }) {
  return <div><Choice legend="Formato" value={value} options={recordLayouts} onChange={onChange} /></div>
}

export function DirectoryLayout({ value, onChange }: { value: CustomerDirectoryFilters['layout']; onChange: (value: CustomerDirectoryFilters['layout']) => void }) {
  return <div><Choice legend="Formato" value={value} options={directoryLayouts} onChange={onChange} />
    {value === 'inactive' ? <p className="text-xs text-muted-foreground">Combine con «Movimiento en la empresa: Sin movimiento» para reproducir el listado de clientes sin movimientos.</p> : null}</div>
}

export function CollectionDetailsForm({ value, change, customerFields }: { value: CollectionDetailsFilters; change: (patch: Partial<CollectionDetailsFilters>) => void; customerFields: ReactNode }) {
  return <div className="space-y-5">
    <div><Choice legend="Formato" value={value.format} options={collectionDetailFormats} onChange={(format) => change({ format })} /></div>
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Field label="Fecha inicial *"><input type="date" required value={value.from} onChange={(event) => change({ from: event.target.value })} className={inputClass} /></Field>
      <Field label="Hasta *"><input type="date" required value={value.to} onChange={(event) => change({ to: event.target.value })} className={inputClass} /></Field>
    </div>
    {customerFields}
    <div className="grid min-w-0 gap-4 lg:grid-cols-2">
      <Choice legend="Estatus" value={value.status} options={[['active', 'No canceladas'], ['cancelled', 'Canceladas'], ['all', 'Todas']] as const} onChange={(status) => change({ status })} />
      <Choice legend="Ordenado por" value={value.orderBy} options={[['date', 'Fecha'], ['document', 'Cobro'], ['customer', 'Cliente'], ['seller', 'Vendedor']] as const} onChange={(orderBy) => change({ orderBy })} />
    </div>
    <p className="text-sm text-muted-foreground">Una fila por factura cobrada. Días = fecha del cobro − fecha de la factura. Los cobros anulados se listan sin sumar.</p>
  </div>
}

export function CustomerHistoryForm({ value, change, customerPicker }: { value: CustomerHistoryFilters; change: (patch: Partial<CustomerHistoryFilters>) => void; customerPicker: ReactNode }) {
  const sections = [['sales', 'Ventas', 'CXCREPHISTORIALCLIENTE003'], ['notes', 'Notas de débito / crédito', 'CXCREPHISTORIALCLIENTE004'], ['orders', 'Pedidos', 'CXCREPHISTORIALCLIENTE006']] as const
  return <div className="space-y-5">
    <div><Choice legend="Sección" value={value.section} options={sections} onChange={(section) => change({ section })} /></div>
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      {customerPicker}
      <Field label="Desde"><input type="date" value={value.from} onChange={(event) => change({ from: event.target.value })} className={inputClass} /></Field>
      <Field label="Hasta *"><input type="date" required value={value.to} onChange={(event) => change({ to: event.target.value })} className={inputClass} /></Field>
    </div>
    <Choice legend="Estatus" value={value.status} options={[['all', 'Todos'], ['active', 'Activos'], ['cancelled', 'Anulados']] as const} onChange={(status) => change({ status })} />
    <p className="text-sm text-muted-foreground">Sin fecha inicial se muestra todo el historial (máximo 5 000 documentos). Los anulados se marcan con N y no suman.</p>
  </div>
}

export function SummaryForm({ value, change, currency }: { value: CxcSummaryFilters; change: (patch: Partial<CxcSummaryFilters>) => void; currency: ReactNode }) {
  return <div className="space-y-5">
    <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <Field label="Fecha inicial *"><input type="date" required value={value.from} onChange={(event) => change({ from: event.target.value })} className={inputClass} /></Field>
      <Field label="Hasta *"><input type="date" required value={value.to} onChange={(event) => change({ to: event.target.value })} className={inputClass} /></Field>
      {currency}
    </div>
    <p className="text-sm text-muted-foreground">Balance anterior y final con el procedimiento de balance a una fecha; los movimientos del período usan las mismas fuentes.</p>
  </div>
}

export function CustomerLabelsOptions({ value, change }: { value: CustomerLabelsFilters; change: (patch: Partial<CustomerLabelsFilters>) => void }) {
  return <div className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
    <Field label="Copias por cliente *"><input type="number" min="1" max="50" step="1" inputMode="numeric" value={value.copies} onChange={(event) => change({ copies: event.target.value })} className={inputClass} /></Field>
    <p className="text-sm text-muted-foreground sm:col-span-2">Cada etiqueta lleva empresa, teléfono, código de barras del cliente y nombre. Solo clientes activos.</p>
  </div>
}
