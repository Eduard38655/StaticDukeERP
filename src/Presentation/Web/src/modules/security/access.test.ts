import { describe, expect, it } from 'vitest'
import type { Sesion } from '@/Views/usuarios/tipos'
import { actionCodes, canVisit, hasAccess, routeAccess } from './access'

const session: Sesion = {
  employeeCode: 5, username: 'operator', displayName: 'Operator', mustChangePassword: false,
  expiresAt: '2099-01-01T00:00:00Z',
  permissions: [{ code: 1, description: 'Products', consult: true, create: false, modify: true, cancel: false, print: false },
    { code: 35, description: 'Quote consultation', consult: true, create: false, modify: false, cancel: false, print: false }],
}

describe('route authorization', () => {
  it('permite configuración18 sin conceder catálogo600 o permisos de mantenimiento', () => {
    const operator: Sesion = { ...session, permissions: [{ code: 18, description: 'Configuración', consult: true, create: false, modify: false, cancel: false, print: false }] }
    expect(canVisit(operator, '/contabilidad')).toBe(true)
    expect(hasAccess(operator, 600)).toBe(false)
    expect(hasAccess(operator, 18, 'modify')).toBe(false)
    expect(canVisit({ ...operator, permissions: [{ ...operator.permissions[0], consult: false, create: true }] }, '/contabilidad')).toBe(false)
  })
  it('separa catálogo651 y diario654 de consulta600/676 y exige imprimir en URL directa', () => {
    const operator = (code: number, print: boolean): Sesion => ({ ...session, permissions: [{ code,
      description: 'Reporte', consult: true, create: false, modify: false, cancel: false, print }] })
    for (const [path, ownCode] of [['/contabilidad/reportes/catalogo/imprimir', 651], ['/contabilidad/reportes/diario/imprimir', 654]] as const) {
      expect(routeAccess(path)).toEqual({ codes: [ownCode], capability: 'print' })
      expect(canVisit(operator(ownCode, true), path)).toBe(true)
      expect(canVisit(operator(ownCode, false), path)).toBe(false)
      expect(canVisit(operator(600, true), path)).toBe(false)
      expect(canVisit(operator(676, true), path)).toBe(false)
      expect(canVisit(operator(ownCode, true), '/contabilidad')).toBe(true)
      expect(canVisit(operator(ownCode, false), '/contabilidad')).toBe(false)
    }
    expect(canVisit(operator(654, true), '/contabilidad/reportes/catalogo/imprimir')).toBe(false)
    expect(canVisit(operator(651, true), '/contabilidad/reportes/diario/imprimir')).toBe(false)
    expect(canVisit(operator(654, true), '/contabilidad/reportes/mayor/imprimir')).toBe(false)
  })
  it.each([626, 631])('permite abrir contabilidad con permiso Crear %i', (code) => {
    const createSession: Sesion = { ...session, permissions: [{ code, description: 'Contabilidad', consult: true, create: true, modify: false, cancel: false, print: false }] }
    expect(canVisit(createSession, '/contabilidad')).toBe(true)
  })
  it.each([800, 825, 826, 827])('permite abrir NCF con permiso legacy %i y lo niega sin él', (code) => {
    const operator: Sesion = { ...session, permissions: [{ code, description: 'NCF',
      consult: true, create: false, modify: false, cancel: false, print: false }] }
    expect(canVisit(operator, '/NCF')).toBe(true)
    expect(canVisit(session, '/NCF')).toBe(false)
    expect(canVisit({ ...operator, permissions: [{ ...operator.permissions[0], consult: false }] }, '/NCF')).toBe(false)
  })
  it('permite consultar cierres guardados sin conceder operaciones o reportes', () => {
    const closesOnly: Sesion = { ...session, permissions: [{ code: 631, description: 'Cierres',
      consult: true, create: false, modify: false, cancel: false, print: false }] }
    expect(canVisit(closesOnly, '/contabilidad')).toBe(true)
    expect(hasAccess(closesOnly, 631, 'create')).toBe(false)
    expect(hasAccess(closesOnly, 654, 'print')).toBe(false)
    expect(canVisit({ ...closesOnly, permissions: [] }, '/contabilidad')).toBe(false)
  })
  it('isolates consultation permissions for each remaining process', () => {
    const processRoutes = [
      ['/inventario/ordenes-compra', 12], ['/inventario/compras', 13],
      ['/inventario/devoluciones-compra', 14], ['/inventario/inventario-inicial', 15],
      ['/inventario/cuadre-caja', 101],
    ] as const
    for (const [ownPath, ownCode] of processRoutes) {
      const operator: Sesion = { ...session, permissions: [{ code: ownCode, description: 'Consulta',
        consult: true, create: false, modify: false, cancel: false, print: false }] }
      expect(routeAccess(ownPath).codes).toContain(ownCode)
      expect(routeAccess(ownPath).capability).toBe('consult')
      for (const [path] of processRoutes) expect(canVisit(operator, path)).toBe(path === ownPath)
      expect(canVisit({ ...operator, permissions: [] }, ownPath)).toBe(false)
      expect(canVisit({ ...operator, permissions: [{ ...operator.permissions[0], consult: false, create: true }] }, ownPath)).toBe(false)
    }
  })
  it('denies anonymous, expired and mandatory-password sessions', () => {
    expect(canVisit(null, '/dashboard')).toBe(false)
    expect(canVisit({ ...session, expiresAt: '2000-01-01T00:00:00Z' }, '/inventario')).toBe(false)
    expect(canVisit({ ...session, mustChangePassword: true }, '/dashboard')).toBe(false)
  })
  it('separates consultation, creation, editing and printing', () => {
    expect(canVisit(session, '/inventario')).toBe(true)
    expect(canVisit(session, '/inventario/crear/0')).toBe(false)
    expect(canVisit(session, '/inventario/editar/10')).toBe(true)
    expect(canVisit(session, '/inventario/cotizacion')).toBe(true)
    expect(canVisit(session, '/inventario/cotizacion/E001/imprimir')).toBe(false)
    expect(hasAccess(session, 10, 'create')).toBe(false)
  })
  it('denies unmapped routes and checks aliases', () => {
    expect(canVisit(session, '/almacen')).toBe(false)
    expect(canVisit(session, '/not-a-route')).toBe(false)
    expect(routeAccess('/cliente')).toEqual(routeAccess('/clientes'))
    expect(routeAccess('/suplidores')).toEqual({ codes: [64], capability: 'consult' })
    expect(canVisit(session, '/dasboard')).toBe(true)
  })
  it('requires consultation in addition to mutation grants', () => {
    expect(hasAccess({ ...session, permissions: [{ ...session.permissions[0], consult: false, create: true }] }, 1, 'create')).toBe(false)
  })
  it('keeps general invoice creation separate from history and printing grants', () => {
    expect(routeAccess('/inventario/factura-general')).toEqual({ codes: [7], capability: 'consult' })
    expect(actionCodes('/inventario/factura-general', 'create')).toEqual([7])
    expect(actionCodes('/inventario/factura-general', 'print')).toEqual([100])
    expect(canVisit({ ...session, permissions: [] }, '/inventario/factura-general')).toBe(false)
  })
  it('allows invoice detail consultation without granting printing', () => {
    const consultOnly = { ...session, permissions: [{ code: 100, description: 'Facturas', consult: true,
      create: false, modify: false, cancel: false, print: false }] }
    expect(canVisit(consultOnly, '/inventario/facturas')).toBe(true)
    expect(canVisit(consultOnly, '/inventario/factura/A000000001')).toBe(true)
    expect(actionCodes('/inventario/factura/A000000001', 'print')).toEqual([100])
    expect(canVisit(consultOnly, '/inventario/factura/A000000001/imprimir')).toBe(false)
    expect(canVisit({ ...consultOnly, permissions: [] }, '/inventario/factura/A000000001')).toBe(false)
  })
  it('allows every active session to consult, create and modify pre-invoices', () => {
    const withoutGrants = { ...session, permissions: [] }
    const path = '/inventario/prefactura'
    expect(canVisit(withoutGrants, path)).toBe(true)
    for (const capability of ['create', 'modify'] as const) {
      expect(actionCodes(path, capability).some((code) => hasAccess(withoutGrants, code, capability))).toBe(true)
    }
    expect(canVisit(null, path)).toBe(false)
    expect(canVisit({ ...withoutGrants, expiresAt: '2000-01-01T00:00:00Z' }, path)).toBe(false)
    expect(canVisit({ ...withoutGrants, mustChangePassword: true }, path)).toBe(false)
    expect(canVisit(withoutGrants, '/inventario/factura')).toBe(false)
  })
})
