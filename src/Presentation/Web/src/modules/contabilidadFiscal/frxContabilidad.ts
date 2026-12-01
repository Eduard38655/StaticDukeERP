/**
 * Trazabilidad FRX de Reports\Contabilidad → impresión web (ola 3). Diseños y totales verificados con dbfread:
 * - conrepactividad001/002: mismo diseño (cuenta, balance anterior, renglones fecha/registro/descripción/NCF/referencia,
 *   débito, crédito, acumulado por naturaleza); 002 solo cambia el título «Actividad de cuentas por fechas».
 * - conrepactividad003: una línea por cuenta, balance = anterior + débitos − créditos (sin naturaleza).
 * - conrepbalanza001/002 y conrepestados001: el mismo diseño de balanza (002 «horizontal» solo mueve columnas;
 *   conrepestados001 es la balanza del programa de estados). Totales = Σ IIF(tipcue=2, debmes/cremes, 0).
 * - conrepestados002: estados financieros configurables (resultado por línea, negrita).
 * - conrepcatalogo: catálogo con código sangrado por nivel, tipo C/A, control, nivel, naturaleza, grupo y NULO.
 * - conrepdiario001: diario general agrupado por entrada, totales IIf(Nulo=0, …).
 * - conrepregistros01: entrada de diario individual («Total General», «Realizado por»).
 */
export const frxContabilidad: Record<string, string> = {
  conrepactividad001: '/contabilidad/reportes/actividad/imprimir',
  conrepactividad002: '/contabilidad/reportes/actividad/imprimir',
  conrepactividad003: '/contabilidad/reportes/actividad/imprimir?summary=true',
  conrepbalanza001: '/contabilidad/reportes/balanza/imprimir',
  conrepbalanza002: '/contabilidad/reportes/balanza/imprimir',
  conrepestados001: '/contabilidad/reportes/balanza/imprimir',
  conrepestados002: '/contabilidad/reportes/estado-resultados/imprimir',
  conrepcatalogo: '/contabilidad/reportes/catalogo/imprimir',
  conrepdiario001: '/contabilidad/reportes/diario-completo/imprimir',
  conrepregistros01: '/contabilidad/reportes/entrada/imprimir',
}
