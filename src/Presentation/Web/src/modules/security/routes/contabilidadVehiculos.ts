/**
 * Grupo «Contabilidad pendiente y vehículos» (ola 2). Estados financieros: sin programa propio en invdbfprogramas,
 * se imprimen con los permisos de los reportes contables 652/653/655 (cualquiera basta).
 */
export const contabilidadVehiculosPrintRoutes: Record<string, number[]> = {
  '/contabilidad/reportes/estado-resultados/imprimir': [652, 653, 655],
  '/contabilidad/reportes/balance-general/imprimir': [652, 653, 655],
}
