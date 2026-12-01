import { describe, expect, it, vi } from 'vitest'
import { renderToStaticMarkup } from 'react-dom/server'
import { AccountConfigurationsPanel } from './AccountConfigurationsPanel'
import { filterAccountConfigurations } from './accountingConfigurationFilters'
import { TablaPeriodos } from '@/Views/contabilidad/components/TablaPeriodos'
import { periodoContableSchema } from '@/Views/contabilidad/api/esquemas'

const mocked = vi.hoisted(() => ({ result: { data: null as unknown, loading: false, error: '' } }))
vi.mock('./useAccountingRead', () => ({ useAccountingRead: () => mocked.result }))
const configuration = { code: 2, description: 'Almacén sintético', inventoryAccountCode: '001', inventoryAccountDescription: null, costAccountCode: '', costAccountDescription: null, rawStatus: 7, warnings: ['Cuenta ausente en catálogo'] }

describe('consulta de configuración de cuentas', () => {
  it('busca código, descripción y cuentas sin modificar los registros', () => {
    const items = [configuration]
    expect(filterAccountConfigurations(items, '  ALMACÉN ')).toEqual(items)
    expect(filterAccountConfigurations(items, '001')).toEqual(items)
    expect(filterAccountConfigurations(items, '999')).toEqual([])
    expect(items[0].inventoryAccountCode).toBe('001')
  })
  it('conserva cuentas sin maestro, advertencias y estado desconocido sin acciones mutantes', () => {
    mocked.result = { data: [configuration], loading: false, error: '' }
    const html = renderToStaticMarkup(<AccountConfigurationsPanel revision={0} />)
    for (const text of ['001', 'Descripción no disponible', 'Sin cuenta asignada', 'Cuenta ausente en catálogo', 'Estado 7']) expect(html).toContain(text)
    for (const text of ['Guardar', 'Modificar', 'Crear', 'Cancelar']) expect(html).not.toContain(text)
  })
  it.each([
    [{ data: null, loading: true, error: '' }, 'Cargando'],
    [{ data: null, loading: false, error: 'Consulta rechazada' }, 'Reintentar consulta'],
    [{ data: [], loading: false, error: '' }, 'No hay configuraciones para estos filtros.'],
  ])('muestra estados de consulta', (result, text) => {
    mocked.result = result
    expect(renderToStaticMarkup(<AccountConfigurationsPanel revision={0} />)).toContain(text)
  })
})

describe('identidad y estados de períodos heredados', () => {
  it('muestra numper como período y conserva estado desconocido', () => {
    const period = periodoContableSchema.parse({ anio: 14, mes: 9, descripcion: 'Agosto', fechaInicio: '2027-08-01', fechaFin: '2027-08-31', estado: 7 })
    const html = renderToStaticMarkup(<TablaPeriodos periodos={[period]} cargando={false} error={false} />)
    expect(html).toContain('Período</th>')
    expect(html).not.toContain('Año</th>')
    expect(html).toContain('>14</td>')
    expect(html).toContain('Estado desconocido (7)')
    expect(html).not.toContain('Cerrado')
  })
})
