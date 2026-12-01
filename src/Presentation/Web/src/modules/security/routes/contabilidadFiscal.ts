/** Rutas de consulta del grupo Contabilidad y Fiscal (NCF/DGII): basta con consultar cualquiera de los códigos. */
export const contabilidadFiscalRoutes: Record<string, number[]> = {
  '/NCF': [800, 825, 826, 827, 850, 851, 852, 853, 875, 876, 877],
}

/** Rutas de impresión del grupo: código legacy con capacidad Imprimir. */
export const contabilidadFiscalPrintRoutes: Record<string, number> = {
  '/contabilidad/reportes/balanza/imprimir': 652,
  '/contabilidad/reportes/mayor/imprimir': 653,
  '/contabilidad/reportes/actividad/imprimir': 655,
  '/contabilidad/reportes/diario-completo/imprimir': 654,
  // CONREPREGISTROS01 (entrada de diario individual): consulta 676 con Imprimir, como la consulta de entradas.
  '/contabilidad/reportes/entrada/imprimir': 676,
  '/NCF/reportes/606/imprimir': 850,
  '/NCF/reportes/607/imprimir': 852,
  '/NCF/reportes/608/imprimir': 853,
  '/NCF/reportes/notas-credito/imprimir': 851,
}

/** Códigos que habilitan la pantalla /contabilidad además de los históricos (procesos y reportes nuevos). */
export const contabilidadExtraCodes = { consult: [629, 630, 632, 633], create: [600, 601, 602, 629, 632], print: [652, 653, 655] }
