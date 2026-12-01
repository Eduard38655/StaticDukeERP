# Cuentas por cobrar — cobertura de los 80 FRX de `Reports\PorCobrar` (tercera ola)

> **Estado:** Implementado · **Depende de:** [cxc-reports-spec](cxc-reports-spec.md), [cxc-procesos-spec](cxc-procesos-spec.md), [facturacion-precios-spec](facturacion-precios-spec.md) · **Fecha:** 2026-11-05
> **Objetivo:** cerrar, FRX por FRX, la brecha entre los 80 formatos FoxPro de `C:\Sistema_SPS\Reports\PorCobrar` y los reportes web, sin modificar la base de datos.

Etiquetas: **[C]** confirmado con evidencia, **[I]** inferido, **[P]** pendiente.

## Método

- Los 80 FRX/FRT se copiaron a una carpeta temporal como DBF/FPT y se leyeron con `dbfread` (OBJTYPE 1 entorno, 5/8 etiquetas y campos ordenados por posición, 9 bandas con expresión de grupo, 18 variables con `TOTALTYPE`/`RESETTOTAL`). El volcado completo quedó fuera del repo.
- SQL de solo lectura contra `duke`, `duke2` y `duke_comun` (`INFORMATION_SCHEMA`, `OBJECT_DEFINITION` de `pro_cxc_balance_Fecha` y búsquedas en `sys.sql_modules`). Ningún INSERT/UPDATE/DELETE/EXEC de escritura ni DDL.
- Cuadre con un arnés de consola de solo lectura (fuera del repo) que usa las capas Application/Infrastructure del worktree contra la base local, comparado con SQL independiente (ver «Validación»).

## Arquitectura

- **API nueva** (`CxcFrxReportsController`, misma ruta base `api/cxc/reports`, registrada con `AddCxcFrxReportsModule()`): `company`, `collection-details`, `customer-history`, `balance-movements`, `balance-profiles`, `customer-cards`, `summary`. Application: `Modules/Cxc/CxcFrxReports.cs` (`ICxcFrxQueries`, `CxcFrxReportService`); Infrastructure: `Modules/Cxc/CxcFrxQueries.cs` (Dapper, maestros calificados `Duke_Comun.dbo.`).
- **API ajustada** sin romper contratos (parámetros opcionales al final de los records): balance devuelve `sellerId`/`routeId` (`rut.codven`, `rut.codrut` del procedimiento); registros devuelven `dueDate` (`fecven`); cobros devuelven `paymentNote` (`notPag`) y `charge` (`totcar`).
- **Web** (`modules/cxcReports`): los formatos se calculan en el cliente con funciones puras (`cxcFrxFormats.ts`, probadas con Vitest) y se dibujan con una tabla genérica, cartas, plantillas o etiquetas (`CxcFrxViews.tsx`); `cxcFrxRun.ts` decide endpoint y formato y cita el FRX. Cada resultado muestra «Formato legacy: …», se imprime con el navegador y exporta CSV con BOM. Las opciones de presentación (`format`, `layout`, `buckets`, `lateDays`, `copies`) no viajan a la API.
- **Menú:** todo es alcanzable desde `/cuentas-x-cobrar/reportes` («Reportes CxC»): cuatro reportes nuevos en el índice (Cobros detallados, Historial del cliente, Estado de cuentas por cobrar, Etiquetas de clientes) y selectores de formato en Balance a una fecha, Cobros de facturas, Registros de facturas y Clientes. Las impresiones de documentos siguen en `/cuentas-x-cobrar/:slug/:number/imprimir` y las comisiones en `/ventas/comisiones`.

## Tabla de correspondencia

Fuente SQL: `SP` = `dbo.pro_cxc_balance_Fecha`; endpoints relativos a `GET /api/cxc/reports/`. «Balance · X» = reporte Balance a una fecha con el formato X.

| FRX | Fuente SQL | Endpoint / formato web | Estado | Nota |
| --- | --- | --- | --- | --- |
| cxcbalancefecha002 | SP | `balance` · Antigüedad por cliente, tramos 30·60·90 | NUEVO | Versión antigua de 4 tramos. |
| cxcbalancefecha006 | SP | `balance` · Antigüedad por vendedor, tramos 30·60·90 | NUEVO | Vendedor de la ruta, como el SP. |
| cxcbalancefecha007 | SP | `balance` · Antigüedad resumida por vendedor, 30·60·90 | NUEVO | |
| cxcbalancefecha008 | SP | `balance` · Antigüedad por ruta | NUEVO | Tramos 30·60·90 por omisión. |
| cxcbalancefecha009 | SP | `balance` · Antigüedad resumida por ruta | NUEVO | |
| cxcentradafactura | `cxcdbfregistros` + detalle | `/cuentas-x-cobrar/registros-facturas/:n/imprimir` | COMPLETO | Impresión del registro; las 9 líneas fijas `Detalle1..9` del formato antiguo se muestran como las líneas reales del documento. |
| cxcrepantigueda001 | SP | `balance` · Antigüedad por cliente, tramos 15·30·45·60·90 | NUEVO | El cursor traía `bal15…balMas90` precalculados; se calculan desde los días del SP. |
| CXCREPBALANCEFECHA001 | SP | `balance` · Detalle | AJUSTADO | Se agrega la antigüedad de cada cliente (tramos elegibles). «Cargo» = 0 [C]: ver reglas. |
| cxcrepbalancefecha002 | SP | `balance` · Antigüedad por cliente (30·45·60·90·120) | COMPLETO | |
| cxcrepbalancefecha003 | SP | `balance` · Resumido por cliente | COMPLETO | Muestra cantidad de documentos en lugar del número de factura (diferencia de fase 1). |
| cxcrepbalancefecha004 | SP | `balance` · Balance por cliente (carta) + `company` | NUEVO | Valor, Cargo, Balance y Acumulado; vencido/no vencido; firmas. |
| cxcrepbalancefecha005 | SP | `balance` · Balance y último pago | NUEVO | Último pago `numpag/fecpag/monpag` del maestro, vía SP. |
| cxcrepbalancefecha006 | SP | `balance` · Antigüedad por vendedor (30·45·60·90·120) | NUEVO | Subtotales y porcentajes por vendedor. |
| cxcrepbalancefecha007 | SP | `balance` · Antigüedad resumida por vendedor | NUEVO | |
| cxcrepbalancefecha008 | SP | `balance` · Antigüedad por ruta | NUEVO | |
| cxcrepbalancefecha009 | SP | `balance` · Antigüedad resumida por ruta | NUEVO | |
| cxcrepbalancefecha010 | SP + `Duke_Comun.dbo.cxcdbfclientes.refcli` | `balance-profiles` · Facturas por vencimiento | NUEVO | Rango de vencimiento = filtros «Vencimiento desde/hasta»; Monto = `totreg`. |
| cxcrepbalancefecha013 | SP + `cxcdbfdetcobros`, `cxcdbfdetdebcre`, `cxcdbfcobrosadelantos` | `balance-movements` · Pendientes con sus movimientos | NUEVO | Total del documento + movimientos = balance (cuadre 406/406). |
| cxcrepbalancefecha014 | igual que 013 | `balance-movements` · por vendedor | NUEVO | |
| cxcrepbalancefecha015 | SP + perfil (`limcre`, `candia`) | `balance-profiles` · Límite y monto en atraso | NUEVO | Estado L/C pendiente [P]. |
| cxcrepcarta001 | SP + `invdbfempresas` | `balance` · Carta de cobro + `company` | NUEVO | Textos del FRX; fecha larga sin la ciudad fija «Santiago». |
| cxcrepchequesfuturos002 | `cxcdbfchequesfuturos` | `future-checks` | COMPLETO | |
| CXCREPCLIENTES001 | `Duke_Comun.dbo.cxcdbfclientes` | `customer-directory` · Listado | COMPLETO | |
| cxcrepclientes002 | ídem + ciudades | `customer-directory` · Agrupar por ciudad | COMPLETO | |
| cxcrepclientes003 | ídem + tipos | `customer-directory` · Agrupar por tipo | COMPLETO | |
| CXCREPCLIENTES004 | ídem + perfil | `customer-cards` · Plantilla | NUEVO | Catálogos reales en lugar de los `iif` fijos del FRX. |
| cxcrepclientes005 | ídem + Σ `balreg` | `customer-cards` · Clientes con balance | NUEVO | Balance de la empresa, no `balcli` compartido. |
| cxcrepclientes006 | — | — | NO APLICA | `CodGru`/`DesGru` no existen en duke, duke2 ni duke_comun [C]. |
| cxcrepclientes007 | ídem + vendedor | `customer-directory` · Agrupar por vendedor | COMPLETO | |
| cxcrepclientes008 | ídem + perfil + `ncfdbfencf_tipos` | `customer-cards` · Plantilla | NUEVO | Fax, representante, NCF con descripción, balance de la empresa. |
| cxcrepclientes009 | ídem + `invdbfventas` | `customer-directory` · Sin movimiento por vendedor | AJUSTADO | Agrupa por vendedor, días transcurridos y activos por grupo. |
| cxcrepclientes010 | — | `customer-directory` · Agrupar por nivel de precio (lo más cercano) | NO APLICA | `codlis`/`DESREG` no existen; `tippre` = 0/NULL en los 49 759 clientes [C]. |
| CXCREPCOBROADELANTADO01 | `cxcdbfingresos` | `/cuentas-x-cobrar/cobros-adelantado/:n/imprimir` | COMPLETO | |
| CXCREPCOBROADELANTADO02 | ídem + `cxcdbfcobrosadelantos` | misma impresión (líneas de aplicación) | COMPLETO | El balance negativo acumulado del FRX se reemplaza por Monto/Balance del documento. |
| cxcrepcobroadelantado001 | `cxcdbfingresos` (sec. 37) | `advances` | COMPLETO | |
| CXCREPCOBROS001 | `cxcdbfcobros` | `collections` · Listado | COMPLETO | «Días» sigue [P]; el formato 010 muestra los días por factura. |
| CXCREPCOBROS01 | `cxcdbfcobros` + detalle | `/cuentas-x-cobrar/recibos-ingresos/:n/imprimir` | COMPLETO | |
| cxcrepcobros002 | `cxcdbfcobros` | `collections` · Cobros por vendedor | NUEVO | SubTotal = neto + desc. − cargo, como el FRX. |
| cxcrepcobros003 | `cxcdbfdetcobros.moncom` | `collection-details` · Comisión guardada; `/ventas/comisiones` | NUEVO | El FRX fija 3 % / 3,5 % por empresa (`_CodEmp`); la tasa la indica el usuario en Comisiones. |
| cxcrepcobros004 | `cxcdbfcobros.notPag` | `collections` · Cobros por tipo de pago | NUEVO | |
| cxcrepcobros010 | `cxcdbfcobros` + `cxcdbfdetcobros` | `collection-details` · Detallados por recibo | NUEVO | Importe = monto − desc. + cargo. |
| CXCREPCOBROS011 | ídem | `collection-details` · Por antigüedad | NUEVO | Tramos 30·45·60·90·120 sobre días factura→cobro. |
| cxcrepcobros012 | ídem | `collection-details` · Comisión guardada | NUEVO | `moncom` = 0 en las 36 108 líneas [C]. |
| cxcrepcobros013 | ídem | `collection-details` · Por período | NUEVO | Período = mes del cobro [I]. |
| cxcrepcobros014 | ídem | `collection-details` · Por vendedor y días | NUEVO | Tramos 1-8, 9-15, 16-30, 31-60, 61-90, >90 con %. |
| CXCREPCOBROSADELANTADO001 | `cxcdbfingresos` | `advances` | COMPLETO | Variante de texto del 001. |
| CXCREPCOBROSDEPOSITOS001 | `cxcdbfdepositos_cobros` | `deposits` | COMPLETO | Tabla vacía en duke/duke2. |
| CXCREPCOMISIONES001 | `cxcdbfdetcobros` | `GET /api/commissions` · `/ventas/comisiones` | COMPLETO | Ola 2. |
| cxcrepcomisiones002 | — | — | NO APLICA | Metas `metven`/`dialab` no existen en ninguna base [C]. |
| cxcrepcomisiones003 | — | — | NO APLICA | `metcob`/metas trimestrales no existen [C]. |
| cxcrepcomisiones004 | `cxcdbfdetcobros` + cheques devueltos | `/ventas/comisiones` (resumen por vendedor) | COMPLETO | Incentivo y «% logrado» dependen de metas inexistentes. |
| cxcrepcomisiones005 | ídem | `/ventas/comisiones` base sin ITBIS | COMPLETO | |
| cxcrepcxc004 | SP | `balance` · Balance por cliente (carta) | NUEVO | Mismo formato que BALANCEFECHA004 con Acumulado. |
| CXCREPCXC006 | SP | `balance` · Antigüedad por vendedor, 30·60·90 | NUEVO | |
| cxcrepcxc0066 | SP | `balance` · Antigüedad por vendedor, 30·60·90 | NUEVO | El FRX deja fuera del primer tramo los documentos de 0 días; no se replica. |
| CXCREPCXC007 | SP | `balance` · Antigüedad resumida por vendedor, 30·60·90 | NUEVO | |
| CXCREPCXC008 | SP | `balance` · Antigüedad por ruta | NUEVO | |
| CXCREPCXC009 | SP | `balance` · Antigüedad resumida por ruta | NUEVO | |
| CXCREPCXC010 | SP | `balance` · Factura más antigua y último pago | NUEVO | |
| cxcrepcxcdetalle | SP (dos fechas) + flujos | `summary` · Estado de cuentas por cobrar | NUEVO | Contenido de «descripción/total» inferido [I]; cuadre exacto [C]. |
| CXCREPDEBCRE001 | `cxcdbfdebcre` | `notes` | COMPLETO | |
| CXCREPDEJADOS001 | `cxcdbfregistros.dejado` | — | NO APLICA | `dejado` = 0/NULL en 36 402 registros de duke y 1 885 de duke2; predicado no demostrado [C]. |
| cxcrepetiquetas001 | `Duke_Comun.dbo.cxcdbfclientes` + empresa | `customer-directory` + `company` · Etiquetas de clientes | NUEVO | Code 128 en SVG en lugar de comandos EPL de la Zebra. |
| CXCREPFACTURAS01 | `cxcdbfregistros` | `/cuentas-x-cobrar/registros-facturas/:n/imprimir` | COMPLETO | Formato de factura de servicio de otra impresora. |
| cxcrephistorialcliente001 | movimientos CxC | `movements` | COMPLETO | |
| cxcrephistorialcliente002 | SP + perfil (ciudad) | `balance-profiles` · Relación de facturas depositadas | NUEVO | Documento = NCF/número o referencia si no hay NCF, como el FRX. |
| cxcrephistorialcliente003 | `invdbfventas` + `invdbfsucursal` | `customer-history` · Ventas | NUEVO | |
| cxcrephistorialcliente004 | `cxcdbfdebcre` | `customer-history` · Notas | NUEVO | Débito y crédito juntos. |
| cxcrephistorialcliente005 | SP | `balance` · Detalle con tramos 15·30·45·60·90 | AJUSTADO | Mismo ajuste que BALANCEFECHA001. |
| cxcrephistorialcliente006 | `invdbfpedidos` | `customer-history` · Pedidos | NUEVO | «Factura» = `estped`. |
| cxcrephistorialcliente010 | igual que 002 | `balance-profiles` · Relación de facturas depositadas | NUEVO | Duplicado del 002 salvo la impresora. |
| cxcrepingresos001 | `cxcdbfingresos` | `other-income` | COMPLETO | |
| cxcrepingresos002 | ídem + tipos | `other-income` · Por tipo | COMPLETO | |
| cxcrepmovimientos | movimientos CxC | `movements` | COMPLETO | Variante de texto: Documento, Fecha, Tipo, Débito, Crédito, Pendiente, Balanceo. |
| cxcrepnotas002 | `Duke_Comun.dbo.cxcdbfnotas` | `payment-agreements` · ordenado por fecha | AJUSTADO | Encabezado por fecha con cantidad y total. |
| cxcrepnotas003 | ídem | `payment-agreements` · ordenado por cliente | AJUSTADO | Encabezado por cliente con cantidad y total. |
| CXCREPREGISTROS001 | `cxcdbfregistros` | `invoice-records` · Listado | COMPLETO | |
| cxcrepregistros002 | ídem | `invoice-records` · Registros por cliente | NUEVO | Días = fecha de generación − fecha del registro [I]. |
| cxcrepregistros003 | ídem (`fecven`) | `invoice-records` · Detalle con vencimiento y vendedor | NUEVO | La API añadió `dueDate`. |
| cxcrepregistrosfacturas012 | `cxcdbfregistros` + detalle | `/cuentas-x-cobrar/registros-facturas/:n/imprimir` | COMPLETO | |

**Conteo:** 80 FRX = 26 COMPLETO + 5 AJUSTADO + 44 NUEVO + 5 NO APLICA.

## Reglas

- **[C] Tramos.** FRX de 30·45·60·90·120 (001/002/006/007 nuevos, COBROS011), 30·60·90 (familia `cxcbalancefecha*`, `CXCREPCXC*`, 008/009) y 15·30·45·60·90 (ANTIGUEDA001, HISTORIALCLIENTE005, variables de CXC010). Días = `DATEDIFF(day, fecreg, @AlaFecha)` del SP; negativos caen en el primer tramo.
- **[C] Defecto heredado no replicado:** varias variables FRX solapan tramos (`Dias>=30 and Dias<=60` junto a `dias<=30`; `Dias>=60` junto a `Dias<=60`), lo que contaría dos veces los documentos de 30 o 60 días en los totales; 0066 excluye los de 0 días. La web usa tramos disjuntos: la suma de los tramos siempre es el balance.
- **[C] Vendedor y ruta del balance** = `rut.codven`/`rut.codrut` del SP (138/138 clientes coinciden con el perfil al 30/10/2026).
- **[C] Cargo/interés** (`calcula_Intereses(_FecSis, FecVen, días, nPorInt, BalReg)` en 004/CXC004, variable `cargo = 0` en 001/010/013): la función es del ejecutable FoxPro; `porint` y `candia` del cliente son 0 en 49 623 clientes y NULL en 136, así que el cargo es 0 y Valor = Balance. Si algún cliente tuviera `porint > 0`, la fórmula queda [P].
- **[C] Movimientos de un pendiente** (013/014) con las mismas fuentes, filtros de fecha/moneda/anulación y signos que el SP; la lista de facturas viaja como XML porque las bases están en compatibilidad 100 (sin `STRING_SPLIT`).
- **[I] Atraso (015)** = Σ balance de documentos con días > «días de atraso» (parámetro, 0 por omisión) + `candia` del cliente. **[P]** `estatus` (A/N/L/C) no existe en el maestro: se muestra A (con atraso) / N.
- **[C] Cobros detallados:** una fila por `cxcdbfdetcobros`; `fecreg` del detalle = `fecreg` de la factura en 36 108/36 108; `monnet` = monto − desc. − retenciones + cargo en 36 108/36 108; `moncom` y `moncar` = 0 en todas; `totcar` = 0 en los 10 619 cobros. Días = fecha del cobro − fecha de la factura.
- **[I] Período (013)** = mes del cobro (`yyyy-MM`); el FRX solo prueba que agrupa por un campo de texto `periodo`.
- **[I] Estado de cuentas por cobrar (CXCDETALLE):** balance anterior (SP al día anterior), registros CxC, ventas, cheques devueltos, notas de débito, cobros, notas de crédito, anticipos aplicados y balance final (SP a la fecha final), sobre el mismo universo de documentos del SP (vistas de cliente/tipo/ruta/sector y moneda). **[C]** Cuadra al centavo (diferencia 0,00) en duke 2026-01-01→2026-10-31.
- **[C] Plantillas y balance de clientes:** balance de la empresa = Σ `balreg` de registros activos (314 095,22 para códigos 1–200 en duke, igual al SQL directo); `balcli` de `Duke_Comun` es compartido por empresas y no se usa.
- **[C] Etiquetas:** empresa (28), teléfono (18), código de barras del código de cliente y nombre en dos líneas de 26; solo activos; copias 1–50 (el FRX usaba `Mcanreg`).
- **[I] Días de registros por cliente (002)** = fecha de generación − fecha del registro (como `_FecSis − FecReg` de otros FRX).

## Contratos HTTP nuevos

| Endpoint | Filtros | Permiso (nomdbfpermisos) |
| --- | --- | --- |
| `company` | — | cualquiera de los códigos CxC de reportes |
| `collection-details` | `from`, `to` (≤ 366 días), cliente/clasificación, `status`, `orderBy` date/document/customer/seller | 53 (o 60, 46) |
| `customer-history` | `customerId`, `from?`, `to`, `section` sales/notes/orders, `status` | 118 (o 55) |
| `balance-movements` | filtros del balance | 56 (o 52) |
| `balance-profiles` | filtros del balance | 56 (o 52, 55) |
| `customer-cards` | filtros de clientes | 50 |
| `summary` | `from`, `to` (≤ 366 días), `currency` | 56 (o 52) |

Errores ProblemDetails: `Cxc.InvalidFilter` (400, antes de abrir SQL), `Cxc.ReportTooLarge` (400, > 5 000 filas), `Cxc.CustomerNotFound` (404).

## Validación

- **Backend:** `CxcFrxReportsTests` (19 casos: días y totales sin anulados, tipos de nota, movimientos con signos, consultas omitidas sin pendientes, cuadre del resumen, filtros inválidos sin SQL, 401/403/200 por código y permisos cruzados). `CxcReportsTests` sigue verde con los campos nuevos.
- **Frontend:** `cxcFrx.test.ts` (tramos, agrupación por vendedor/ruta con porcentajes, cartas, atraso, cobros 010/014, vendedor 002, registros 002, etiquetas, CSV, filtros y contratos) y `CxcFrxViews.test.tsx` (render de tabla, carta, plantilla y etiqueta).
- **Cuadre real de solo lectura (duke):** resumen 01/01–31/10/2026: anterior 1 426 000,61 + ventas 5 815 054,06 + cheques devueltos 54 254,85 − cobros 5 739 491,97 − notas de crédito 41 975,00 = 1 513 842,55 (= SP; diferencia 0,00). Movimientos al 30/10/2026: 406 documentos, 47 movimientos, 0 descuadres. Cobros detallados julio 2026: 214 líneas, 83 cobros, monto 897 410,20, neto 832 347,30 (= SQL directo). Historial cliente 31: 2 104 ventas, 2 068 activas, 5 282 797,58 (= SQL). Registros julio: 214 con vencimiento; cobros julio: 83 con `notPag`.
- **duke2:** no tiene `pro_cxc_balance_Fecha` (limitación previa del balance, no de esta ola): los formatos del balance y el resumen fallan allí; cobros detallados y plantillas funcionan.

## Pendientes

- [P] «Días» de CXCREPCOBROS001, `estatus` L/C de BALANCEFECHA015 y fórmula de `calcula_Intereses` si algún cliente tiene `porint > 0`.
- [P] Dejados (`dejado`), grupos y listas de precios del cliente: sin datos ni columnas en las bases actuales.
- [P] QA visual autenticada (móvil, tableta, escritorio) y comparación contra impresiones del legacy con los mismos filtros.
