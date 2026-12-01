# QA real — reportes de inventario, ventas y compras (5 de noviembre de 2026)

> **Alcance:** los 15 endpoints de [inventario-reportes-spec.md](../inventario-reportes-spec.md) ejecutados contra la base local (`Server=.`, `duke` con maestros en `Duke_Comun`) a través de `InventoryReportService` + `InventoryReportQueries` + `SqlConnectionFactory` reales, desde una consola temporal fuera del repositorio. La cadena de conexión se armó en memoria y no se imprimió ni guardó.
> **Escrituras:** ninguna. Todos los reportes son de lectura; se ejecutaron los procedimientos de solo lectura `pa_inv_inventario_fecha` y `pa_inv_movimientos_inventario`. No quedaron documentos de prueba.

## Resultado

- **Todas las variantes ejecutadas sin errores de SQL ni de mapeo:** 12 formatos de productos, etiquetas (por departamento y por compra), 11 de ventas, 9 de detalle de ventas, 2 de devoluciones de ventas, 2 de cuadre, 2 de compras, detalle de compras, devoluciones de compras, 2 de órdenes, 3 de inventario a la fecha, 2 de movimientos, ajustes, cotizaciones y pedidos.
- **27 cuadres contra SELECT agregados independientes: 27 OK, 0 diferencias.**
- Validaciones de borde: ventas de todo 2025 (31 448 facturas) devuelve `InventoryReports.ReportTooLarge`; movimientos sin producto devuelve `InventoryReports.InvalidFilter` sin abrir SQL.
- No se encontraron errores en el código; no hizo falta corregir nada.

## Cuadres (reporte = SELECT independiente)

| Verificación | Valor |
| --- | --- |
| Costo de inventario = Σ `exipro × cospro` de productos activos | 8 949 912,68 |
| Costos por ventas sep-2025 = Σ `totcos` de ventas activas | 4 042 666,75 |
| Etiquetas de la compra G000010560 = Σ `CEILING(cancom)` por producto | 30 |
| Ventas sep-2025: total / facturas activas / crédito | 6 851 481,61 / 2 366 / 747 980,45 |
| Ventas 2025 por día = por mes = Σ `totfac` activas | 89 039 872,76 |
| Ventas 2025 por tipo de NCF: cantidad de facturas | 31 448 |
| Ventas 2025 por tipo de cobro: tarjeta = Σ `tottar` | 46 173 753,90 |
| Resumen por productos 2025: cantidad = Σ `canven` activo | 186 110,67 |
| Ventas por producto sep-2025: líneas activas | 8 481 |
| Devoluciones de ventas 2025 = Σ `totdev` activas | 51 356,13 |
| Cuadre 15-09-2025: efectivo = Σ `totefe` de ventas + cobros + ingresos | 79 050,18 |
| Cuadre 15-09-2025: venta a crédito | 33 419,69 |
| Compras 2025 = Σ `totfac` activas | 46 921 367,91 |
| Detalle de compras 2025: cantidad = Σ `cancom` | 143 183 |
| Devoluciones de compras 2022 | 98 677,13 |
| Orden F000000001: total del pie = `totord` | 900,00 |
| Producto 1234: inventario a la fecha = existencia final del kárdex | 7 |
| Kárdex 1234: anterior + entradas − salidas = final | 7 |
| Kárdex 1234: salidas por venta 2026 = Σ `canven` en duke + duke2 | 2 |
| Ajustes 2025 / cotizaciones 2025 / pedidos 2020 activos | 7 557 998,90 / 1 269 471,86 / 47 000,00 |

## Tiempos (base local)

| Reporte | Tiempo |
| --- | --- |
| Listados de productos (3 398 activos) | 0,1-0,9 s; existencia vs. vendido 4,6 s |
| Ventas de un mes (2 402 facturas, cualquier formato) | 0,07-0,4 s |
| Agregados de ventas de un año | 0,2-0,3 s |
| Detalle de ventas de un mes / resumen anual | 0,4-0,9 s / 2,6 s |
| Rankings y últimas ventas | 1,0-1,7 s |
| Cuadre de un día | 0,13-0,16 s |
| Compras, devoluciones, órdenes, ajustes, cotizaciones, pedidos | < 0,35 s |
| `pa_inv_inventario_fecha` (3 568 filas) | 2,6-3,7 s; un producto 1,0 s |
| `pa_inv_movimientos_inventario` (un producto) | 4,9-5,5 s |

Los procedimientos recorren toda la historia de duke y duke2; están dentro del timeout de 240 s configurado.

## Observaciones de datos y defectos heredados

- **Existencia del maestro desactualizada [C]:** el producto 1234 tiene `exipro = -2`, mientras que el inventario a la fecha y el kárdex calculan 7. Los listados de productos usan `exipro`, igual que los FRX legacy, así que pueden diferir del inventario a la fecha. Queda documentado, no corregido.
- **[C]** `pa_inv_inventario_fecha` devuelve 3 568 filas, más que los 3 398 productos activos: incluye productos nulos con movimientos y suma duke + duke2 (defecto heredado ya documentado).
- Las listas de productos (`invdbflistasproductos`) siguen vacías: el formato devuelve 0 filas sin error.

## Pendiente

- QA visual en navegador (móvil, tableta y escritorio) con un usuario real.
- Comparación contra impresiones del legacy con los mismos filtros.
- Lectura con escáner de las etiquetas impresas.
