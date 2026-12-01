import { beforeEach, describe, expect, it, vi } from 'vitest'
import { renderToStaticMarkup } from 'react-dom/server'
import { MemoryRouter } from 'react-router-dom'
import type { Sesion } from '@/Views/usuarios/tipos'
import { ContabilidadPage, AccountingSectionDialog } from '@/Views/contabilidad/pages/ContabilidadPage'
import { JournalDetailDialog } from './JournalDetailDialog'
import AccountingPrintPage from './AccountingPrintPage'

const mocked = vi.hoisted(() => ({
  session: null as Sesion | null,
  read: vi.fn<(key: string) => { data: unknown; loading: boolean; error: string }>(),
}))
vi.mock('@/store/useAppStore', () => ({ useAppStore: (selector: (state: { sesion: Sesion | null }) => unknown) => selector({ sesion: mocked.session }) }))
vi.mock('./useAccountingRead', () => ({ useAccountingRead: (key: string) => mocked.read(key) }))
vi.mock('@/components/ui/SearchableSelect', () => ({ SearchableSelect: ({ label }: { label: string }) => <div role="combobox" aria-label={label} /> }))

const page = { items: [], page: 1, pageSize: 25, totalItems: 0, totalPages: 0 }
describe('secciones de consulta contable por permiso', () => {
  beforeEach(() => {
    mocked.session = { employeeCode: 1, username: 'qa', displayName: 'QA', expiresAt: '2099-01-01T00:00:00Z', mustChangePassword: false, permissions: [] }
    mocked.read.mockReset().mockImplementation((key) => ({ data: key.startsWith('catalog:') || key.startsWith('entry-types:') || key.startsWith('account-configurations:') ? [] : page, loading: false, error: '' }))
  })
  const grant = (code: number) => {
    mocked.session!.permissions = [{ code, description: 'Prueba', consult: true, create: false, modify: false, cancel: false, print: false }]
  }
  const render = () => renderToStaticMarkup(<MemoryRouter><ContabilidadPage /></MemoryRouter>)

  it.each([[18, 'account-configurations:'], [600, 'catalog:'], [601, 'entry-types:'], [631, 'closes:'], [676, 'history:']] as const)('carga sólo la sección del permiso %i', (code, prefix) => {
    grant(code)
    const html = render()
    expect(html).toContain('aria-haspopup="dialog"')
    expect(mocked.read).not.toHaveBeenCalled()
    const section = ({ 18: 'configurations', 600: 'catalog', 601: 'types', 631: 'closes', 676: 'journal' } as const)[code]
    const modal = renderToStaticMarkup(<MemoryRouter><AccountingSectionDialog section={section} close={() => {}} /></MemoryRouter>)
    expect(mocked.read.mock.calls).toHaveLength(1)
    expect(mocked.read.mock.calls[0][0]).toMatch(new RegExp(`^${prefix}`))
    expect(modal).toContain('<dialog')
    expect(modal).toContain('Cerrar pantalla')
    expect(html).not.toContain('Imprimir')
    expect(html).not.toContain('Crear asiento')
    expect(html).not.toContain('Cerrar período')
  })
  it('no monta consultas ajenas sin permisos y conserva la sección de períodos', () => {
    expect(render()).not.toContain('accounting-history-title')
    expect(mocked.read).not.toHaveBeenCalled()
    grant(602)
    expect(render()).toContain('Períodos contables')
    expect(mocked.read).not.toHaveBeenCalled()
  })
  it.each([[626, 'Crear asiento'], [631, 'Crear cierre fiscal']] as const)('muestra el acceso de creación %i sin cargar catálogos de inmediato', (code, title) => {
    grant(code)
    mocked.session!.permissions[0].create = true
    mocked.session!.permissions.push(...(code === 626 ? [600, 601] : [602]).map((permissionCode) => ({ code: permissionCode, description: 'Consulta', consult: true, create: false, modify: false, cancel: false, print: false })))
    const html = render()
    expect(html).toContain(`Abrir ${title}`)
    expect(mocked.read).not.toHaveBeenCalled()
  })
  it('no monta un modal ajeno al permiso y no consulta al mostrar los botones', () => {
    grant(18)
    const html = render()
    expect(html).toContain('Abrir Configuración de cuentas')
    expect(html).not.toContain('Abrir Catálogo de cuentas')
    expect(html).not.toContain('<dialog')
    expect(html).not.toContain('<table')
    expect(renderToStaticMarkup(<MemoryRouter><AccountingSectionDialog section="catalog" close={() => {}} /></MemoryRouter>)).toBe('')
    expect(mocked.read).not.toHaveBeenCalled()
  })
  it.each([651, 654])('presenta sólo el reporte%i cuando tiene Consultar e Imprimir', (code) => {
    grant(code)
    expect(render()).not.toContain('accounting-reports-title')
    mocked.session!.permissions[0].print = true
    const html = render()
    expect(html).toContain('Abrir Reportes contables')
    expect(html).not.toContain('accounting-reports-title')
    const modal = renderToStaticMarkup(<MemoryRouter><AccountingSectionDialog section="reports" close={() => {}} /></MemoryRouter>)
    expect(modal).toContain('accounting-reports-title')
    expect(modal).toContain(code === 651 ? 'Abrir catálogo para imprimir' : 'Abrir diario para imprimir')
    expect(modal).not.toContain(code === 651 ? 'Abrir diario para imprimir' : 'Abrir catálogo para imprimir')
    expect(mocked.read).not.toHaveBeenCalled()
  })
  it('renderiza reporte vacío y totales globales sin autoimprimir ni agregar permisos de consulta', () => {
    grant(654)
    mocked.session!.permissions[0].print = true
    mocked.read.mockReturnValue({ loading: false, error: '', data: { generatedAt: '2026-10-23T12:00:00Z', from: '2026-10-01', to: '2026-10-31', documents: [], totalDebits: 123.45, totalCredits: 123.45 } })
    const html = renderToStaticMarkup(<MemoryRouter initialEntries={['/contabilidad/reportes/diario/imprimir?from=2026-10-01&to=2026-10-31']}><AccountingPrintPage kind="journal" /></MemoryRouter>)
    expect(html).toContain('Totales generales · Entradas activas')
    expect(html).toContain('123.45')
    expect(html).toContain('No hay entradas para estos filtros.')
    expect(html).toContain('Máximo 50 entradas.')
    expect(html).not.toContain('Consultar entradas')
  })
  it('presenta advertencias y totales guardados sin ocultar líneas repetidas', () => {
    const header = { number: 'AB1', date: '2026-10-23', reference: 'Prueba', type: 'AB', concept: 'Prueba sintética', debits: 5, credits: 5, rawCancellationStatus: 0, rawPostingStatus: 9 }
    const line = { id: 1, order: 1, accountCode: '1101', accountDescription: null, debit: 2, credit: 0 }
    mocked.read.mockReturnValue({ loading: false, error: '', data: { header, concept2: null, concept3: null, ncf: '', userId: 5, createdAt: null, cancelledAt: '1900-01-01', cancelledBy: 0, cancellationReason: '', typeDescription: null, lines: [line, { ...line, id: 2, order: 2 }], detailDebits: 4, detailCredits: 0, warnings: ['Importes históricos diferentes'] } })
    const html = renderToStaticMarkup(<MemoryRouter><JournalDetailDialog number="AB1" close={() => {}} /></MemoryRouter>)
    expect(html).toContain('Importes históricos diferentes')
    expect(html).toContain('Totales de renglones')
    expect(html).toContain('Totales de cabecera')
    expect(html.match(/Descripción no disponible/g)).toHaveLength(2)
    expect(html).not.toContain('Imprimir')
  })
})
