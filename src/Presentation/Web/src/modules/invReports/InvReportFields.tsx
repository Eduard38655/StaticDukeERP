import { useRef } from 'react'
import { SearchableSelect, type SearchableSelectOption } from '@/components/ui/SearchableSelect'
import { inputClass } from '@/modules/accounting/AccountingReadShared'
import { searchInvCustomers, searchInvProducts, type InvCustomerOption, type InvProductOption } from './invReportsApi'

export interface PickedEntity { code: number; text: string; lines: string[] }

export function CatalogSelect({ label, value, items, onChange, all = 'Todos' }: {
  label: string; value: string; items: { code: number; description: string }[] | undefined; onChange: (value: string) => void
  all?: string | null
}) {
  const options = [...(all === null ? [] : [{ value: '', text: all }]), ...(items ?? []).map((item) => ({ value: String(item.code), text: item.description }))]
  return <div className="min-w-0 space-y-1.5"><span className="text-sm font-medium">{label}</span>
    <SearchableSelect label={label} placeholder={all ?? label} value={value} onChange={onChange} options={options}
      sheet={{ title: label, searchPlaceholder: `Buscar ${label.toLowerCase()}` }} /></div>
}

/** Selector con búsqueda en la API (productos o clientes). Conserva la opción elegida aunque cambie la búsqueda. */
export function EntityPicker({ kind, value, required = false, picked, onChange }: {
  kind: 'product' | 'customer'; value: string; required?: boolean; picked: Record<string, PickedEntity>
  onChange: (code: string, entity?: PickedEntity) => void
}) {
  const found = useRef<Record<string, PickedEntity>>({})
  const label = kind === 'product' ? 'Producto' : 'Cliente'
  const all = kind === 'product' ? 'Todos los productos' : 'Todos los clientes'
  const option = (entity: PickedEntity): SearchableSelectOption => ({ value: String(entity.code), text: entity.text, sheetTitle: entity.text, sheetLines: entity.lines })
  const fromProduct = (product: InvProductOption): PickedEntity => ({
    code: product.code, text: `[${product.code}] ${product.description}${product.rawStatus !== 0 ? ' (nulo)' : ''}`,
    lines: [[product.reference && `Ref. ${product.reference}`, product.barcode && `Barra ${product.barcode}`].filter(Boolean).join(' · ')].filter(Boolean),
  })
  const fromCustomer = (customer: InvCustomerOption): PickedEntity => ({
    code: customer.code, text: `[${customer.code}] ${customer.name}${customer.rawStatus !== 0 ? ' (inactivo)' : ''}`,
    lines: customer.rnc ? [`RNC ${customer.rnc}`] : [],
  })
  const base = required ? [] : [{ value: '', text: all }]
  const options = [...base, ...(value && picked[value] ? [option(picked[value])] : [])]
  return <div className="min-w-0 space-y-1.5"><span className="text-sm font-medium">{label}{required ? ' *' : ''}</span>
    <SearchableSelect label={label} placeholder={required ? `Busca ${label.toLowerCase()} por código o nombre` : all} value={value}
      onChange={(code) => onChange(code, found.current[code] ?? picked[code])} options={options}
      searchOptions={async (search, signal) => {
        const items = kind === 'product'
          ? (await searchInvProducts(search.trim(), signal)).map(fromProduct)
          : (await searchInvCustomers(search.trim(), signal)).map(fromCustomer)
        for (const item of items) found.current[String(item.code)] = item
        return [...base, ...items.map(option)]
      }}
      sheet={{ title: label, searchPlaceholder: kind === 'product' ? 'Código, descripción, referencia o barra' : 'Código, nombre o RNC' }} /></div>
}

export function Choice<T extends string>({ legend, value, options, onChange }: {
  legend: string; value: T; options: readonly (readonly [T, string])[]; onChange: (value: T) => void
}) {
  return <fieldset className="cxc-choice min-w-0"><legend className="mb-1.5 text-sm font-medium">{legend}</legend>
    <div className="flex flex-wrap gap-x-4">{options.map(([option, text]) => <label key={option} className="flex min-h-11 items-center gap-2 text-sm">
      <input type="radio" name={legend} checked={value === option} onChange={() => onChange(option)} />{text}</label>)}</div></fieldset>
}

export function Check({ label, checked, onChange }: { label: string; checked: boolean; onChange: (value: boolean) => void }) {
  return <label className="cxc-check flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" checked={checked} onChange={(event) => onChange(event.target.checked)} />{label}</label>
}

export function TextField({ label, value, onChange, type = 'text', required = false, inputMode, max }: {
  label: string; value: string; onChange: (value: string) => void; type?: 'text' | 'date' | 'number'; required?: boolean
  inputMode?: 'numeric' | 'decimal'; max?: number
}) {
  return <label className="min-w-0 space-y-1.5"><span className="text-sm font-medium">{label}{required ? ' *' : ''}</span>
    <input className={inputClass} type={type} value={value} required={required} inputMode={inputMode} maxLength={max}
      onChange={(event) => onChange(event.target.value)} /></label>
}
