/**
 * Permisos de listas de precios, ProFormas y comisiones. Ninguno tiene programa propio en dbo.invdbfprogramas:
 * listas → PRODUCTOS (1) o CAMBIO DE PRECIO (704); ProFormas → registros de facturas CxC (consulta 59, proceso 45,
 * reporte 51); comisiones → reporte de recibos de ingresos (53) o su consulta (60). Ver specs/migration/facturacion-precios-spec.md.
 */
export const facturacionRouteCodes: Record<string, number[]> = {
  "/ventas/listas-precios": [1, 704],
  "/ventas/proformas": [59, 45, 51],
  "/ventas/comisiones": [53, 60],
};
