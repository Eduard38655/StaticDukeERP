import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { SearchableSelect } from '@/components/ui/SearchableSelect'
import { useAccountingRead } from '@/modules/accounting/useAccountingRead'
import { useAccess } from '@/modules/security/useAccess'
import { Field, inputClass, PageControls, panelClass, ReadState, tableClass } from '@/modules/accounting/AccountingReadShared'
import { formatAccountingDate } from '@/modules/accounting/accountingReadFormatting'
import { formatearMonto } from '@/Views/contabilidad/lib/formato'
import { getVehiculos } from '@/api/Vehiculos'
import { getCiclosCambio } from '@/api/CiclosCambio'
import { alertCriterionText, alertFilterError, dueText } from './contabilidadVehiculos'
import { getMaintenanceAlerts, getModelUsage, getVehicleHistory, type AlertFilter } from './vehicleServiceApi'

type Option = { id: number; label: string }

const km = new Intl.NumberFormat('es-DO', { maximumFractionDigits: 0 })

/** SPEC 15 · historial de servicios de un vehículo y productos usados por modelo/año (view_veh_historial_Uso). */
export function VehicleHistoryTab({ modelos }: { modelos: Option[] }) {
  const canSeeVehicles = useAccess(120)
  const [vehicleId, setVehicleId] = useState(0)
  const [vehicleOptions, setVehicleOptions] = useState<Option[]>([])
  const [usage, setUsage] = useState({ modelId: 0, year: String(new Date().getFullYear() - 8) })
  const [appliedUsage, setAppliedUsage] = useState<{ modelId: number; year: number } | null>(null)
  const [usageError, setUsageError] = useState('')
  const searchVehicles = useCallback(async (search: string) => {
    const page = await getVehiculos(search, 1, 20)
    const options = page.items.map((item) => ({ id: item.codVeh, label: `${item.plaVeh.trim()} · ${item.desMar} ${item.desMod} ${item.anoVeh}`.trim() }))
    setVehicleOptions(options)
    return options
  }, [])
  const submitUsage = (event: FormEvent) => {
    event.preventDefault()
    const year = Number(usage.year)
    if (!usage.modelId || !Number.isInteger(year) || year < 1900 || year > 2100) { setUsageError('Seleccione un modelo e indique un año válido.'); return }
    setUsageError('')
    setAppliedUsage({ modelId: usage.modelId, year })
  }
  return <div className="space-y-4">
    {canSeeVehicles ? <section className={`${panelClass} space-y-3`} aria-labelledby="vehicle-history-title">
      <h2 id="vehicle-history-title" className="font-semibold">Historial de servicios del vehículo</h2>
      <p className="text-sm text-muted-foreground">Facturas activas con la placa del vehículo, con el kilometraje y la fecha del próximo cambio registrados.</p>
      <div className="max-w-xl space-y-1.5"><span className="text-sm font-medium">Vehículo</span>
        <SearchableSelect label="Vehículo" value={vehicleId ? String(vehicleId) : ''} placeholder="Busque por placa, marca o cliente"
          options={vehicleOptions.map((item) => ({ value: String(item.id), text: item.label }))}
          searchOptions={async (search) => (await searchVehicles(search)).map((item) => ({ value: String(item.id), text: item.label }))}
          onChange={(value) => setVehicleId(Number(value) || 0)} /></div>
      {vehicleId ? <VehicleHistoryResult key={vehicleId} vehicleId={vehicleId} /> : null}
    </section> : null}
    <section className={`${panelClass} space-y-3`} aria-labelledby="model-usage-title">
      <h2 id="model-usage-title" className="font-semibold">Historial de uso por modelo y año</h2>
      <p className="text-sm text-muted-foreground">Productos facturados a vehículos del mismo modelo y año, ordenados por cantidad de usos.</p>
      <form className="grid min-w-0 gap-3 sm:grid-cols-[1fr_8rem_auto] sm:items-end" onSubmit={submitUsage}>
        <div className="space-y-1.5"><span className="text-sm font-medium">Modelo</span><SearchableSelect label="Modelo" value={usage.modelId ? String(usage.modelId) : ''} placeholder="Seleccione un modelo" options={modelos.map((item) => ({ value: String(item.id), text: item.label }))} onChange={(value) => setUsage({ ...usage, modelId: Number(value) || 0 })} /></div>
        <Field label="Año"><input className={inputClass} inputMode="numeric" maxLength={4} value={usage.year} onChange={(event) => setUsage({ ...usage, year: event.target.value })} /></Field>
        <Button type="submit" variant="outline" className="min-h-11">Consultar</Button>
      </form>
      {usageError ? <p role="alert" className="text-sm text-destructive">{usageError}</p> : null}
      {appliedUsage ? <ModelUsageResult key={`${appliedUsage.modelId}:${appliedUsage.year}`} modelId={appliedUsage.modelId} year={appliedUsage.year} /> : null}
    </section>
  </div>
}

function VehicleHistoryResult({ vehicleId }: { vehicleId: number }) {
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => getVehicleHistory(vehicleId, signal), [vehicleId])
  const history = useAccountingRead(`vehicle-history:${vehicleId}:${retry}`, load)
  const data = history.data
  return <>
    <ReadState loading={history.loading} error={history.error} retry={() => setRetry((value) => value + 1)} />
    {data ? <div className="space-y-3">
      <p className="text-sm"><span className="font-mono font-semibold">{data.plate}</span> · {data.description || 'Sin descripción'} · {data.customer || 'Sin cliente'} · {data.serviceCount} servicio(s){data.serviceCount > data.services.length ? ` (se muestran los ${data.services.length} más recientes)` : ''}</p>
      {data.services.length ? <ul className="space-y-3">{data.services.map((service) => <li key={service.invoice} className="rounded-lg border border-border p-3">
        <div className="flex flex-wrap justify-between gap-2 text-sm"><span><span className="font-mono">{service.invoice}</span> · {formatAccountingDate(service.date)}</span><span className="tabular-nums">{formatearMonto(service.total)}</span></div>
        <p className="mt-1 text-xs text-muted-foreground">Próximo cambio: {service.nextChangeMileage > 0 ? `${km.format(service.nextChangeMileage)} km` : 'sin km'} · {service.nextChangeDate ? formatAccountingDate(service.nextChangeDate) : 'sin fecha'}</p>
        {service.products.length ? <ul className="mt-2 list-disc space-y-0.5 pl-5 text-sm">{service.products.map((product, index) => <li key={`${product.productCode}:${index}`}>{product.description || `Producto ${product.productCode}`} · {product.quantity} × {formatearMonto(product.price)}</li>)}</ul> : null}
      </li>)}</ul> : <p className="text-sm text-muted-foreground">El vehículo no tiene servicios facturados.</p>}
    </div> : null}
  </>
}

function ModelUsageResult({ modelId, year }: { modelId: number; year: number }) {
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => getModelUsage(modelId, year, signal), [modelId, year])
  const usage = useAccountingRead(`model-usage:${modelId}:${year}:${retry}`, load)
  return <>
    <ReadState loading={usage.loading} error={usage.error} retry={() => setRetry((value) => value + 1)} />
    {usage.data ? usage.data.length ? <div className="max-h-96 overflow-auto" role="region" aria-label="Productos usados por modelo y año" tabIndex={0}><table className={`${tableClass} min-w-[560px]`}><thead><tr><th>Producto</th><th>Departamento</th><th className="text-right">Usos</th><th className="text-right">Existencia</th></tr></thead><tbody>
      {usage.data.map((row) => <tr key={row.productCode}><td className="whitespace-normal">{row.description || `Producto ${row.productCode}`}</td><td>{row.department || row.departmentCode}</td><td className="text-right tabular-nums">{row.uses}</td><td className="text-right tabular-nums">{row.stock}</td></tr>)}
    </tbody></table></div> : <p className="text-sm text-muted-foreground">No hay productos facturados a vehículos de ese modelo y año.</p> : null}
  </>
}

/** SPEC 15 · alertas de cambio de aceite: vencidas y próximas, con el criterio que produjo cada fecha. */
export function MaintenanceAlertsTab() {
  const [ciclos, setCiclos] = useState<Option[]>([])
  useEffect(() => {
    const controller = new AbortController()
    // Sin permiso 125 la lista queda vacía y la API usa el primer ciclo activo.
    getCiclosCambio('', 1, 100, controller.signal)
      .then((page) => setCiclos(page.items.filter((item) => item.nulo === 0).map((item) => ({ id: item.codCam, label: item.desCam }))))
      .catch(() => setCiclos([]))
    return () => controller.abort()
  }, [])
  const [form, setForm] = useState({ days: '15', overdueDays: '90', cycleId: 0, search: '' })
  const [filter, setFilter] = useState<AlertFilter>({ days: 15, overdueDays: 90, cycleId: null, search: '', page: 1 })
  const [error, setError] = useState('')
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => getMaintenanceAlerts(filter, signal), [filter])
  const alerts = useAccountingRead(`maintenance-alerts:${JSON.stringify(filter)}:${retry}`, load)
  const submit = (event: FormEvent) => {
    event.preventDefault()
    const days = Number(form.days)
    const overdueDays = Number(form.overdueDays)
    const invalid = alertFilterError(days, overdueDays, form.search)
    if (invalid) { setError(invalid); return }
    setError('')
    setFilter({ days, overdueDays, cycleId: form.cycleId || null, search: form.search, page: 1 })
  }
  const data = alerts.data
  return <section className={`${panelClass} space-y-3`} aria-labelledby="alerts-title">
    <h2 id="alerts-title" className="font-semibold">Alertas de cambio de aceite</h2>
    <p className="text-sm text-muted-foreground">La fecha sale de la última factura del vehículo; si no la tiene, del tiempo configurado en el vehículo y, por último, del ciclo de cambio elegido.</p>
    <form className="grid min-w-0 gap-3 sm:grid-cols-2 lg:grid-cols-[8rem_8rem_1fr_1fr_auto] lg:items-end" onSubmit={submit}>
      <Field label="Días de anticipación"><input className={inputClass} inputMode="numeric" maxLength={3} value={form.days} onChange={(event) => setForm({ ...form, days: event.target.value })} /></Field>
      <Field label="Días de atraso"><input className={inputClass} inputMode="numeric" maxLength={3} value={form.overdueDays} onChange={(event) => setForm({ ...form, overdueDays: event.target.value })} /></Field>
      <div className="space-y-1.5"><span className="text-sm font-medium">Ciclo de respaldo</span><SearchableSelect label="Ciclo de cambio" value={form.cycleId ? String(form.cycleId) : ''} placeholder="Primer ciclo activo" options={ciclos.map((item) => ({ value: String(item.id), text: item.label }))} onChange={(value) => setForm({ ...form, cycleId: Number(value) || 0 })} /></div>
      <Field label="Placa o cliente"><input className={inputClass} maxLength={40} value={form.search} onChange={(event) => setForm({ ...form, search: event.target.value })} /></Field>
      <Button type="submit" variant="outline" className="min-h-11">Consultar</Button>
    </form>
    {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
    <ReadState loading={alerts.loading} error={alerts.error} retry={() => setRetry((value) => value + 1)} />
    {data ? <>
      <p className="text-sm">{data.overdue} vencida(s) · {data.upcoming} próxima(s){data.cycle ? ` · Ciclo de respaldo: ${data.cycle.description}` : ''}</p>
      {data.alerts.items.length ? <div className="overflow-x-auto"><table className={`${tableClass} min-w-[860px]`}><thead><tr><th>Placa</th><th>Vehículo</th><th>Cliente</th><th>Último servicio</th><th>Próximo cambio</th><th>Estado</th><th>Criterio</th></tr></thead><tbody>
        {data.alerts.items.map((alert) => <tr key={alert.vehicleId}><td className="font-mono font-semibold">{alert.plate}</td><td>{alert.vehicle}</td><td><span>{alert.customer}</span>{alert.phone ? <span className="block text-xs text-muted-foreground">{alert.phone}</span> : null}</td>
          <td>{formatAccountingDate(alert.lastServiceDate)}<span className="block font-mono text-xs text-muted-foreground">{alert.lastInvoice}</span></td>
          <td>{formatAccountingDate(alert.dueDate)}{alert.nextChangeMileage > 0 ? <span className="block text-xs text-muted-foreground">{km.format(alert.nextChangeMileage)} km</span> : null}</td>
          <td><span className={`whitespace-nowrap rounded-md px-2 py-1 text-xs ${alert.daysRemaining < 0 ? 'bg-red-50 text-red-800' : 'bg-amber-50 text-amber-900'}`}>{dueText(alert.daysRemaining)}</span></td>
          <td className="whitespace-normal text-xs" title={alert.criterionDetail}>{alertCriterionText(alert.criterion)}</td></tr>)}
      </tbody></table></div> : <p className="text-sm text-muted-foreground">No hay vehículos con cambio vencido o próximo en la ventana elegida.</p>}
      <PageControls page={data.alerts.page} totalPages={data.alerts.totalPages} totalItems={data.alerts.totalItems} loading={alerts.loading} change={(page) => setFilter({ ...filter, page })} />
    </> : null}
  </section>
}
