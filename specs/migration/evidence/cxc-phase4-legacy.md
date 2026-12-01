# Fase 4 CxC: capturas y formatos legacy

Fecha: 30-oct-2026. Investigación estática de solo lectura; no prueba ejecución del legacy ni de SQL. Herramientas: Python y dbfread 2.0.7. Cada FRX se copió a una carpeta temporal como DBF y su FRT como FPT, conservando intactos los originales. Se inspeccionaron OBJTYPE 5/8 (etiquetas/campos), 18 (variables) y 9/OBJCODE 3 (agrupaciones).

## Pantallas

- **[C] `2.png`, Listado de Clientes:** rango de códigos y fecha de ingreso, nombre, tipo, vendedor, ciudad, ruta, sector, condición, incobrable, NCF, estatus, ITBIS y casilla «Clientes con Movimiento». Valores visibles: códigos 46985–46985, estatus/incobrable Todas, NCF/ITBIS Todos, orden Nombre. El código visible es una selección del usuario, no un valor inicial probado.
- **[C] `16.png`, Listado de acuerdo de pagos:** fecha inicial/final, cliente/nombre, estatus «No Cancelados», Todos/Abiertos/Cerrados; formato Acuerdos de pagos y orden Nombre.
- **[C] `15.png` y `17.png`, Dejados de Factura:** selección por cliente; grilla Documento, Fecha, Referencia, Días, Tipo, Total, Balance, Acumulado y columna truncada «Inc…». No hay selector de fechas en estas capturas.
- **[C] `18.png`, Histórico Días de Pago:** fecha inicial/final, cliente/nombre y moneda RD$; formato Histórico de pagos y orden Fecha Factura. No muestra las columnas del resultado.
- **[P]** No hay impresión o resultado del legacy para comprobar filtros, reglas de apertura/cierre ni cálculo de días.

## Formatos de clientes

| FRX | Hecho confirmado |
| --- | --- |
| clientes001 | Código, nombre, teléfono, dirección y límite de crédito `limcre`; marcador NULO; cantidad de clientes. El límite se imprime solo con `nulo=0`. |
| clientes002 | Agrupa por `DesCiu` (ciudad); cuenta registros por grupo y total. |
| clientes003 | Agrupa por `DesTip` (tipo). |
| clientes004 | Plantilla de datos del cliente; flags `nocheq`, `noitbi`, `cueinc`, NCF, condición y límite. Algunos catálogos están codificados en expresiones antiguas y no prueban el catálogo vigente. |
| clientes005 | Código, nombre y `balcli`; agrupado por cliente. |
| clientes006 | Agrupa por `CodGru` (grupo). |
| clientes007 | Agrupa por `codven` (vendedor). |
| clientes008 | Plantilla detallada con descripciones de catálogos, vendedor, NCF, límite y balance. |
| clientes009 | «LISTADO DE CLIENTES SIN MOVIMIENTOS»; última venta `FecFac`, `Dias`, teléfono y cliente; agrupa por vendedor. Cuenta activos con `IIf(Nulo=1,0,1)`. No define cómo se obtiene FecFac/Dias ni el intervalo de inactividad. |
| clientes010 | Agrupa por `DESREG`/`codlis` (lista de precios). |

**[C]** Las variables de cantidad en formatos 001–008/010 usan `EXPR=0`, `TOTALTYPE=1` (conteo). **[P]** Los FRX no contienen la selección SQL ni la semántica exacta de «Clientes con Movimiento».

## Acuerdos

**[C]** `cxcrepnotas002` agrupa por `fecreg`; `003` por `codcli`. Imprimen `Nota`, `Monto`, cliente y teléfono; fecha en el formato 003. Tanda: `iif(tanda=1,'DIA',IIF(tanda=2,'MAÑANA','TARDE'))`. Totalizan `monto` y cuentan registros. **[P]** No hay expresión de Abierto/Cerrado ni de `estacu`, ni selección de filas. Los formatos por sí solos no demuestran la relación entre cobros y acuerdos.

## Dejados

**[C]** `CXCREPDEJADOS001` agrupa por `CodCli` e imprime documento `numero`, fecha `fecha`, vencimiento `fecven`, valor original `totreg`, valor actual `balreg`, acumulado `SUM(balreg)` y días `_fecsis-fecha`. Vencido `IIf(Date()>FecVen,balreg,0)`; no vencido `IIf(Date()<=FecVen,balreg,0)`. También incluye una declaración de deuda con espacio para firma.

**[P]** No contiene expresión `dejado`, ni define la selección de documentos o de moneda. Los nombres `numero` y `fecha` pertenecen al cursor que recibe el FRX, no prueban una tabla SQL concreta.

## Histórico de días de pago: búsqueda acotada

**[C]** Se leyeron los 80 FRX de PorCobrar y se amplió la búsqueda a los 217 FRX de `C:\Sistema_SPS\Reports`. Ninguno contiene título `HISTORICO`, `HISTÓRICO`, `DIAS DE PAGO` o `DÍAS DE PAGO`. La búsqueda adicional de `HIST` solo encontró una frase sobre historial crediticio en `cxcrepcarta001`. Esto no demuestra que el formato no esté embebido en el ejecutable o en otra ubicación.

**[C]** `cxcrephistorialcliente001` es movimientos; 002 y 010 son recibos de facturas depositadas para cobro; 003 ventas, 004 notas, 005 balance y 006 pedidos. No verifican la fórmula del histórico de días de pago. No se encontraron SCX/SCT/VCX/VCT ni PRG de negocio bajo `C:\Sistema_SPS`; el único PRG encontrado es `foxbarcodeqr.prg`.

**[P]** La pantalla y estos FRX no resuelven si los días se calculan por pago parcial, fecha del último pago o fecha de cancelación total, ni si el rango corresponde a factura o cobro.

## Identidad de artefactos (SHA-256)

Rutas de formatos relativas a `C:\Sistema_SPS\Reports\PorCobrar`; capturas relativas a `Downloads\reporteDuke` del usuario. No se incorpora contenido de datos comerciales.

| Archivo | SHA-256 |
| --- | --- |
| `CXCREPCLIENTES001.FRT` | `ceece625822fb93ef7c93fb19e2ecfe0a1c2403a526ef6c81dda9fa7fa9900a5` |
| `CXCREPCLIENTES001.FRX` | `9b619c4bd5d7e23a54300adb05a34bf5bf40e488e5ea3d6d72f92136d8bd9308` |
| `cxcrepclientes002.FRT` | `7088b29146d7653971113cb5c1388f091186a3ce1e02032bd395603879aafb52` |
| `cxcrepclientes002.FRX` | `dbe8293087ddd47c6a2d65a6fd3561104b63b2e5cc2d3ee4d511e3a338e6c0a7` |
| `cxcrepclientes003.FRT` | `fb3ba71b9db5b2bdb2cbc2b3cd49efd57122eb851aaa0e758cc806427d900028` |
| `cxcrepclientes003.FRX` | `16c4919121b7f27a9a832727803c0db61f7201bb05daac3530187f45b34f271a` |
| `CXCREPCLIENTES004.FRT` | `a27e9840b6f42f5220deed4c178c89f7e72cb4892f2063ecdc81ff02080032ee` |
| `CXCREPCLIENTES004.FRX` | `6e50f4b851060d83610b7f49024445785e4f77984f5331c756b36981b90584a8` |
| `cxcrepclientes005.FRT` | `74a556b3f53cb30e5613375f2f130ea0661997d6820854e2bd50cbe7cacdddb0` |
| `cxcrepclientes005.frx` | `bce422c66ef5cb14cdcc1163124074019f2822f2e3f0b80fc08894e8cabdebcc` |
| `cxcrepclientes006.FRT` | `a7cedfbee92bc33ad502ff56877589e227c1a7807fb0da9ef264139726cf9321` |
| `cxcrepclientes006.frx` | `e2890e62177ba7fbaadea355758feff837533c1485e3c9480e0640eb8ad19603` |
| `cxcrepclientes007.FRT` | `20694322fa0e543295c843ffc670e903113eea48e9a095b3ee8657c7c8ccd651` |
| `cxcrepclientes007.FRX` | `f7646df6641c522bbf43448646aa2ddcee1806ee72458ec11fb46eb4fa7ea4a8` |
| `cxcrepclientes008.FRT` | `865a81dcc0da559308598c5e6ef87de20b0870d264575e2b9fcd9209d313c9d9` |
| `cxcrepclientes008.FRX` | `d67c8e224d671837c9cf673324f7cd5c26dd65cd1b845f5a5a2519d491c53550` |
| `cxcrepclientes009.FRT` | `0492ebc8e7eaa6c9d5ffe4bdd1965febe3e1590bb306b8bfcc07ccc09bb26539` |
| `cxcrepclientes009.FRX` | `a9b32a54fb2d0f980c2515cba58cee503c650f2aa6416a576ab1f55af29435ee` |
| `cxcrepclientes010.FRT` | `d0d24b3571a172888ca9d7640ce806fc6e99ebb85987936cd0c37c309179281d` |
| `cxcrepclientes010.FRX` | `ad4f72144cfa0dde248a2d5300bff747f7250b2d2859bcd0f993e3ca2c9c0837` |
| `CXCREPDEJADOS001.FRT` | `56f9723939b1a40d2b0f9421a28f74cee2ab5b12697c7c74c4ebaf2e4cca4dbd` |
| `CXCREPDEJADOS001.FRX` | `6cd0d8e2329dee347c83dc3f38a01a0a78470314ddcde39d40df6678fc11580d` |
| `cxcrephistorialcliente001.FRT` | `fdf4bc6e7f9b1313d684e3ac338bc7e9e08868bf1386b6885e3703fe0b138402` |
| `cxcrephistorialcliente001.frx` | `e228f67f38dd73b5dedfd12fa1752a578f38ef67b49188e9165a0d5f70da9730` |
| `cxcrephistorialcliente002.FRT` | `8a45b30cdb910788bdaa84003feccc29435343ceebe6517988ff90ec9857ed00` |
| `cxcrephistorialcliente002.frx` | `7e68a241965c0cd7241efd49d5c4e39455d5d92e678a188732a6a7d914141368` |
| `cxcrephistorialcliente003.FRT` | `ad85f55d2b114aec2a831db26272b0b6991142dd6a9506754e8a65d702d068cd` |
| `cxcrephistorialcliente003.FRX` | `6e968ca6238208951c74bd7a164ed033b1daf896101035600c26200a51ce3c46` |
| `cxcrephistorialcliente004.FRT` | `902eac1fe1b9f26fc5f764aca02fda47ea45cc5f7e8182e333bd5cfc7b7cb1d5` |
| `cxcrephistorialcliente004.FRX` | `a03c3662aa2db4c566102db1bab670a52aa8096b8a068cb1423efa0c7af58163` |
| `cxcrephistorialcliente005.FRT` | `e644ac2f7b7f235da9ec9e664538458157df34c0b0d004cb2feb1fdfe3fd4228` |
| `cxcrephistorialcliente005.frx` | `980ac2d80b4b7dc21f84f9c98731c2627e55d0b60dcc54de37dc5c4c8b052c52` |
| `cxcrephistorialcliente006.FRT` | `572e99e97e22fb4e53fccf003e2c737d0d71be9e3bbae3802560d17ec635e7fa` |
| `cxcrephistorialcliente006.FRX` | `ba9cdc1354b9313c3e76a6313cc9bed1b84b1175fe8de60a51a0f365c55847c3` |
| `cxcrephistorialcliente010.FRT` | `52761a8e2d4cdc8225713c1ec1b7d7d9b39342e10a883712d376a270ac52f5f9` |
| `cxcrephistorialcliente010.frx` | `2cf67bbb6543f67ff5eaa64f9510cc5e0902c095e17d8e8a466b19fedae0d6f6` |
| `cxcrepnotas002.FRT` | `5a2e9c46e5c787430e46a8826fac3413d9613f46aa7c31f87b91f7135ea8af45` |
| `cxcrepnotas002.FRX` | `11fa4361791f03ae9f629230549501fe2bee0c284666f351043a0bf311b91c79` |
| `cxcrepnotas003.FRT` | `3f0f7460d7d1ab8b80cc08d79d9b44a43ed3f25a977f2719a619a4d1cfc9c004` |
| `cxcrepnotas003.FRX` | `60fad3f823956ba1b0343b61cfde43ad41fecbb3f81c601174682cd9824304c8` |
| `2.png` | `91f1e245d111410d880f1edfa19d3f1464d4fc535c729e5a8609da46266f96cb` |
| `15.png` | `b3cc83cac5de0fc2525255406cae59499e1a22d49eefedc5dd3dcaf3fd580032` |
| `16.png` | `6f5004f2b149c8f3822bd3e54adb845213a2259b7aee2ba9cdaca2269aa14f66` |
| `17.png` | `63b25250fae5515036a7461cd867bc3f51e43ca8d4942b4d3b68cc82c3057e50` |
| `18.png` | `f43d5634a3e4d0a1886c95fe16a2e8c82632a301d2d6ba854c6c1a8fd722aa60` |
