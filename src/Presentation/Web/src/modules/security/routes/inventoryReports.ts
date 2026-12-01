/**
 * Rutas de reportes de inventario (menú legacy «invrep»). Códigos de invdbfprogramas: 19 productos, 20 etiquetas,
 * 21 ventas, 22 detalle de ventas, 23 devoluciones de ventas, 24 cuadre diario, 25 compras, 26 detalle de compras,
 * 27 devoluciones de compras, 28 órdenes de compras, 29 inventario a la fecha, 30 ajustes, 31 cotizaciones, 33 pedidos; 36 conduces (INVREPCONDUCES001-004).
 */
export const inventoryReportRoutes: Record<string, number[]> = {
  "/inventario/reportes": [19, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 33, 20, 36],
  "/inventario/reportes/etiquetas": [20],
};
