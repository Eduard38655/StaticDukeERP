/** Permisos legacy (dbo.invdbfprogramas) de las pantallas de procesos de inventario/ventas/compras. */
export const inventoryProcessRouteCodes: Record<string, number[]> = {
  "/inventario/ordenes-compra": [12, 102],
  "/inventario/compras": [13, 37],
  "/inventario/devoluciones-compra": [14, 38],
  "/inventario/ordenes-compra/editor": [12],
  "/inventario/compras/editor": [13],
  "/inventario/devoluciones-compra/editor": [14],
  "/inventario/documento-compra/imprimir": [12, 13, 14, 102, 37, 38],
  "/inventario/inventario-inicial/editor": [15],
  "/inventario/cuadre-caja/nuevo": [101],
  "/inventario/cierre-facturacion": [105],
  "/inventario/conduces": [36],
  "/inventario/conduces/imprimir": [36],
  "/inventario/estadisticas": [111],
};
