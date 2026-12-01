import { useCallback, useState } from 'react'
import { getAccountConfigurations } from './accountingReadApi'
import { filterAccountConfigurations } from './accountingConfigurationFilters'
import { useAccountingRead } from './useAccountingRead'
import { Field, inputClass, panelClass, RawStatus, ReadState } from './AccountingReadShared'

export function AccountConfigurationsPanel({ revision }: { revision: number }) {
  const [search, setSearch] = useState('')
  const [includeInactive, setIncludeInactive] = useState(false)
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => getAccountConfigurations(includeInactive, signal), [includeInactive])
  const result = useAccountingRead(`account-configurations:${includeInactive}:${revision}:${retry}`, load)
  const items = result.data ? filterAccountConfigurations(result.data, search) : []

  return <article className={panelClass} aria-labelledby="accounting-configurations-title">
    <h2 id="accounting-configurations-title" className="font-semibold">Configuración de cuentas</h2>
    <p className="mt-1 text-sm text-muted-foreground">Consulta las cuentas de inventario y costo asignadas. El mantenimiento aún está pendiente.</p>
    <div className="mt-4 flex flex-wrap items-end gap-3">
      <div className="min-w-0 flex-1 basis-52"><Field label="Buscar configuración"><input className={inputClass} value={search} maxLength={100} onChange={(event) => setSearch(event.target.value)} placeholder="Código, descripción o cuenta" /></Field></div>
      <label className="flex min-h-11 items-center gap-2 text-sm"><input type="checkbox" checked={includeInactive} onChange={(event) => setIncludeInactive(event.target.checked)} />Incluir configuraciones inactivas</label>
    </div>
    <ReadState loading={result.loading} error={result.error} retry={() => setRetry((value) => value + 1)} />
    {result.data ? <>
      <p className="mt-4 text-xs text-muted-foreground" role="status">{items.length} de {result.data.length} configuraciones</p>
      <div className="mt-3 grid min-w-0 gap-3 lg:grid-cols-2">
        {items.map((item) => <section key={item.code} className="min-w-0 rounded-lg border border-border p-4 [overflow-wrap:anywhere]" aria-label={`Configuración ${item.code}`}>
          <div className="flex flex-wrap items-start justify-between gap-2"><h3 className="text-sm font-semibold"><span className="font-mono">{item.code}</span> · {item.description}</h3><RawStatus value={item.rawStatus} /></div>
          <dl className="mt-4 grid gap-4 sm:grid-cols-2">
            <Account label="Cuenta de inventario" code={item.inventoryAccountCode} description={item.inventoryAccountDescription} />
            <Account label="Cuenta de costo" code={item.costAccountCode} description={item.costAccountDescription} />
          </dl>
          {item.warnings.length ? <ul className="mt-4 list-disc space-y-1 rounded-lg bg-muted p-3 pl-7 text-sm" aria-label="Advertencias de configuración">{item.warnings.map((warning, index) => <li key={index}>{warning}</li>)}</ul> : null}
        </section>)}
      </div>
      {!items.length ? <p className="py-6 text-sm text-muted-foreground">No hay configuraciones para estos filtros.</p> : null}
    </> : null}
  </article>
}

function Account({ label, code, description }: { label: string; code: string; description: string | null }) {
  return <div className="min-w-0"><dt className="text-xs text-muted-foreground">{label}</dt><dd className="mt-1 text-sm"><span className="font-mono">{code || 'Sin cuenta asignada'}</span>{code ? <p className="mt-1">{description ?? 'Descripción no disponible'}</p> : null}</dd></div>
}
