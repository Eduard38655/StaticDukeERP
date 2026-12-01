# Reportes de cuentas por cobrar — fases 1 a 4

> **Estado:** Implementado (fases 1 a 3); fase 4 parcial (Clientes y Acuerdos/Todos) · **Depende de:** [SPEC 08](../08-clientes-cuentas-por-cobrar.md), [SPEC 19](../19-autenticacion-autorizacion.md) · **Fecha:** 2026-10-30
> **Objetivo:** Migrar al web los reportes del menú legacy «Ctas por Cobrar → Reportes», reutilizando los objetos SQL existentes sin modificar la base de datos.

Etiquetas: **[C]** confirmado con evidencia, **[I]** inferido, **[P]** pendiente.

> **Tercera ola (5-nov-2026):** la correspondencia completa de los 80 FRX, los formatos nuevos (antigüedad por vendedor/ruta, cartas, cobros detallados, historial, plantillas, etiquetas, estado de la cartera) y la resolución de «Cargo» (= 0: `porint` es 0 en todos los clientes) y de grupos/listas de precios (no existen) están en [cxc-reportes-frx-spec](cxc-reportes-frx-spec.md).

## Evidencia y método

- 21 capturas del legacy (`C:\Users\<usuario>\Downloads\reporteDuke`, 30-oct-2026): menú y las 17 pantallas de filtros de «Ctas por Cobrar → Reportes». No hay capturas del resultado impreso.
- Formatos FoxPro `C:\Sistema_SPS\Reports\PorCobrar\*.frx` leídos como DBF/FPT (`dbfread`): títulos, columnas, expresiones y variables de totales. Ver «Formatos usados» abajo.
- SQL directo de solo lectura sobre `L/duke` y `L/duke_comun` (`sqlcmd -E`). El alias MCP `Duke` no resuelve estos procedimientos y `listar_vistas` falla por validación de esquema, igual que en investigaciones anteriores.
- `duke4.exe` no es descompilable en este entorno (ver [system-inventory](system-inventory.md)); por eso los filtros que el procedimiento no aplica se infieren de las pantallas y de los FRX.
- No se creó, modificó ni ejecutó ningún objeto que escriba. `pro_cxc_balance_Fecha` es un SELECT puro.

## Alcance

| Reporte web | Menú legacy | Permiso | Fuente SQL | Formatos FRX |
| --- | --- | --- | --- | --- |
| Balance a una fecha (detalle / antigüedad / resumido) | Balance a una fecha, Facturas pendientes (Cuentas por cobrar) | 56 o 52 | `dbo.pro_cxc_balance_Fecha` | `cxcrepbalancefecha001/002/003` |
| Estado de cuenta | Estado de cuenta | 55 | `dbo.pro_cxc_balance_Fecha` con fecha de hoy y cliente | grilla de la captura 13 |
| Movimientos por cliente | Movimientos por clientes | 118 | consulta Dapper sobre `cxcdbfregistros`, `cxcdbfcobros`/`detcobros`, `cxcdbfdebcre`/`detdebcre`, `cxcdbfcobros_depositos`/`cobrosadelantos` | `cxcrephistorialcliente001` |
| Registros de facturas | Registros de facturas | 51 | consulta Dapper sobre `cxcdbfregistros` + `Duke_Comun.dbo.cxcdbfclientes` | `cxcrepregistros001` |
| Cobros de facturas | Recibos de ingresos | 53 | consulta Dapper sobre `cxcdbfcobros` + `Duke_Comun.dbo.cxcdbfclientes` | `cxcrepcobros001` |
| Notas de débito / crédito (fase 2) | Notas de débito / crédito | 54 | consulta Dapper sobre `cxcdbfdebcre` + factura afectada (`cxcdbfregistros`) | `cxcrepdebcre001` |
| Otros ingresos (fase 2) | Otros ingresos | 57 | consulta Dapper sobre `cxcdbfingresos` + `cxcdbfingresos_tipos` | `cxcrepingresos001`, `cxcrepingresos002` |
| Cheques devueltos (fase 2) | Cheques devueltos | 63 o 49 | misma fuente que `view_cxc_cheques_Devueltos` (`cxcdbfregistros`, `tipreg=5`) con LEFT JOIN | sin FRX propio |
| Cobros por adelantado (fase 3) | Cobros por adelantado | 108, 110 o 106 | `cxcdbfingresos` de la secuencia 37 + aplicaciones (`cxcdbfcobros_depositos`/`cxcdbfcobrosadelantos`) | `cxcrepcobroadelantado001` |
| Depósitos por cobros (fase 3) | Depósitos por cobros | 53 o 60 | `cxcdbfdepositos_cobros` + cuenta y banco | `cxcrepcobrosdepositos001` |
| Cheques futuros (fase 3) | Cheques futuros | 107, 109 o 104 | misma fuente que `view_cxc_chequesFuturos` con LEFT JOIN | `cxcrepchequesfuturos002` |

**Fase 4 parcial:** Clientes y Acuerdos/Todos implementados; Dejados de factura e Histórico de pagos pendientes de reglas esenciales. ProFormas y Comisiones quedan para fase 5. Ver la investigación de fase 4: los formatos `historialcliente*` identificados previamente no corresponden a días de pago.

## Reglas verificadas

- **[C] Balance de un documento** = `totreg` − cobros (Σ `cxcdbfdetcobros.moncob`) ± notas (Σ `cxcdbfdetdebcre.monreg`, crédito si `tipreg=2`) − cobros adelantados aplicados (Σ `cxcdbfcobrosadelantos.monto`). El procedimiento sólo devuelve documentos con balance ≠ 0. `balreg` cuadra con esta regla en 35 509 de 35 510 registros activos.
- **[C] Monto de un cobro**: Σ `moncob` = `totcob + totdes + totretisr + totretitb` en 10 456 de 10 456 cobros activos. Movimientos usa la suma del detalle, como el procedimiento.
- **[C] Movimientos cuadran con el balance**: para los clientes 31 y 37852, el balance anterior al 01/01/2026 y el balance final al 30/10/2026 coinciden al centavo con `pro_cxc_balance_Fecha`.
- **[C] Antigüedad**: días = `DATEDIFF(day, fecreg, @AlaFecha)` (desde la fecha del documento, no del vencimiento). Tramos de los FRX: ≤30, 31–45, 46–60, 61–90, 91–120, >120. Los días negativos caen en el primer tramo; en pantalla se muestran como 0 (`IIf(Dias>0,Dias,0)`).
- **[C] Tipos de registro** (`cxcdbfregistros.tipreg`): 1 registro CxC, 2 venta, 5 cheque devuelto (comentario del procedimiento). En `duke` sólo existen 2 y 5.
- **[C] Totales de listados**: los anulados (`nulo≠0`) se listan pero no suman (`IIf(Nulo=0, …, 0)` en `cxcrepregistros001` y `cxcrepcobros001`). Gravado = `totreg − totitb − monexc`; subtotal de cobro = `totcob + totdes + totcar`.
- **[C] Vendedor del balance** es el de la ruta del cliente (`rut.codven`), no el del documento; en registros y cobros se filtra por `codven` del documento.
- **[C] Permisos**: códigos de `nomdbfpermisos` 51, 52, 53, 55, 56 y 118. Los usuarios tienen `perusu` en ellos (11) y casi nunca `perimp` (1), así que la API exige **Consultar**. Los catálogos y la búsqueda de clientes aceptan cualquiera de los seis (`RequireAccess.AlternativeCodes`).
- **[C] Parámetros sin efecto**: `pro_cxc_balance_Fecha` declara `@CuentaIncobrable` (comentado), `@RegistrosFacturas`, `@VentasCredito`, `@ChequesDevueltos`, `@FacturasVencidas` y `@CobAdel` pero no los usa. Se aplican en la capa Application sobre el resultado.
- **[I] Vencida** = `fecven` anterior a la fecha de corte. Aplica al filtro Vencidas/No vencidas y a las columnas Vencido/No vencido del resumido.
- **[I] Condición de balance** (Mayor/Menor/Igual/Diferente de cero) se evalúa sobre el total del cliente, no por documento.
- **[I] Estatus «No canceladas»** = `nulo=0` (en este sistema «cancelación» es anulación: `feccan`, `notcan`, `pa_*_cancelacion`).
- **[I] NCF Todos/Con/Sin** según `ncfreg` vacío; **Monto** compara `totreg`; **Solo pagos en** incluye cobros con monto distinto de cero en cualquiera de las formas marcadas.
- **[I] CK‑FT** = `pagfut` (cheque futuro asociado al documento). En `duke` ningún documento abierto lo tiene.
- **[P] Columna «Días» de `cxcrepcobros001`**: el FRX imprime `dias` pero su origen no está en `cxcdbfcobros`; no se muestra.
- **[P] «Cargo» de `cxcrepbalancefecha001`**: variable del reporte inicializada en 0 y nunca calculada; no se muestra.

## Reglas de la fase 2

- **[C] Columnas de notas** (`cxcrepdebcre001`): Fecha, Registro, Factura, Días (`fecreg − FecFac`), Cliente, RNC, NCF, NCF modificado (`ncffac`), Moneda, Gravado (`totgra`), Exento (`totexe`), ITBIS (`totitb`), Total. Totales sólo de notas no anuladas. Gravado + exento + ITBIS no siempre suman el total (cuadran en 35 de 53 notas); se muestran tal como están guardados, igual que el FRX.
- **[C] En `duke` sólo hay notas de crédito** (`TipReg=2`, 53). El reporte admite débito (`TipReg=1`) y lo devuelve vacío.
- **[I] «Créditos por devolución» = `tipcre = 0`.** `pa_Inv_devoluciones_ventas` inserta `tipcre=0`; 18 de 19 notas con concepto «DEVOLUCIÓN» tienen `tipcre=0` y las 34 notas manuales (p. ej. «CORRECCION DE E-CF») tienen `tipcre=1`. `tipdoc` no sirve: 17 devoluciones antiguas tienen `tipdoc=0`. Con la casilla marcada se incluyen; desmarcada se excluyen.
- **[I] «Días»** filtra Todas / Hasta 30 / Más de 30 días entre la factura afectada y la nota. Los valores exactos del combo legacy no se ven en la captura.
- **[C] Otros ingresos** (`cxcrepingresos001/002`): Fecha, Documento, Referencia, Cliente (`nomcli`, texto libre: 1 347 de 1 349 no tienen código de cliente), Moneda, Total; el formato 002 agrupa por `cxcdbfingresos_tipos` (hoy sólo «GENERAL»). «A nombre de» filtra por texto contenido. Se agrega concepto y forma de pago (los montos por forma cuadran con el total en 1 238 de 1 349).
- **[C] Cheques devueltos:** `totreg = totche` (monto del cheque) `+ totcar` (cargo), en los 13 registros. `codban` es el banco que emitió el cheque y `codcue` la cuenta propia donde se depositó. Sin FRX propio; las columnas salen de la vista y de la pantalla. Se usa LEFT JOIN a bancos y cuentas para no perder cheques si falta alguno.
- **[I] Permiso de cheques devueltos:** el bloque de reportes (50-57) no tiene código propio; se acepta la consulta (63) o el proceso (49).

## Reglas de la fase 3

- **[C] Los cobros por adelantado viven en `cxcdbfingresos`**, la misma tabla de otros ingresos. `pa_cxc_cobros_adelantado` usa la secuencia 37 (`Invdbfsecuencias`: letra «J», «COBROS POR ADELANTADO») y `pa_cxc_otros_ingresos` la 34 (letra «G»). Ambos guardan `tipreg=0`, así que se distinguen por la letra de la secuencia, leída de `Invdbfsecuencias` y no fijada en el código.
- **[C] Corrección de la fase 2:** Otros ingresos incluía los 3 anticipos «J» de `duke`. Ahora los excluye; julio-agosto 2023 pasa de 56 a 54 documentos.
- **[C] Aplicación de anticipos:** `pa_cxc_aplicar_depositos` crea un cobro «T» (secuencia 61) en `cxcdbfcobros_depositos`, y en `cxcdbfcobrosadelantos` guarda `Refcob` = anticipo y `Numfac` = factura; luego rebaja `balreg` del anticipo y de la factura. El reporte muestra Monto y Balance como el FRX, más Aplicado (= monto − balance) y la lista de aplicaciones.
- **[C] Limitación de datos:** `J000000002` (RD$7 920,51) tiene balance 0 sin aplicación registrada; Aplicado se calcula igual, pero no tiene detalle.
- **[C] «Solo con balance»** = anticipos activos con `balreg ≠ 0`.
- **[C] Cheques futuros:** `estcob` queda vacío al registrar (`pa_cxc_chequesfuturos`) y `pa_cxc_cobros` le asigna el número del cobro que lo aplica. Situación: Pendiente / Cobrado. Columnas del FRX: Documento, Depositar (`fecDep`), Cliente, Cheque, Banco, Monto.
- **[C] Depósitos por cobros** (`pa_cxc_depositos_por_cobros`): encabezado con cuenta propia (`codcue` → `bandbfcuentas` → banco), cantidad de cobros, efectivo, cheques y total. Filtro «Cuenta» con las cuentas bancarias activas; moneda «Todas» por defecto como en la captura 21.
- **[I] Permisos:** cobros por adelantado y cheques futuros tienen tres códigos cada uno (106/108/110 y 104/107/109), probablemente proceso/reporte/consulta como el bloque 45-63; se exige el que se infiere de reporte (108 y 107) o cualquiera de los otros dos. Depósitos por cobros no tiene código: se usa el de recibos de ingresos (53) o su consulta (60).
- **[I] Filtros de cheques futuros:** no hay captura de la pantalla. Rango por fecha de registro o fecha a depositar, situación, estatus y clasificación de clientes.
- **[P] Sin datos para validar:** `cxcdbfdepositos_cobros` y `cxcdbfchequesfuturos` están vacías en `duke` y `duke2`. Las consultas se ejecutan sin error, pero el mapeo de filas reales y los totales no se pudieron comparar; se cubren con pruebas sintéticas.

## Contratos HTTP

`GET /api/cxc/reports/{catalogs|customers|balance|statement|movements|invoice-records|collections|notes|other-income|returned-checks|advances|deposits|future-checks}`; filtros por query string (`DateOnly` `yyyy-MM-dd`). Errores `ProblemDetails`: `Cxc.InvalidFilter` (400), `Cxc.ReportTooLarge` (400, más de 5 000 filas), `Cxc.CustomerNotFound` (404). Registros, cobros, notas y otros ingresos admiten rangos de hasta 366 días; cheques devueltos admite fecha inicial vacía.

Fase 4 añade `GET /api/cxc/reports/customer-directory` (50) y `payment-agreements` (55 o 118). Catálogos incorporan `condiciones` y `tiposNcf`; Clientes no impone moneda al maestro compartido. Acuerdos admite únicamente `situation=all` hasta resolver `estacu`.

## Interfaz

Ruta `/cuentas-x-cobrar/reportes` («Reportes CxC», sección Financiero). Muestra sólo los reportes que el usuario puede ver. Filtros con `SearchableSelect`: cliente con búsqueda remota y catálogos de tipo, vendedor, ciudad, ruta, sector y moneda. El resultado se ve en pantalla y se puede imprimir o guardar como PDF (`window.print`, carta horizontal) o exportar a CSV con BOM para Excel.

**Diferencias deliberadas con el legacy:** el detalle del balance agrega «Monto» original y vencido/no vencido por cliente; el resumido muestra la cantidad de documentos en vez del número de factura; cobros agrega totales por forma de pago; la salida «Impresora» directa se sustituye por la impresión del navegador.

## Validación

### Mejora de diseño de la pantalla (30-oct-2026)

- **[C] Investigación:** la página actual presenta 13 reportes en una fila horizontal y muestra toda la clasificación del cliente simultáneamente; las capturas sintéticas de fase 4 documentan el desplazamiento y la extensión de los formularios. Contratos API, permisos, consultas y cálculos existentes permiten la mejora sin cambios backend ni SQL.
- **[I] Decisión de diseño autorizada por el pedido de mejorar la pantalla:** espacio de trabajo de consulta financiera, con índice por categorías en escritorio y selector SlimSelect buscable en móvil/tableta. Categorías: Clientes y saldos, Documentos, Cobros. Sólo se incluyen reportes autorizados; no se habilitan reportes pendientes.
- **[I] Dirección visual:** conservar Geist y la identidad DukeERP. Superficie #ffffff, fondo #f5f7fb, texto #172033, secundario #64748b, divisores #e2e8f0 y acento #5b5ce2, adaptados a los tokens del tema. Título compacto de 26px, cuerpo 14px y utilidades 11px; cifras tabulares. El índice agrupado es la señal principal, sin estadísticas ficticias ni decoración de tablero.
- **[C] Alcance frontend:** reorganizar filtros por propósito, mantener cliente/moneda/fechas principales visibles y plegar clasificación secundaria con `details` accesible y resumen de filtros modificados. Agregar Restablecer sólo para el reporte actual; conservar filtros de los otros reportes. Formularios, selector y controles táctiles de al menos 44px; foco visible y sin desbordamiento global a 390/768/1440px.
- **[C] Estados y resultados:** explicar la acción inicial, carga, error y vacío; distinguir configuración del documento generado. Cancelar la consulta al cambiar de reporte y evitar respuestas anteriores bajo otra selección. Mostrar únicamente resultados del reporte autorizado actual, con snapshot de los filtros usados; si se modifican filtros después de generar, avisar que debe actualizarse el resultado. CSV e impresión consumen ese mismo snapshot. Imprimir sólo el documento, sin índice, filtros ni acciones.
- **[C] Criterios QA:** recorrer los 13 reportes y sus categorías con permisos completos; probar selector móvil/teclado, filtros secundarios/restablecimiento, retención por reporte, cambio durante carga, revocación de permisos, error y doble envío. Revalidar CSV e impresión CSS y revisar capturas reales de navegador con datos sintéticos en móvil/tableta/escritorio. Mantener pruebas globales requeridas y documentar las limitaciones del entorno.
- **[P] Validación del rediseño:** se registrará al concluir la implementación y QA; no cambia el estado parcial de fase 4.

**Fase 4 parcial (30-oct-2026):** 530 pruebas backend correctas y 10 omitidas preexistentes; 362 pruebas frontend correctas (27 CxC); build web correcto y lint sin errores, con advertencias en otros módulos. `npm run test` y `npm run build` se intentaron y fallaron por MSB3021/MSB3027 al estar las DLL bloqueadas por Visual Studio/API. Se compiló el proyecto de pruebas a una carpeta temporal y se ejecutó allí el ensamblado completo; no se cerró ni reinició la API del usuario. QA visual con fixtures sintéticos en 390×844, 768×1024 y 1440×900; sin login ni escritura a SQL. Evidencia y límites en [informe QA](qa/cxc-phase4-validation.md) y [cuadre de servicio real](qa/cxc-phase4-database-validation.md).

**[C] Cuadre real fase 4:** códigos 1–5000, estatus Todos: 5 000 clientes, 4 995 activos y límite de crédito activo RD$1 385 765,00, iguales al SQL directo en `duke` y `duke2`. Movimiento en `duke`: 126 con registros CxC (124 activos, RD$1 355 662,00) y 4 874 sin ellos (4 871 activos, RD$30 103,00). En `duke2`: 958 con registros (956 activos, RD$805 511,00) y 4 042 sin ellos (4 039 activos, RD$580 254,00). Los 27 clientes del rango con algún catálogo ausente se conservan. Acuerdos 2026: 0 filas y monto 0 en ambas empresas; no prueba materialización de acuerdos reales ni apertura/cierre. Sin acotar Clientes se devuelve `Cxc.ReportTooLarge`; exactamente 5 000 filas son aceptadas.

**Fase 3 (30-oct-2026):** 516 pruebas backend y 356 frontend correctas, build web y lint correctos. Prueba de solo lectura en `duke` y `duke2`: anticipos 2023 = 2 (RD$7 945,51, aplicado RD$7 945,51, `J000000001` con su aplicación `T000000001` a `B000030368`); anticipo anulado de 2025 listado como NULO; depósitos y cheques futuros sin filas en ambas bases.

**Fase 2 (30-oct-2026):** 504 pruebas backend y 353 frontend correctas, build web y lint correctos. Prueba de solo lectura contra `L/duke`: notas de crédito 01/11/2025–30/10/2026 = 18 (17 activas, RD$42 770,00, igual a SQL directo); otros ingresos julio 2026 = 10, RD$38 755,00 (igual); cheques devueltos = 13, RD$239 561,15 = RD$234 716,15 de cheques + RD$4 845,00 de cargos (igual). La API que corría en Visual Studio bloqueaba las DLL, por lo que el backend se compiló y probó en una carpeta de salida aparte.

**Fase 1:**

- `npm run build`, `npm run test` (492 backend, 348 frontend; 10 omitidas preexistentes) y `npm run lint:web` correctos.
- `CxcReportsTests`: tramos de antigüedad, filtros posteriores al procedimiento, condición de balance por cliente, balance anterior y acumulado de movimientos, totales sin anulados, límite de filas, filtros inválidos sin tocar SQL, y 401/403/200 por permiso, incluidos los códigos alternativos.
- Prueba manual de solo lectura contra `L/duke` con el servicio real: 138 clientes, 406 documentos, RD$1 513 842,55 al 30/10/2026; reconciliación de movimientos descrita arriba.
- **Pendiente:** QA visual autenticada en móvil, tableta y escritorio, y comparar contra una impresión del legacy con los mismos filtros.


## Reglas de la fase 4

Investigación de 30-oct-2026; alcance habilitado inicialmente: Clientes y Acuerdos (situación Todos). Fuentes: [evidencia SQL](evidence/cxc-phase4-sql.md) y [evidencia legacy](evidence/cxc-phase4-legacy.md). Los gates pendientes se actualizan antes de implementar la parte afectada.

### Clientes

- **[C] Fuente:** `Duke_Comun.dbo.cxcdbfclientes`; `VIEW_Cxc_Reporte_Clientes` y `view_cxc_clientes` confirman las relaciones con ciudades, condiciones, rutas, tipos y vendedor **directo del cliente** (`c.codven`). La web usa LEFT JOIN para conservar maestros sin catálogo, incluidos los que las vistas excluyen.
- **[C] Columnas:** código, nombre, RNC, dirección, teléfono, celular, correo, ingreso (`fecing`), límite de crédito (`limcre`), clasificaciones, condición, nivel de precio (`tippre`), NCF (`tipncf`), exención ITBIS (`noitbi`), incobrable y anulado. No usar `balcli` compartido como balance de la empresa.
- **[C] Captura 2:** filtros de rango de códigos e ingreso, nombre, tipo, vendedor, ciudad, ruta, sector, condición, incobrable, NCF, ITBIS, estatus, movimiento y orden por nombre. Fechas opcionales, nombres parametrizados con LIKE escapado. Límite 5 000 filas; acotar códigos o nombre cuando lo exceda.
- **[C] Permiso:** 50 con `Capability.Consultar`. Catálogos y búsqueda aceptan 50. Los demás reportes no se abren por este permiso.
- **[C] FRX:** 001 general; 002 ciudad; 003 tipo; 005 balance; 006 grupo; 007 vendedor; 009 sin movimientos (última venta `FecFac` y días); 010 lista de precios. 004/008 contienen plantillas. La agrupación general cuenta filas y 009 cuenta activos. El límite de crédito total sólo incluye activos para evitar sumar anulados.
- **[I] Movimiento:** existencia de un registro CxC no anulado en la empresa seleccionada; última venta = MAX(`invdbfventas.fecfac`) activa en dicha empresa. Se informa esta definición explícita, pendiente de comparar con impresión del formato 009; no se presume actividad de otra empresa.
- **[C] NCF:** `tipncf` es tipo, no presencia de NCF: valores reales 1/31/32/44/45; filtro por código exacto, nunca por campo vacío. `noitbi=0` indica sujeto a ITBIS y distinto de 0 exento, según nombre y uso de maestro **[I]**.
- **[P] Grupo de clientes y asociación a lista de precios:** no hay `codgru` en el maestro; `tippre` sólo contiene 0/NULL en los datos disponibles. No se inventa un catálogo ni una relación con `invdbflistaprecios`. La web puede agrupar por el nivel almacenado, sin afirmar que sea una lista comercial. Plantillas y balance de clientes del FRX 005 no se replican: el balance ya tiene reporte propio por empresa.

### Acuerdo de pagos

- **[C] Tabla encontrada:** `Duke_Comun.dbo.cxcdbfnotas`, PK `numero`; `codcli`, `nota` (varchar150), `fecreg`, `tanda`, `monto` numeric(18,2), `codusu`, `nulo`, `estacu` nullable. No hay FK, triggers ni definiciones de procedimientos que permitan confirmar el cambio de situación. Está vacía; no crear datos de prueba.
- **[C] FRX notas002/003:** fecha, nota y monto; tanda 1 = Día, 2 = Mañana, resto = Tarde. 002 agrupa por fecha y 003 por cliente. Se muestra código de situación crudo y se conservan NULL como desconocido.
- **[P] Abiertos/Cerrados:** mapping de `estacu` no demostrado. Hasta recibir confirmación, sólo `Situation=all` es válido, y los otros valores se rechazan antes de SQL con `Cxc.InvalidFilter`. Interfaz explica el pendiente; no simula un resultado vacío ni inventa estados.
- **[I] Permiso sin código propio:** consultar estado de cuenta 55 o movimientos 118; ambos dan acceso a seguimiento del mismo cliente. No se exige imprimir, ni se abre con Clientes 50.
- **[C] Flujo:** fechas (máximo 366 días), cliente opcional, nombre, estatus (`nulo`), orden fecha/cliente. LEFT JOIN al maestro; anulados se muestran si se solicitan y no suman al total del servicio. Esta exclusión es consistente con los otros reportes, aunque el FRX de acuerdos no tiene una variable que pruebe ese tratamiento **[I]**.
- **[P] Asociación `cxcdbfcobros.Numacu`:** sólo 0/NULL en ambos históricos; no hay FK a `numero`, por tanto no calcular cobrado/balance ni cerrar acuerdos a partir de ese campo.

### Dejados e histórico: gate de reglas

- **[C] Dejados:** captura 15/17 exige cliente y muestra documentos/fecha/referencia/días/tipo/total/balance/acumulado. `cxcrepdejados001` imprime `numero`, `fecha`, `fecven`, `totreg`, `balreg` y acumulado; días = fecha del sistema − fecha documento. `cxcdbfregistros.dejado` es int nullable, no un monto; todos los datos actuales son 0/NULL. Ningún FRX demuestra el predicado del cursor.
- **[P] Filtro Dejados:** falta confirmar que la selección es `dejado<>0`; se solicitó aclaración al usuario antes de implementar esta regla esencial.
- **[C] Histórico:** captura 18 sólo demuestra fechas, cliente, moneda y orden fecha factura. Se inspeccionaron 217 FRX; `historialcliente*` son otros formatos, no días de pago.
- **[P] Histórico:** falta definir si cada fila representa aplicación de cobro, último pago o cancelación total. Se solicitó aprobación de una fila por aplicación (`detcobros` → cobro → factura), días = fecha de cobro − fecha de factura. No presentar esta interpretación como comportamiento legacy confirmado.

### Contrato y aceptación de fase 4

- **[C]** Endpoints del mismo controlador: `GET /api/cxc/reports/customer-directory` y `payment-agreements`; filtros con Validate antes de llamar a consultas. Dapper usa tipos SQL explícitos compatibles con records; máximo 5 000 filas y `Cxc.ReportTooLarge` al obtener 5 001.
- **[C]** React amplía el módulo existente con Zod, filtros, selección SlimSelect, tablas imprimibles y CSV; errores conservan los filtros. No editar el cliente generado.
- **[C] Criterios QA:** 401 anónimo, 403 sin permiso o permiso de otro reporte, 200 por cada código autorizado/alternativo; filtros inválidos no llaman Reader; error de Reader propagado; límites y totales sin anulados; consulta real de sólo lectura en duke y duke2 reconciliada con SQL directo. No autenticar contra base real (login escribe auditoría).
- **[P]** Validación final y resultados reales se registran después de implementación y correcciones. No declarar cobertura de una fila real cuando la tabla está vacía.
