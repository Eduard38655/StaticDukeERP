# Reportes de inventario, ventas y compras (menú legacy «invrep»)

> **Estado:** Implementado (backend, API, web y pruebas automáticas); QA visual con usuario real pendiente · **Depende de:** [SPEC 19](../19-autenticacion-autorizacion.md), [reportes CxC](cxc-reports-spec.md) (patrón) · **Fecha:** 2026-11-05
> **Objetivo:** migrar al web los reportes del menú legacy «Inventario → Reportes» (códigos 19-33 de `dbo.invdbfprogramas`) reutilizando sólo objetos SQL existentes, sin modificar la base de datos.

Etiquetas: **[C]** confirmado con evidencia (FRX, definición SQL o datos), **[I]** inferido, **[P]** pendiente.

## Evidencia y método

- 53 formatos `C:\Sistema_SPS\Reports\Inventario\*.FRX` leídos con `dbfread` (bandas, expresiones, variables y totales). El catálogo `dbo.invdbfreportes` relaciona cada FRX con su programa y título (p. ej. `INVREPVENTAS005` = «Reporte de Utilidad»).
- Definiciones con `OBJECT_DEFINITION` (sin ejecutar): `pa_inv_inventario_fecha`, `pa_inv_movimientos_inventario`, `pa_inv_existencia_almacen`, `pa_inv_cuadre_caja`, vistas `view_inv_*`.
- Consultas SELECT agregadas sobre `duke`/`Duke_Comun` para perfilar datos y medir tiempos (sonda local fuera del repositorio; no se ejecutó ningún procedimiento ni escritura).
- No hay capturas de las pantallas de filtros del legacy: los filtros se infieren de los FRX, de los parámetros de los procedimientos y de las columnas disponibles.

## Alcance y contratos

Ruta web: `/inventario/reportes?reporte=<clave>` (selector, filtros, vista previa, impresión carta con la orientación del FRX y CSV) y `/inventario/reportes/etiquetas`. API: `GET /api/inventory/reports/<endpoint>` con filtros por query string (`DateOnly` `yyyy-MM-dd`) y `format=<formato>`.

| Código | Reporte | Endpoint | Formatos (FRX) | Permiso |
| --- | --- | --- | --- | --- |
| 19 | Productos | `products` | `list` (PRODUCTOS001), `byDepartment` (002), `countSheet` (003), `cost` (004), `byBrand` (005), `stockVsSold` (006), `minimum` (007), `bySupplier` (008), `belowMinimum` (0010), `listPrices`/`listCost` (LISTAPRODUCTOS001/002), `saleCosts` (COSTOINVENTARIOS001) | 19 |
| 20 | Etiquetas | `labels` | Monarch / label pequeño / label grande (INVREPETIQUETAS001-003, FRX no presentes en `Reports\Inventario`) | 20 |
| 21 | Ventas | `sales` | `list` (VENTAS001), `ncf` (002), `byCustomer` (003), `bySeller` (004), `profit` (005), `byDay` (006), `byRoute` (007), `byMonth` (008), `byNcfType` (009), `byPaymentType` (010), `reception` (011) | 21 |
| 22 | Detalle de ventas | `sales-detail` | `byProduct` (DETVENTAS001), `productSummary` (002), `salesAndReturns` (003), `salesAndReturnsSummary` (004), `zeroStock`/`topQuantity`/`topAmount`/`topFrequency`/`lastSales` (VARIOS001-005) | 22 |
| 23 | Devoluciones de ventas | `sales-returns` | `list` (DEVVENTAS001), `compact` (002) | 23 |
| 24 | Cuadre diario | `daily-cash` | `daily` (CUADRE001), `general` (002) | 24 |
| 25 | Compras | `purchases` | `list` (COMPRAS001), `ncf` (002) | 25 |
| 26 | Detalle de compras | `purchase-detail` | `byProduct` (DETCOMPRAS001) | 26 |
| 27 | Devoluciones de compras | `purchase-returns` | `list` (DEVCOMPRAS001) | 27 |
| 28 | Órdenes de compras | `purchase-orders` | `list` (ORDENES001), `detail` (002) | 28 |
| 29 | Inventario a la fecha | `stock-as-of` | `total` (BALANCEFECHA001), `byWarehouse` (002) | 29 |
| 29/19 | Movimientos de productos | `movements` | `summary` (MOVIMIENTOS001), `detailed` (002) | 29 o 19 |
| 30 | Ajustes de inventario | `adjustments` | `list` (AJUSTES001) | 30 |
| 31 | Cotizaciones | `quotes` | `list` (COTIZACIONES001) | 31 |
| 33 | Pedidos | `sales-orders` | `list` (PEDIDOS001) | 33 |

Auxiliares: `catalogs` (almacenes, departamentos, marcas, suplidores, vendedores, rutas, tipos de ajuste, listas de productos), `products/search` y `customers/search` (cualquiera de los códigos anteriores).

Respuesta común (`InventoryReport`): `report`, `format`, `title`, `orientation` (portrait/landscape del FRX), `generatedAt`, `criteria`, `columns[{key,label,kind,total}]`, `groups[{title, rows, totals, activeCount, cancelledCount, summary}]`, `totals`, `summary`, `rowCount`, `activeCount`, `cancelledCount`. Cada fila lleva `cancelled`. Etiquetas devuelven `labels[{productId, description, reference, barcode, cashPrice, creditPrice, unit, copies}]` y `totalCopies`.

Errores `ProblemDetails`: `InventoryReports.InvalidFilter` (400: formato desconocido, rango inválido, falta fecha de corte/producto/lista), `InventoryReports.ReportTooLarge` (400: más de 10 000 filas o 2 000 etiquetas).

Límites: rango máximo 366 días (1 830 en ventas por mes); movimientos sin máximo porque el procedimiento calcula toda la historia; 10 000 filas por reporte; rankings con `top` de 1 a 1 000.

## Reglas

### Generales
- **[C] Permisos:** `nomdbfpermisos` tiene `perusu` en 12 de 16 usuarios para los códigos 19-33 y `perimp` en 2. La API exige **Consultar** como en CxC. Movimientos (INVREPMOVIMIENTOS) no tiene código en `invdbfprogramas`: **[I]** se acepta 29 o 19.
- **[C] Anulados:** los FRX imprimen «NULO» y totalizan con `IIf(Nulo=0, …, 0)`. Se listan pero no suman; la vista web oculta sus montos. Las ventas anuladas conservan montos (RD$1 975 138,49 desde 2025), por eso los agregados (por día, mes, NCF, tipo de cobro, rankings) sólo usan `nulo = 0`. **[I]** Los totales «gravado/exento» de VENTAS001/002 y los de VENTAS006/008 no filtran `nulo` en el FRX; se considera defecto del formato y se excluyen.
- **[C] Maestros:** productos, departamentos, marcas, unidades, almacenes, clientes y rutas se leen de `Duke_Comun.dbo.*`; suplidores (`cxpdbfsuplidor`), vendedores (`nomdbfempleados`), monedas y tipos de ajuste son locales de la empresa.
- **[C] Moneda:** `invdbfventas` sólo tiene moneda 1 (RD$). Se muestra la abreviatura de `invdbfmonedas`; no se separan totales por moneda (los FRX separan RD$/US$).

### Productos (19)
- **[C]** Existencia = `exipro` del maestro (como los FRX). `invdbfregistros` tiene acumulados no confiables (0/-1) y sólo hay un almacén con movimiento; el filtro de almacén no se ofrece en productos (**[P]** existencia por almacén).
- **[C]** Costo de inventario: importe = existencia × `cospro`; total sólo activos. Por suplidor: grupo `codsup [nomsup]` o «NO COMPRA», subtotales de existencia, costo y crédito.
- **[I]** Existencia mínima lista productos con `minpro > 0`; «por debajo» agrega `exipro < minpro`. Existencia y cantidad vendida usa ventas activas del rango y diferencia = `abs(exipro − vendido)`.
- **[C] Listas de productos:** `Duke_Comun.dbo.invdbflistasproductos`/`invdbfdetlistasproductos` están vacías. LISTAPRODUCTOS001 imprime `PreCon` en las tres columnas de precio (defecto); el web muestra contado/crédito/especial.
- **[C]** Costos por ventas (COSTOINVENTARIOS001): factura, fecha, NCF, cliente y `totcos`.

### Ventas (21)
- **[C]** Listado: gravado = `totGra + totgraesp` (001) o `totgra` (002); resumen con contado (`tipfac=0`), crédito (`tipfac=1`) y formas de pago (`totefe`, `totche`, `tottar`, `tottra`, `totvou`).
- **[C]** Utilidad: utilidad = `totfac − totcos`; % = `(totfac − totcos) / totcos × 100`; margen promedio = Σutilidad / Σcosto. **[I]** Con costo 0 el porcentaje es 0 (FoxPro dividía por cero).
- **[C]** Por cliente/vendedor/ruta: importe `subtot`, descuento, ITBIS y neto con subtotales por grupo. **[I]** VENTAS004 repite el encabezado de cliente del 003; aquí se agrupa por vendedor. Ruta = `codrut` de la factura o, si es 0, la del cliente.
- **[C]** Por tipo de NCF: prefijo de 3 caracteres de `ncffac`; descripción de `gendbfncf` (serie B) o `ncfdbfencf_tipos` (serie E); gravado = `totfac − totitb`.
- **[I]** Por tipo de cobro agrupa por mes («período» del FRX). Observación **[C]**: en 2025 Σ formas de pago de contado (RD$80 009 952,50) supera Σ`totfac` contado (RD$79 821 832,50); se muestran tal como están guardadas.
- **[I]** Recepción de facturas deja en blanco «Entregado por», «Recibido por» y fecha para firmar, como el FRX.

### Detalle de ventas (22)
- **[C]** Por producto: líneas de `invdbfdetventas` (cantidad, unidad, precio, costo `moncos`). Ventas y devoluciones: importe = cantidad × (`preven − mondes`), devoluciones con cantidad negativa desde `invdbfdetdevventas` (**[I]** el FRX no muestra la fuente de devoluciones).
- **[I]** Resumen por producto: cantidad Σ`canven`, monto Σ`canven × preven`, precio promedio = monto / cantidad. Rankings por cantidad, monto o número de facturas (`top`).
- **[I]** «Existencia en cero con ventas» incluye existencia ≤ 0 (hay existencias negativas en el maestro).
- **[I]** Últimas ventas: última venta activa de cada cliente (sin límite superior) y se listan los que compraron por última vez antes de la fecha de corte; «Desde» opcional acota la última venta. Días = corte − fecha. Clientes sin ventas no se listan.

### Cuadre diario (24)
- **[I]** Documentos del rango: ventas (`tipfac` 0/1), cobros CxC (2, `totcob`), otros ingresos (4) y cobros adelantados (5, secuencia 37 de `Invdbfsecuencias`) de `cxcdbfingresos`, recibos de egreso (8, `cxpdbfegresos`) y devoluciones (9, `invdbfdevventas`, `tipdev`).
- **[C]** Totales de CUADRE001: venta de contado = Σ(efe+che+tar+tra+ade) de tipo 0; subtotal = Σ tipo < 8 de (efe+che+tar+tra+vou+ade); dev. efectivo = Σ efectivo de tipo 9; egresos = dev. efectivo + recibos de egreso + Σ`totvou`; total = subtotal − egresos. CUADRE002: contado = Σ total tipo 0, subtotal sin transferencias, dev. efectivo = total de tipo 9 con `tipdev = 2`.
- **Defecto heredado [C]:** `MTotal_Pago_Credito` suma `totVou` sin excluir anulados; aquí se excluyen. No se filtra por sucursal ni por `faccer` (el FRX tampoco lo muestra) **[P]**.

### Compras, devoluciones y órdenes (25-28)
- **[C]** Compras: subtotal, descuento, flete, ITBIS, total; NCF: importe = `totfac − totitb`. Σ`monimp` del detalle = Σ`subtot` (RD$39 764 096,67 en 2025).
- **Defecto heredado [C]:** DETCOMPRAS001 imprime el total de la factura (`totFac` de `view_inv_detalle_compras`) en cada línea y lo suma por producto; el web usa el importe de la línea (`monimp`).
- **[C]** Órdenes detalle: líneas código, descripción, cantidad, medida, precio, % descuento, importe = `canord × preord`; pie con subtotal Σ importe y descuento/ITBIS/total de la cabecera.

### Inventario a la fecha y movimientos (29)
- **[C]** `pa_inv_inventario_fecha` es un SELECT (CTE) sin escrituras: se llama tal cual con fecha de corte, producto, departamento, marca, almacén, orden y operador de existencia (`Mayor`, `Menor`, `Mayor o Igual`, `Menor o Igual`, `Igual`, `Diferente`).
- **Defectos heredados [C]:** el procedimiento suma movimientos de **duke y duke2** (nombres de tres partes) y el costo es el **promedio simple** (`AVG`) de los precios de entrada, no ponderado. Formato 001 suma almacenes por producto (costo = importe / existencia); 002 agrupa por almacén.
- **[C]** `pa_inv_movimientos_inventario` sólo usa una tabla `#temporal`; se llama con producto obligatorio, fecha inicial, almacén y tipos de movimiento. No recibe fecha final: la API descarta las filas posteriores. También mezcla duke y duke2 (defecto heredado). El balance anterior llega como fila «Bal. Inicial» y se muestra con entradas/salidas en 0 y el acumulado anterior.

### Ajustes, cotizaciones y pedidos (30, 31, 33)
- **[C]** Ajustes: operación SUMA/RESTA según `invdbftipos.funtip`, tipo `destip`, valor `totaju`. Cotizaciones: descuento, ITBIS, neto `totcot`. Pedidos: neto `totped`, resumen contado (`tipped = 0`) y crédito (`tipped = 1`).

### Etiquetas (20)
- **[I]** Los FRX de etiquetas no están en la carpeta de reportes y `foxbarcodeqr.prg` sólo genera QR. El web dibuja Code 128 (B, o C para numéricos pares) en SVG propio, con la barra del producto o su código si no tiene. Fuente: productos filtrados (copias por producto, 1-500) o una compra (una etiqueta por unidad, `CEILING(Σcancom)`; acepta el número completo o sólo los dígitos con la letra de la secuencia 6). Precio de contado, crédito o ninguno.

## SQL usado (sólo lectura)

`Duke_Comun.dbo.InvdbfProductos`, `invdbfdepartamentos`, `invdbfmarcas`, `invdbfunidades`, `invdbfalmacenes`, `cxcdbfclientes`, `cxcdbfrutas`, `invdbflistasproductos`, `invdbfdetlistasproductos`; `dbo.invdbfventas`, `invdbfdetventas`, `invdbfdevventas`, `invdbfdetdevventas`, `invdbfcompras`, `invdbfdetcompras`, `invdbfdevcompras`, `invdbfordenes`, `invdbfdetordenes`, `invdbfajustes`, `invdbftipos`, `invdbfcotizaciones`, `invdbfpedidos`, `invdbfmonedas`, `cxpdbfsuplidor`, `nomdbfempleados`, `cxcdbfcobros`, `cxcdbfingresos`, `cxpdbfegresos`, `Invdbfsecuencias`, `gendbfncf`, `ncfdbfencf_tipos`; procedimientos `pa_inv_inventario_fecha` y `pa_inv_movimientos_inventario`. Consultas con `OPTION (RECOMPILE)` por sus filtros opcionales; rango obligatorio sobre `fecfac`/`fecdev`/… y `TOP (@Limit)`. Tiempos medidos (duke, local): ventas de un mes 0,4-2 s; agregados de un año 0,3-1,7 s; inventario/movimientos no se ejecutaron (procedimientos).

## Pantallas

`modules/invReports`: biblioteca de reportes por grupo (Inventario, Ventas, Compras) en escritorio y selector con búsqueda en móvil/tableta; formato con su FRX, filtros visibles según formato (fechas, producto/cliente con búsqueda en API, catálogos con `SearchableSelect`, estado, tipo de venta, existencia, orden, tipos de movimiento), validación antes de enviar, estados de carga/vacío/error, aviso de filtros cambiados, CSV con BOM y fórmulas neutralizadas, impresión carta con la orientación del FRX. Menú: «Reportes de inventario» y «Etiquetas de productos» en Inventario.

## QA

- Backend: `InventoryReportsTests` (16 pruebas, 49 casos): totales sin anulados, gravado 001/002, grupos y subtotales, margen, límites de rango y filas, formatos de productos, ambos cuadres, movimientos con fecha final, inventario por almacén, pie de órdenes, etiquetas, permisos por código (401/403/200 sin abrir SQL), filtros inválidos como `ProblemDetails`, contrato JSON.
- Web: `invReports.test.ts` (catálogo, filtros por formato, validación, query, formato de celdas, CSV, Code 128, etiquetas, permisos de rutas).
- Sonda SELECT contra `duke` local: todas las consultas no procedimentales devolvieron datos sin error de mapeo.
- **[P]** QA visual con usuario real en móvil/tableta/escritorio, comparación con impresiones legacy con los mismos filtros, prueba de los dos procedimientos desde la API en Development y lectura con escáner de las etiquetas impresas.

## Pendientes

- **[P]** Filtros exactos de las pantallas legacy (no hay capturas): sucursal, moneda US$, clasificación de clientes, conduces/transferencias/recepción (`INVREPCONDUCES`, `INVREPTRANSFERENCIAS`, `invreprecepcion`) quedan fuera de los códigos 19-33.
- **[P]** VENTAS012 (comisión), DETVENTAS005 (por empleado), DETCOMPRAS002, BALANCEFECHA003 y PEDIDOS002-004 figuran en `invdbfreportes` pero sus FRX no están en la carpeta.
- **[P]** Existencia por almacén en los listados de productos.
