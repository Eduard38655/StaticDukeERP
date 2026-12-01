import { beforeEach, describe, expect, it, vi } from 'vitest'
import { renderToStaticMarkup } from 'react-dom/server'
import { MemoryRouter } from 'react-router-dom'
import type { Sesion } from '@/Views/usuarios/tipos'
import MenuBar from './MenuBar'

const mocked = vi.hoisted(() => ({ session: null as Sesion | null }))
vi.mock('@/store/useAppStore', () => ({ useAppStore: (selector: (state: { sesion: Sesion | null }) => unknown) => selector({ sesion: mocked.session }) }))

describe('acceso de contabilidad en navegación', () => {
  beforeEach(() => {
    mocked.session = { employeeCode: 1, username: 'qa', displayName: 'QA', mustChangePassword: false,
      expiresAt: '2099-01-01T00:00:00Z', permissions: [] }
  })
  const render = () => renderToStaticMarkup(<MemoryRouter><MenuBar /></MemoryRouter>)

  it.each([18, 600, 601, 602, 631, 676])('muestra Contabilidad con consultar %i sin exponer otros módulos', (code) => {
    mocked.session!.permissions = [{ code, description: 'Contabilidad', consult: true, create: false, modify: false, cancel: false, print: false }]
    const html = render()
    expect(html).toContain('href="/contabilidad"')
    expect(html).not.toContain('href="/clientes"')
    expect(html).not.toContain('href="/bancos"')
  })
  it('oculta Contabilidad sin consultar aunque exista crear', () => {
    mocked.session!.permissions = [{ code: 600, description: 'Contabilidad', consult: false, create: true, modify: false, cancel: false, print: false }]
    expect(render()).not.toContain('href="/contabilidad"')
  })
  it.each([651, 654])('permite entrada a sólo reportes%i únicamente con Imprimir', (code) => {
    mocked.session!.permissions = [{ code, description: 'Reporte contable', consult: true, create: false, modify: false, cancel: false, print: false }]
    expect(render()).not.toContain('href="/contabilidad"')
    mocked.session!.permissions[0].print = true
    expect(render()).toContain('href="/contabilidad"')
  })

  const allowBusinessMenus = () => {
    mocked.session!.permissions = [39, 7, 100, 10, 11, 402, 600, 64, 17].map((code) => ({
      code, description: 'Acceso permitido', consult: true, create: true, modify: true, cancel: true, print: true,
    }))
  }

  it.each(['CW7', 'cw7', 'Cw7', '  cw7  '])('muestra solo Prefactura en ambos modos del menú para %s', (username) => {
    allowBusinessMenus()
    mocked.session!.username = username

    const html = render()
    const navigationModes = Array.from(html.matchAll(/<nav\b[^>]*>([\s\S]*?)<\/nav>/g), (match) => match[1])
    expect(navigationModes).toHaveLength(2)
    for (const navigation of navigationModes) {
      const routes = Array.from(navigation.matchAll(/href="([^"]+)"/g), (match) => match[1])
      expect(routes).toEqual(['/inventario/prefactura'])
    }
  })

  it.each(['CW70', 'operator'])('conserva los menús permitidos para %s aunque su nombre visible sea CW7', (username) => {
    allowBusinessMenus()
    mocked.session!.username = username
    mocked.session!.displayName = 'CW7'

    const html = render()
    expect(html).toContain('href="/dashboard"')
    expect(html).toContain('href="/inventario/prefactura"')
    expect(html).toContain('href="/clientes"')
    expect(html).toContain('href="/bancos"')
    expect(html).toContain('href="/contabilidad"')
  })

  it.each(['absent', 'expired', 'password-change'])('no omite la validación de sesión para CW7: %s', (state) => {
    mocked.session!.username = 'CW7'
    if (state === 'absent') mocked.session = null
    else if (state === 'expired') mocked.session!.expiresAt = '2000-01-01T00:00:00Z'
    else mocked.session!.mustChangePassword = true

    expect(render()).not.toContain('href=')
  })

  it('recalcula el menú al cambiar entre CW7 y otra sesión', () => {
    allowBusinessMenus()
    const originalMenu = render()
    mocked.session!.username = 'CW7'
    expect(render()).not.toContain('href="/clientes"')
    mocked.session!.username = 'qa'
    expect(render()).toBe(originalMenu)
  })
})
