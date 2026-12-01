# Contabilidad: validación de consultas y reportes verificados

Fecha: 2026-10-23. Resultado: implementación y QA de [consultas e impresión](../accounting-read-spec.md) aprobados. No equivale a migración integral de altas/ediciones/cierres/posteo ni a paridad runtime FoxPro.

## Conexión y restricción

Toda la investigación y prueba real fue de lectura. La [resolución del acceso](../evidence/accounting-connection-resolution-2026-10-23.json) diferencia LocalDB de L y confirma que Development efectivo ya usa L/duke mediante User Secrets. No se cambió configuración, login, permiso, estructura ni datos. El catálogo directo SELECT identifica L/duke, L/duke2 y L/duke_comun; coincide con MCP y expone las definiciones que el MCP no devolvía.

No se inició el API real ni se autenticó contra SQL mediante la aplicación. La prueba real invoca directamente los lectores con una conexión protegida; todos los comandos deben ser texto SELECT/WITH. El adaptador de prueba rechaza SP, ExecuteNonQuery y palabras de mutación. Su transacción de detalle sólo lee y libera locks al cerrar; no inserta ni revierte fixtures. Credenciales en memoria, no exportadas.

## Alcance implementado

- Catálogo con cuenta control, clasificación, naturaleza, nivel/grupo, saldos iniciales y estado guardados; búsqueda literal y estados.
- Tipos con secuencia actualmente almacenada y metadatos anulables; no reserva números.
- Historial paginado por cabecera con fechas civiles, número/referencia/tipo/estado; límite técnico 366 días, páginas hasta100 filas.
- Detalle con todos los renglones guardados, descripciones sólo desde maestros inequívocos, campos de registro/anulación, sumas separadas y advertencias. Identidad duplicada produce409; no se agrupan ni pierden líneas.
- Consulta paginada de cierres guardados por año/estado; no procesa un cierre.
- Catálogo para impresión con permiso651 y diario con654, ambos Consultar+Imprimir. El diario admite hasta50 documentos completos, verifica cambios de conjunto/cabecera y suma líneas de activos para los globales conforme al FRX. No imprime una página parcial como reporte completo.
- React integra una sola entrada /contabilidad, incluye usuarios sólo631 y usuarios sólo reportes con su permiso Imprimir; contratos manuales Zod y SlimSelect buscable en relaciones.

## Pruebas realmente ejecutadas

| Verificación | Resultado real |
| --- | --- |
| AccountingReadTests | 21 aprobadas, ADO.NET fake; incluye fechas/paginación/ambigüedad/maestros/totales/detalle sin pérdida. |
| AccountingReadHttpTests | 12 aprobadas; permisos independientes600/601/631/676/651/654, anonimato, fechas inválidas, revocación/cambio de clave, ProblemDetails y cero aperturas SQL. Autenticación sólo en memoria. |
| AccountingReportTests | 7 aprobadas; límite previo a detalle, totales activos/anulados, documento cambiado, selección cambiada, error de detalle y vacío. |
| AccountingReadSqlTests con opt-in exclusivo | 1 aprobada contra duke y duke2 de L; catálogo/tipos/historial/detalle/cierres compilan y conservan conteos reales. Tipos ambiguos se reconocen como409. No se exportaron documentos/cuentas/clientes ni se escribió SQL. |
| npm run test | Salida0: **451 backend aprobadas,8 omitidas,459 totales;295 frontend aprobadas en36 archivos.** |
| npm run test:web posterior a ajuste de refresh | Salida0,295 aprobadas en36 archivos. No se repitió backend sin cambios backend. |
| npm run build posterior a corrección CSS final | Salida0; .NET0 advertencias/0 errores, TS/Vite/PWA y preparación IIS correctos. Advertencia histórica de chunks grandes. No despliegue. |
| npm run lint:web final | Salida0, sin advertencias nuevas del módulo contable; advertencias históricas ajenas documentadas en salida. |
| git diff --check / node --check del driver | Correctos. |

En la suite global se retiraron del proceso todos DUKEERP_ENABLE_* y las conexiones optativas. Las ocho omisiones son las siete anteriores más la prueba contable de lectura que requiere opt-in; ésta sí se ejecutó separadamente y pasó. El LIVE de inventario inicial y las cancelaciones reales permanecieron sin ejecutar.

El ajuste posterior de frontend hace que una nueva carga de los mismos filtros vuelva a mostrar Cargando y no conserve la respuesta anterior como vigente; mantiene AbortController y epoch/reset de sesión. Los focales frontend sumaron81 casos en9 archivos del alcance y la suite web global pasó tras este cambio. Las correcciones finales de impresión afectan sólo @media print y motivaron nueva revisión de PDFs/build.

## Navegador realmente ejecutado

Microsoft Edge headless, perfil temporal propio, puerto CDP dinámico leído de DevToolsActivePort de ese perfil; sin sesión personal. Harness5199/5198 con respuestas exclusivamente sintéticas, sin ASP.NET/SQL/upstream. Rutas mutantes contables405 y rutas no simuladas501. [Driver](accounting-read-browser-check.mjs), [20 escenarios](../evidence/accounting-read-ui-2026-10-23.json), [revalidación de impresión](../evidence/accounting-read-print-ui-2026-10-23.json).

| Caso | Tamaños reales | Resultado |
| --- | --- | --- |
| Consulta completa | 390×844,768×1024,1440×900 | Sin desbordamiento horizontal de página; tablas anchas dentro de regiones desplazables. |
| Abrir detalle con advertencias, concepto/referencia largos y cuenta ausente | Los tres tamaños | Diálogo dentro del viewport; no se ocultan líneas ni diferencias; scroll interno conserva acceso al contenido. |
| Segunda página de historial | 1440×900 | Página2 de2 y solicitudpage2; no vuelve a paginar renglones de un asiento. |
| Usuario sólo600 / sólo631 | 1440×900 | Sólo solicita catalog/fiscal-closes respectivamente, sin consultar otras secciones. |
| Vacío/error/carga/contrato numérico inválido | 1440×900 | Mensajes y recuperación; no se convierten valores inválidos a0/NaN aparentes. |
| Rango invertido al pulsar Consultar | 390×844 | Alerta y cero GET nuevos; conserva filtros y muestra rango previamente aplicado como tal. |
| Detalle409 | 390×844 | Error explícito dentro del diálogo, sin fabricar un documento vacío. |
| Reportes651/654 con permisos propios | 1440×1000 | Usa únicamente GET reports correspondiente; muestra preparación, advertencias y revisión antes de imprimir. |
| Reporte demasiado grande | 1440×1000 | Error y botón Imprimir deshabilitado. |
| URL de impresión con sólo Consultar sin Imprimir | 1440×1000 | Acceso denegado y cero solicitudes de reporte. |
| Usuario sólo654+Imprimir en /contabilidad | 1440×1000 | Ve Reportes sin cargar catálogo/tipos/historial/cierres. |

Capturas revisadas: [escritorio](../evidence/qa-accounting-read-1440x900.png), [historial móvil](../evidence/qa-accounting-read-history-390x844.png), [detalle móvil](../evidence/qa-accounting-read-detail-390x844.png), [rango inválido](../evidence/qa-accounting-read-invalid-range-mobile.png). No hay filas reales en imágenes.

## Impresión/PDF: defecto, corrección y revalidación

Se generaron dos PDFs sintéticos con Page.printToPDF y CSS de página Letter. Se renderizaron con PyMuPDF y se inspeccionaron todos los PNG finales; el entorno no dispone de Poppler en PATH. [Metadatos de render](../evidence/accounting-read-pdf-validation-2026-10-23.json).

Incidencia media QA-ACC-READ-01: el fondo/min-height del app-shell pintaba el papel de gris y el caso de dos entradas dejaba sólo los totales en página2. Se corrigió únicamente CSS de impresión, con fondo blanco y altura automática limitados a páginas contables, y espacios/tipografía compactos legibles. Después se repitió sólo impresión con --print-only (dos casos) y el build. Catálogo final:1 página Letter horizontal; diario final:1 página Letter vertical en el fixture de dos entradas. Sin chrome de navegación, texto cortado ni totales huérfanos. Los reportes con más contenido pueden ocupar más páginas; las tablas repiten thead y evitan cortar renglones.

No se redujeron importes ni se eliminaron advertencias para conseguir el ajuste. No se invocó diálogo de impresión del usuario, ni impresión física. Los PDFs son evidencia QA, no documentos contables de la empresa.

## Hallazgos de datos y límites abiertos

[Calidad agregada](../evidence/accounting-data-quality-2026-10-23.json): veinte cabeceras activas de duke (nulo0,estreg0 y con líneas) no coinciden con sus sumas; ninguna se modificó. Duke2 tiene diecisiete códigos de tipo duplicados y ningún período en la lectura actual. La consulta protege identidad y presenta advertencias; no realiza limpieza ni crea períodos.

El cierre fiscal acumula hasta fecha final sin límite inferior y tiene otros límites descritos en [contratos SQL](../accounting-sql-contracts.md); no se ejecutó. Cambio de cuentas referencia dos tablas ausentes, que no se crean. Fuentes de formularios no localizadas, motor profundo REA no configurado y contenido FoxPro del ejecutable no recuperado: siguen pendientes las reglas de mantenimiento, creación/edición/anulación manual completa, cierre mensual, posteo inicial, pase y saldos externos de balanza/mayor/actividad/estados. Los endpoints históricos POST existen pero no se ampliaron ni se expusieron como nuevos flujos operativos certificados.

Ningún resultado de esta entrega certifica toda la contabilidad legacy, escrituras SQL, concurrencia real de guardado ni equivalencia de cierres. Sí acredita las consultas/reportes y su interfaz especificados, con pruebas sintéticas y lecturas SQL reales separadas.
