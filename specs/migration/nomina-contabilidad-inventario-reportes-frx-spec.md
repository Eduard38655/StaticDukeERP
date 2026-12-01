# Reportes FRX de Nómina, Contabilidad e Inventario (ola 3) y transferencias entre almacenes

> **Estado:** Implementado (API, web y pruebas con dobles); QA real de escritura de transferencias pendiente (arnés `qa3-transferencias`) · **Depende de:** [nomina](nomina-spec.md), [rrhh](rrhh-spec.md), [contabilidad-fiscal](contabilidad-fiscal-spec.md), [contabilidad-vehiculos](contabilidad-vehiculos-spec.md), [inventario-reportes](inventario-reportes-spec.md), [inventario-procesos](inventario-procesos-spec.md) · **Fecha:** 2026-11-05
> **Objetivo:** cerrar la brecha FRX por FRX de `C:\Sistema_SPS\Reports\Nomina` (22), `Reports\Contabilidad` (10), `Reports\Inventario` (53) y `Reports\invrepventas01.FRX` (1), y migrar el proceso real que faltaba según la [auditoría de procedimientos](procedimientos-auditoria.md): transferencias entre almacenes.

Etiquetas: **[C]** confirmado (FRX leído con `dbfread`, definición SQL o datos), **[I]** inferido, **[P]** pendiente. Estados de la tabla: **COMPLETO** (ya existía y coincide), **AJUSTADO** (existía y se completó en esta ola), **NUEVO** (creado en esta ola), **NO APLICA** (con evidencia).

## Método

- Los 86 FRX se volcaron con `dbfread` (bandas, `EXPR`, `NAME`, `OBJTYPE`, variables, grupos, totales, `printwhen`) a una copia temporal fuera del repositorio. El catálogo `dbo.invdbfreportes` da el programa y título de cada FRX.
- Se contrastaron con los endpoints y pantallas existentes. La medición previa («sin cita en el código») contaba nombres exactos: varios reportes existían citados por rango (`nomrepnomina003–008`, `nomrepprestamos001–003`, `conrepbalanza`). Ahora cada FRX se cita por nombre: `modules/nomina/nominaLogic.ts` (`formatosFrxNomina`), `modules/contabilidadFiscal/frxContabilidad.ts`, `modules/invReports/invReportCatalog.ts` y `modules/invoices/invoiceLegacyPrint.ts`.
- Cuadre contra SQL independiente (solo SELECT): `INVREPVENTAS001` 2026-07 = Σ `totfac` activas (7 109 788,40 = 7 109 788,40) e `INVREPCOMPRAS001` 2026-07 (3 848 110,37 = 3 848 110,37), fase `reportes-conduces --mes 2026-07` del arnés. Préstamos con balance: 1 préstamo / 1 empleado / 10 000,00 (`nomdbfprestamos`, `nulo = 0`), lo mismo que devuelve el resumido nuevo. Conduces: `invdbfconduces`/`invdbfdetconduces` tienen 0 filas en la base local, así que los cuatro formatos devuelven 0 filas, igual que el SELECT independiente.

## Tabla de correspondencia completa

### Nómina (`Reports\Nomina`, 22)

| FRX | Fuente SQL | Endpoint / formato web | Estado | Nota |
| --- | --- | --- | --- | --- |
| nomrepnomina001 | `nomdbfnomina`/detalle (historial) | `GET /api/payroll/reports/payroll-history` · `/nomina/imprimir/nominas` | COMPLETO | Una fila por nómina con cantidad de empleados, sueldo, extras, AFP, SFS, ISR, préstamo, otros, neto, más el pie de ingresos, deducciones y total general. |
| nomrepnomina003 | `GET /api/payroll/runs/{n}` | `/nomina/imprimir/nomina?formato=firmas` | COMPLETO | Empleado, cédula, firma y cantidad de empleados. |
| nomrepnomina004 | ídem | `?formato=sobres` | COMPLETO | Sobre: sueldo, extras, AFP, SFS, préstamo, ISR, otros, TOTAL y firma. [I] El FRX separa «Vacaciones» (`motor`) y suma `horext`, `otrded` y `seguro`; esas columnas no existen en las tablas, así que las vacaciones salen dentro de Extras. |
| NOMREPNOMINA005 | ídem | `?formato=volantes` | COMPLETO | Desglose por tipo con signo según `funtip` y TOTAL. [P] La marca «NULO» de la nómina no se muestra (las nóminas anuladas no se listan). |
| nomrepnomina006 | ídem | `?formato=monedas` | COMPLETO | Distribución de billetes de 2000 a 1 y de monedas de 0,50 a 0,01, con total pesos, total centavos y total RD$. |
| nomrepnomina007 | historial | `/nomina/imprimir/historial` | COMPLETO | Agrupa por empleado y luego por nómina, con cantidad de registros y totales por empleado. |
| nomrepnomina008 | `runs/{n}` | `?formato=pagos` | COMPLETO | «Nómina electrónica»: código, nombre, cuenta bancaria, monto, cantidad y total. |
| nomrepnomina009 | `view_nom_regalia` | `RegaliaNomina` (551) | COMPLETO | Recibo de descargo de salario de Navidad (ola 2, rrhh). |
| nomrepempleados001 | `nomdbfempleados` | `GET /api/payroll/reports/employees` · `/nomina/imprimir/empleados-listado` | COMPLETO | Código, nombre, dirección, teléfono y cantidad. |
| nomrepempleados002 | ídem | `empleados-sueldo` | COMPLETO | Columnas del FRX más «NULO» y firmas «Realizado por» / «Revisado por». |
| nomrepempleados003 | ídem | `empleados-plantilla` | COMPLETO | Ficha por empleado. La fecha 1900-01-01 se deja vacía, como hace el FRX. |
| nomrepempleados004 | ídem | `empleados-cumpleanos` | COMPLETO | Día de la semana del cumpleaños en el año en curso. |
| nomrepprestamos001 | `nomdbfprestamos` | `GET /api/payroll/loans` · `/nomina/imprimir/prestamos` | COMPLETO | Totales solo de activos. [C] Defecto del FRX: `totpre total=2` también suma los anulados. |
| nomrepprestamos002 | ídem | `?formato=empleado` | AJUSTADO | Se agrega el «Total General» de balance (resumen del FRX). [P] Teléfono y cédula del encabezado de grupo no vienen en el contrato de préstamos. |
| nomrepprestamos003 | ídem | `?formato=resumido` | AJUSTADO | Antes listaba cada préstamo; ahora sale una línea por empleado (último préstamo y Σ balance de los activos, `prestamosResumidos`). [I] El FRX solo imprime el pie del grupo `codemp`. |
| nomrepprestamo_balance_fecha001 | `pa_nom_prestamo_balance_Fecha` (lectura) | `GET /api/payroll/loans/balances` · `balances` | COMPLETO | Balance a la fecha, cantidad y total. |
| nomrepcobros001 | `nomdbfcobros` | `GET /api/payroll/loans/payments` · `cobros` | AJUSTADO | Se agrega el total de la columna Balance (`balemp total=2` del resumen). |
| nomrepestado001 | `nomdbfprestamos` + `nomdbfcobros`/detalle | `GET /api/payroll/loans/statement/{emp}` · `estado` | COMPLETO | Balance anterior, más débitos, menos créditos, con acumulado. |
| nomrepdespidos001 | `nomdbfempleados` | `SalidasNomina` (`/nomina/imprimir/rrhh-*`) | COMPLETO | Carta de renuncia (ola 2). |
| nomrepdespidos002 | ídem | ídem | COMPLETO | Carta de despido (ola 2). |
| nomrepponches001 | — | — | NO APLICA | [C] No hay tabla de marcaciones en duke, duke2 ni duke_comun (`sys.tables LIKE '%ponch%'/'%marcac%'` = 0). `availability` lo informa. |
| nomrepponches002 | — | — | NO APLICA | Mismo motivo. |

`invdbfreportes` también registra nomrepnomina002, nomrepnomina010, nomrepnomina011, nomrepregistros01 y nomrepregistrosempleados001, pero esos FRX no existen en la carpeta, así que quedan fuera del alcance de la tabla.

### Contabilidad (`Reports\Contabilidad`, 10)

| FRX | Fuente SQL | Endpoint / formato web | Estado | Nota |
| --- | --- | --- | --- | --- |
| CONREPACTIVIDAD001 | `condbfregistros`/`condbfdetregistros` + `condbfcatalogo` | `GET /api/accounting/reports/general-ledger` y `account-activity` · `/contabilidad/reportes/actividad/imprimir` | COMPLETO | Acumulado = balance anterior + Σ `iif(NatCue=1, deb−cre, cre−deb)`. Cantidad y totales por cuenta. |
| conrepactividad002 | ídem | ídem | COMPLETO | [C] Diseño idéntico al 001; solo cambia el título («Actividad de cuentas por fechas», el mismo que usa la web). |
| conrepactividad003 | ídem | `account-activity?summary=true` | COMPLETO | Una línea por cuenta; balance sin naturaleza. |
| conrepbalanza001 | ídem | `GET /api/accounting/reports/trial-balance` · `balanza/imprimir` | COMPLETO | Totales = Σ `IIF(tipcue=2, …)`, es decir, solo cuentas auxiliares. |
| conrepbalanza002 | ídem | ídem | COMPLETO | [C] Misma estructura del 001 en «formato horizontal» (solo cambian las posiciones de las columnas). |
| conrepcatalogo | `condbfcatalogo` | `GET /api/accounting/reports/catalog` · `catalogo/imprimir` | AJUSTADO | Se agregan el sangrado del código por nivel (`MTab`), la negrita de las cuentas de control y «NULO» en las anuladas. |
| conrepdiario001 | registros + detalle | `journal-pages` · `diario-completo/imprimir` | COMPLETO | Agrupa por entrada y totaliza con `IIf(Nulo=0, …)`. |
| conrepestados001 | ídem | `trial-balance` · `balanza/imprimir` | COMPLETO | [C] Es la balanza de comprobación del programa `conrepestados` (título y bandas idénticos a conrepbalanza001). |
| conrepestados002 | `condbfestados`/`detestados` (vacíos) → grupos de cuentas | `GET /api/accounting/financial-statements/*` · `estado-resultados`/`balance-general` | COMPLETO | Ola 2. El diseño configurable del legacy está vacío ([contabilidad-vehiculos](contabilidad-vehiculos-spec.md)). |
| conrepregistros01 | `GET /api/accounting/journal-entries/{n}` | `/contabilidad/reportes/entrada/imprimir?numero=` | NUEVO | «ENTRADA DE DIARIO»: número, referencia, fecha, conceptos 1-3, tipo (solo si difiere del concepto), renglones, «Total General» y «Realizado por». Se abre con el enlace del detalle de la entrada (permiso 676 Imprimir). [P] «Realizado por» muestra el código del usuario porque el contrato no trae el nombre. |

### Inventario (`Reports\Inventario`, 53) y `Reports\invrepventas01.FRX`

Las fuentes, reglas y defectos de los 45 formatos ya migrados están en [inventario-reportes](inventario-reportes-spec.md). Todos usan `GET /api/inventory/reports/<endpoint>?format=<formato>` y `/inventario/reportes?reporte=<clave>`.

| FRX | Fuente SQL | Endpoint · formato | Estado | Nota |
| --- | --- | --- | --- | --- |
| INVREPPRODUCTOS001 | `Duke_Comun..InvdbfProductos` | `products` · `list` | COMPLETO | |
| invrepproductos002 | ídem + departamentos | `products` · `byDepartment` | COMPLETO | |
| invrepproductos003 | ídem | `products` · `countSheet` | COMPLETO | |
| invrepproductos004 | ídem | `products` · `cost` | COMPLETO | Importe = existencia × `cospro`, solo activos. |
| invrepproductos005 | ídem + marcas | `products` · `byBrand` | COMPLETO | |
| invrepproductos006 | ídem + ventas | `products` · `stockVsSold` | COMPLETO | |
| invrepproductos007 | ídem | `products` · `minimum` | COMPLETO | |
| invrepproductos008 | ídem + suplidores | `products` · `bySupplier` | COMPLETO | |
| invrepproductos0010 | ídem | `products` · `belowMinimum` | COMPLETO | |
| invreplistaproductos001 | `invdbflistasproductos` (vacía) | `products` · `listPrices` | COMPLETO | Defecto del FRX: imprime `PreCon` tres veces. |
| invreplistaproductos002 | ídem | `products` · `listCost` | COMPLETO | |
| INVREPCOSTOINVENTARIOS001 | `invdbfventas` | `products` · `saleCosts` | COMPLETO | |
| invrepventas001 | `invdbfventas` | `sales` · `list` | COMPLETO | Cuadrado contra SQL en 2026-07. |
| invrepventas002 | ídem | `sales` · `ncf` | COMPLETO | |
| invrepventas003 | ídem | `sales` · `byCustomer` | COMPLETO | |
| invrepventas004 | ídem | `sales` · `bySeller` | COMPLETO | |
| invrepventas005 | ídem | `sales` · `profit` | COMPLETO | |
| invrepventas006 | ídem | `sales` · `byDay` | COMPLETO | |
| invrepventas007 | ídem + rutas | `sales` · `byRoute` | COMPLETO | |
| invrepventas008 | ídem | `sales` · `byMonth` | COMPLETO | |
| invrepventas009 | ídem + `gendbfncf`/`ncfdbfencf_tipos` | `sales` · `byNcfType` | COMPLETO | |
| invrepventas010 | ídem | `sales` · `byPaymentType` | COMPLETO | |
| invrepventas011 | ídem | `sales` · `reception` | COMPLETO | |
| invrepdetventas001 | `invdbfdetventas` | `sales-detail` · `byProduct` | COMPLETO | |
| invrepdetventas002 | ídem | `sales-detail` · `productSummary` | COMPLETO | |
| invrepdetventas003 | ídem + `invdbfdetdevventas` | `sales-detail` · `salesAndReturns` | COMPLETO | |
| invrepdetventas004 | ídem | `sales-detail` · `salesAndReturnsSummary` | COMPLETO | |
| invrepvarios001 | ídem | `sales-detail` · `zeroStock` | COMPLETO | |
| invrepvarios002 | ídem | `sales-detail` · `topQuantity` | COMPLETO | |
| invrepvarios003 | ídem | `sales-detail` · `topAmount` | COMPLETO | |
| invrepvarios004 | ídem | `sales-detail` · `topFrequency` | COMPLETO | |
| invrepvarios005 | ídem | `sales-detail` · `lastSales` | COMPLETO | |
| invrepdevventas001 | `invdbfdevventas` | `sales-returns` · `list` | COMPLETO | |
| invrepdevventas002 | ídem | `sales-returns` · `compact` | COMPLETO | |
| invrepcuadre001 | ventas, `cxcdbfingresos`, `cxpdbfegresos`, devoluciones | `daily-cash` · `daily` | COMPLETO | |
| invrepcuadre002 | ídem | `daily-cash` · `general` | COMPLETO | |
| invrepcompras001 | `invdbfcompras` | `purchases` · `list` | COMPLETO | Cuadrado contra SQL en 2026-07. |
| invrepcompras002 | ídem | `purchases` · `ncf` | COMPLETO | |
| invrepdetcompras001 | `invdbfdetcompras` | `purchase-detail` · `byProduct` | COMPLETO | Defecto del FRX: suma `totFac` en cada línea; la web usa `monimp`. |
| invrepdevcompras001 | `invdbfdevcompras` | `purchase-returns` · `list` | COMPLETO | |
| invrepordenes001 | `invdbfordenes` | `purchase-orders` · `list` | COMPLETO | |
| invrepordenes002 | ídem + detalle | `purchase-orders` · `detail` | COMPLETO | |
| invrepbalancefecha001 | `pa_inv_inventario_fecha` (lectura) | `stock-as-of` · `total` | COMPLETO | |
| invrepbalancefecha002 | ídem | `stock-as-of` · `byWarehouse` | COMPLETO | También cubre la existencia por almacén (`pa_inv_existencia_almacen` es un cascarón, ver auditoría). |
| invrepmovimientos001 | `pa_inv_movimientos_inventario` (lectura) | `movements` · `summary` | COMPLETO | |
| invrepmovimientos002 | ídem | `movements` · `detailed` | COMPLETO | |
| invrepajustes001 | `invdbfajustes` + `invdbftipos` | `adjustments` · `list` | COMPLETO | |
| invrepcotizaciones001 | `invdbfcotizaciones` | `quotes` · `list` | COMPLETO | |
| invreppedidos001 | `invdbfpedidos` | `sales-orders` · `list` | COMPLETO | |
| invrepconduces001 | `invdbfconduces` | `GET /api/inventory/reports/delivery-notes` · `list` | NUEVO | Columnas: documento, fecha, hora, referencia, cliente, entregado por, «NULO». «Cantidad de conduces» cuenta solo los activos (`IIf(Nulo=1,0,1)`). |
| invrepconduces002 | ídem + `invdbfdetconduces` | `delivery-notes` · `byProduct` | NUEVO | Agrupa por `codpro`. Por grupo: cantidad de registros y «Total entregado» (Σ `canent`). |
| invrepconduces003 | ídem | `delivery-notes` · `byCustomer` | NUEVO | Agrupa por cliente con las mismas cuentas del 002. |
| invrepconduces004 | ídem + `invdbfventas.fecfac` | `delivery-notes` · `byInvoice` | NUEVO | Agrupa por factura y luego por producto; acumulado = `canven` − Σ `canpro` (variable `acumulado`). [C] Defecto heredado: `pa_inv_conduces` no guarda `numfac`, así que la factura se toma de `refcon`. [I] Los anulados no descuentan. |
| invrepventas01 (raíz) | `invdbfventas`, `view_Inv_detalle_Ventas`, `invdbfmonedas`, `nomdbfempleados` | `GET /api/invoices/{n}/print` (+ `legacy`) · `/inventario/factura/{n}/imprimir` | AJUSTADO | Factura de media página con e-NCF. Se agregan: descripción del tipo de comprobante y prefijo «e-NCF», fecha de vencimiento (oculta en tipo 32), hora, «Vence» en crédito, «Orden No.» (`reffac`), teléfono, moneda (oculta en tipo 02) y tasa (si > 1), «CANCELADO», columnas código e ITBIS, subtotal gravado (`totgra+totgraesp`) y exento, código de seguridad y fecha de firma del e-CF, y firmas «Facturado por» / «Cliente». [I] ORIGINAL/COPIA/REIMPRESIÓN no aplica porque toda impresión web es reimpresión. |

**Conteo (86 FRX):** 74 COMPLETO · 5 AJUSTADO · 5 NUEVO · 2 NO APLICA.

| Área | FRX | COMPLETO | AJUSTADO | NUEVO | NO APLICA |
| --- | --- | --- | --- | --- | --- |
| Nómina | 22 | 17 | 3 | 0 | 2 |
| Contabilidad | 10 | 8 | 1 | 1 | 0 |
| Inventario | 53 | 49 | 0 | 4 | 0 |
| invrepventas01 (raíz) | 1 | 0 | 1 | 0 | 0 |

Los duplicados exactos de diseño (conrepactividad002, conrepbalanza002 y conrepestados001) se marcan COMPLETO porque los cubre el mismo reporte web con la evidencia indicada.

## Transferencias entre almacenes (proceso nuevo)

Programa legacy `INVPROTRANSFERENCIAS`, registrado en `invdbfreportes`, que no aparece en `invdbfprogramas`. Sus tablas `Invdbftransferencia` y `InvDbfdetTransferencia` existen vacías, y la secuencia 70 «A» existe con `ultsec` 0.

- **API** `api/inventory/transfers`: `GET` (listado paginado con búsqueda, fechas y estado), `GET {n}`, `GET {n}/print`, `GET lookups/warehouses|products|products/{id}/units`, `POST` (crear) y `POST {n}/cancel`. Registro DI en `InventoryTransfersModuleRegistration`.
- **Permisos [I]:** 9 Ajustes de inventario (proceso: crear y consultar) y 34 (consulta de ajustes: consultar, imprimir y anular), igual que los ajustes. Ningún permiso queda en −1.
- **Escritura:** `pa_Inv_transferencias` y `pa_Inv_transferencias_cancelacion` se llaman tal cual con `SqlProcedureExecutor` (transacción + `sp_getapplock` + verificación `nulo = 0/1`). El actor y la sucursal salen del contexto; la anulación usa la sucursal del documento.
- **Reglas:**
  - [C] El XML lleva `Cantra`/`Pretra` para el INSERT y `Cantidad`/`Precio` para `pa_inv_registros`, en el mismo nodo `Detalle`. Los nodos `Int` van sin decimales.
  - [I] Precio de transferencia = costo de la unidad (`cospro`) = `Moncos`; importe = R(cantidad × costo); `Monitb` = `Tasa_itbis` = 0.
  - [I] Validaciones de la API: el destino debe ser distinto del origen, sin productos repetidos, unidad activa, 1-300 renglones y cantidades con dos decimales.
  - La existencia insuficiente solo genera una advertencia en la web, porque el SP no la valida.
- **Defectos heredados [C]:**
  - El SP solo registra la **salida** del almacén de origen (`Entrada_salida = 2`). No registra la entrada en el destino ni existe SP de recepción (`Esttra`/`Usurec`/`Fecrec`). La web lo advierte antes de confirmar.
  - La secuencia 70 se genera siempre con sucursal 1.
  - La anulación devuelve la mercancía al origen como «CANC. TRANSF.», exige período contable abierto y permiso 9 de `nomdbfpermisos2` para fechas anteriores, rechaza las transferencias recibidas y anula el asiento `codtra` si existe.
- **Web:** `/inventario/transferencias` ofrece listado, detalle, alta con `ProductPicker` (lookups propios), anulación con `CancelDocumentDialog` e impresión en `/inventario/transferencias/imprimir?numero=`. Está en el menú Inventario («Transferencias entre almacenes»).

## Archivos compartidos tocados (cambios de una línea o aditivos)

- `Program.cs`: una línea de registro.
- `App.tsx`, `security/access.ts` y `MenuBar.tsx`: import + spread.
- `invReportCatalog.ts`: entrada «Conduces».
- `security/routes/inventoryReports.ts`: código 36.
- `security/routes/contabilidadFiscal.ts`: ruta de la entrada.
- `contabilidadFiscal/routes.tsx`.
- `inventoryProcesses/processApi.ts`: tipo `transfers`.
- `inventoryProcesses/ProductPicker.tsx`: prop opcional `lookups`.
- `accounting/JournalDetailDialog.tsx`: enlace de impresión.
- `accounting/AccountingPrintPage.tsx`: catálogo.
- `nomina/NominaPrintPage.tsx` y `nomina/nominaLogic.ts`.
- `Invoices/InvoiceModels.cs` e `InvoiceService.cs`: DTO `Legacy` y `ProductCode` aditivos, más una lectura adicional.
- `invoices/invoiceApi.ts`: campos opcionales.
- `Views/facturas/InvoicePrintView.tsx`.

## QA

- **Backend:** `InventoryTransfersTests` (13 casos):
  - XML con ambas familias de nodos.
  - Validaciones previas al SP.
  - Mensaje del SP conservado.
  - Anulación (estado, recibida, sucursal del documento y parámetros exactos).
  - Permisos.
  - Conduces: conteo de activos, totales por grupo y acumulado por factura.
- **Web:**
  - `inventoryTransfers.test.ts`: comando, validaciones, importes, advertencias, contrato, rutas y catálogo de conduces.
  - `frxContabilidad.test.ts`: CONREPREGISTROS01 y permiso 676.
  - `nominaFrx.test.ts`: resumido por empleado y citas.
  - `invoiceLegacyPrint.test.ts`: `printwhen` y contrato.
  - Se ajustaron `invReports.test.ts` (código 36) y `AccountingReadPage.test.tsx` (router).
- **Arnés `scratchpad\qa3-transferencias`:**
  - Lectura, ejecutadas: `baseline`, `lectura` (XML de vista previa sin ejecutar), `reportes-conduces` (con el cuadre de ventas y compras) e `inventario-restos`.
  - Escritura, **no ejecutadas**: `crear --producto 27` y `anular`. Exigen `--confirmar QA-DUKEERP-20261105`.
  - Baseline: `ultsec` 70 = 0, 0 transferencias, `invdbfregistros` 50 216 (máx. 60 183), auditoría de cancelación 63, producto 27 con 775 en el almacén 1 y nada en el 2, período contable de hoy abierto y permiso 9 del usuario 1 = 1.

## Pendientes

- **[P]** QA real de escritura de transferencias. Hay que confirmar con el negocio si el destino debe recibir la entrada (no hay SP); si así fuera, implicaría una recepción sin SP con escritura Dapper y applock.
- **[P]** «Realizado por» de CONREPREGISTROS01 con el nombre del usuario.
- **[P]** Teléfono y cédula en nomrepprestamos002.
- **[P]** Marca NULO en NOMREPNOMINA005.
- **[P]** `pa_gen_bitacora` (bitácora con 11 564 filas reales, escrita por el cliente FoxPro): falta decidir si la web debe escribirla ([auditoría](procedimientos-auditoria.md)).
- **[P]** QA visual en móvil, tableta y escritorio de las impresiones ajustadas, comparándolas con impresiones legacy.
