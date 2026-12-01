# QA de pantallas restantes del menú de inventario

Fecha: 2026-10-17. Rol: QA. Instrucciones leídas: `AGENTS.md` raíz y `src/Presentation/Web/AGENTS.md`. Referencias: [índice de migración](../README.md), [especificación vigente de consultas](../remaining-process-screens-spec.md), SPEC 11, SPEC 12a y SPEC 18. La prefactura queda fuera del alcance por instrucción expresa del usuario. Este plan no certifica todavía ninguna pantalla nueva.

## Alcance y evidencia inicial

La imagen del usuario identifica Devoluciones de Ventas, Ajustes de Inventario, Orden de Compras, Compras, Devoluciones de Compras, Inventario Inicial y Cuadre de Caja. Factura, cotizaciones y pedidos se conservan como regresión de navegación. La existencia de una opción no demuestra que sus reglas o persistencia estén verificadas.

| Pantalla | Estado confirmado por lectura del repositorio | Puerta de QA |
| --- | --- | --- |
| Devoluciones de ventas | Existen vista, API, SPEC 12a y pruebas de cálculo, XML, reglas y contratos web. | Revalidar acceso al menú y permisos; pruebas de escritura exclusivamente con dobles. |
| Ajustes de inventario | Existen módulo completo, API, SPEC 18 y pruebas de reglas, contratos y SQL optativo. | Revalidar menú y permisos; cancelación deshabilitada si el contrato existente no la soporta. |
| Orden de compras | SPEC 11 es borrador histórico; no prueba equivalencia operativa. | Nueva especificación y contrato comprobados antes de implementar operaciones. |
| Compras | Existen endpoints CxP de compras; no equivalen automáticamente al flujo de inventario de la imagen. | Identificar documento, clave y dependencias; no reutilizar un endpoint por coincidencia del nombre. |
| Devoluciones de compras | Incluida en borrador SPEC 11. | Verificar cabecera, detalle, saldo disponible y efectos antes de escrituras. |
| Inventario inicial | SPEC 18 lo excluye expresamente. | Especificación propia; no presentarlo como ajuste de entrada sin evidencia. |
| Cuadre de caja | Sin especificación vigente identificada en la primera revisión. | Distinguir consulta, cuadre, cierre y auditoría antes de habilitar acciones. |

Hallazgo confirmado por coordinación: la lista permitida del menú oculta módulos ya existentes. Una corrección de navegación debe conservar las restricciones de permisos y no modificar la prefactura.

La especificación vigente autoriza exclusivamente consultas navegables para los cinco módulos sin reglas completas. El alcance operativo de registrar, editar, anular o cerrar permanece pendiente de evidencia suficiente. Los permisos confirmados por investigación son 12 (órdenes), 13 (compras), 14 (devoluciones de compras), 15 (inventario inicial) y 101 (cuadre). Inventario inicial usa `Duke_comun`, cantidades a cuatro decimales y costos a seis. Cuadre muestra denominaciones, montos y diferencia guardados, sin ejecutar cierres ni recalcular movimientos abiertos.

## Entorno seguro y auditoría de pruebas

`npm run test` ejecuta secuencialmente `dotnet test DukeERP.slnx --no-restore` y Vitest. Los tests frontend de API usan Axios Mock Adapter. Las pruebas de autenticación sustituyen `IAuthenticationRepository` por memoria, incluidas auditoría, login, cambio de clave y revocación. Los otros tests de rutas usan solicitudes anónimas, rechazos previos a SQL y metadatos de endpoints. Los tests de ciclo de documentos usan conexiones en memoria o adaptadores que impiden abrir SQL.

Las clases SQL optativas dependen de `DUKEERP_SQL_READONLY_CONNECTION`. Algunas invocan servicios de cancelación para comprobar rechazos anticipados. No se habilitan en esta ejecución: una etiqueta de solo lectura no autoriza ejercer caminos mutantes contra una base real. Tampoco se autentica contra el API o el legacy real.

Comando de baseline seguro en PowerShell: `$env:DUKEERP_SQL_READONLY_CONNECTION=''; $env:ConnectionStrings__Duke=''; npm.cmd run test`. Sólo afecta al proceso de pruebas; no modifica archivos de configuración. No ejecutar test y build .NET simultáneamente porque comparten DLL de salida.

Existe un [harness de navegador](browser-harness.md), implementado en `mock-ui-server.mjs`, que sirve datos sintéticos en memoria y API local sin upstream SQL. Las rutas no simuladas devuelven 501. Se debe ampliar sólo con fixtures sintéticos del contrato final; nunca redirigir una ruta ausente al API real. No usar clientes o productos reales en capturas.

## Casos para consultas de los cinco módulos

| Caso | Procedimiento y resultado esperado | Evidencia requerida |
| --- | --- | --- |
| RC-01 Menú y ruta | Cada opción autorizada abre su pantalla; URL directa conserva ruta; no redirige a prefactura. | Fixture de sesión, ruta y encabezado visible. |
| RC-02 Permisos aislados | Probar consultar permitido/denegado para cada proceso; conceder uno no concede otros cuatro. API y navegación coinciden. | Tests de contrato y sesión sintética; 403 antes de consulta cuando no hay acceso. |
| RC-03 Sólo lectura | No mostrar acciones operativas sin implementación aprobada; el módulo nuevo no envía POST, PUT, PATCH ni DELETE comerciales. | Inspección de código y registro HTTP del harness. |
| RC-04 Listado | Lista con resultados, vacío, carga y error con reintento. Campos monetarios y estados coherentes con contrato. | Fixtures independientes por pantalla. |
| RC-05 Búsqueda/paginación | Buscar reinicia página; paginar conserva filtro; total y límites coinciden; respuesta antigua no reemplaza búsqueda reciente. | Respuestas retardadas y aserciones de parámetros. |
| RC-06 Detalle | Abrir sólo el documento seleccionado; ausencia devuelve 404 o estado equivalente; cabecera y líneas no se mezclan. | Claves verificadas y fixtures con coincidencias deliberadas. |
| RC-07 Claves ambiguas | Dos documentos con igual número externo y distinta clave interna/proveedor/sucursal no cruzan líneas. Si no existe relación verificable, el detalle permanece no disponible. | Contrato de identidad, SQL inspeccionado por backend y fixtures. |
| RC-08 Estados | Documento vigente y anulado se distinguen; fecha/motivo sólo si están expuestos y verificados. | Fixtures con estados reales del contrato, sin inferir transición. |
| RC-09 Números/fechas | Decimales, negativos históricos y nulos se muestran fieles; no se recalcula saldo histórico en la UI; fecha sin desplazamiento de día. | Tests de parseo/formato y ejemplos sintéticos. |
| RC-10 Dispositivos | Ejecutar a 390×844, 768×1024 y 1440×900. Acceso táctil, búsqueda, paginación y detalle legibles; sin desbordamiento horizontal de página. | Registrar tamaños efectivamente ejecutados y capturas sintéticas. |
| RC-11 Accesibilidad | Navegación por teclado; nombre accesible en acciones; error con alerta; foco de diálogo y retorno; SlimSelect para selecciones relacionales. | Inspección y reproducción con teclado. |
| RC-12 Regresión | Menú de factura, cotizaciones, pedidos, devoluciones y ajustes sigue accesible según permisos; prefactura conserva su ruta y código. | Diff acotado, pruebas existentes y rutas sintéticas. |

## Casos futuros de operación, pendientes de especificación

- Compras/órdenes: proveedor y unidades válidas, monedas/tasas, descuentos/impuestos/redondeo, correspondencia cabecera/detalle, estados y conversiones, inventario/CxP/contabilidad y numeración. Comparar con reglas y objetos verificados; no deducir fórmulas de documentos históricos aislados.
- Devoluciones: saldo por renglón, devoluciones parciales, productos repetidos en posiciones distintas, total de documento, nota de crédito y reversión. Rechazar cantidades excesivas, repetición y estados no autorizados.
- Inventario inicial: restricciones temporales, almacén, unidad/factor, costo, saldos previos, documento existente y efectos contables; no asumir equivalencia con ajuste.
- Cuadre: alcance usuario/caja/sucursal/turno/fecha, efectivo y demás medios, apertura/reapertura/cierre, diferencia y permisos. Ningún cálculo esencial se implementa mientras siga ambiguo.
- Todas las operaciones: antiforgery, contexto desde sesión, permisos por capacidad, fechas/períodos, concurrencia, doble envío, cancelación de petición, falla intermedia y conservación del borrador. Se validan con mocks/fakes, incluida atomicidad simulada; no prueban persistencia SQL real.

## Resultados de esta ejecución

Baseline automatizado seguro: `npm.cmd run test` terminó con código 0. Backend: 210 pruebas en total, 205 aprobadas y cinco SQL optativas omitidas; cero fallos, duración xUnit 1 min 55 s. Frontend: 22 archivos y 173 pruebas aprobadas, duración 26,46 s. Chrome DevTools MCP `list_pages` respondió correctamente en esta sesión.

La [validación final ejecutada](remaining-screens-validation.md) registra test/build/lint correctos, 235 pruebas backend aprobadas más seis SQL omitidas, 189 frontend aprobadas, cinco listados y detalles a 390×844/768×1024/1440×900, escenarios de filtros/errores/reintento y aislamiento de cinco permisos con datos sintéticos. Incluye la limitación de conexión Development y los criterios operativos aún pendientes. Las capturas antiguas no se usaron para acreditar esta fase.

No se modificó ni se modificará ninguna base de datos. Las indicaciones antiguas de SPEC 18 sobre aplicar scripts de cancelación y de SPEC 11 sobre contratos generados quedan subordinadas a `AGENTS.md` actual. No ejecutar scripts SQL ni activar cancelación como parte de QA.
