# Cobertura backend para la migración

Fecha: 2026-10-16. Responsable: agente backend. Estado: diagnóstico estático; pendiente de especificación compartida y contraste REA/SQL vigente.

Se leyeron `AGENTS.md` y `.editorconfig`; no se encontraron instrucciones anidadas para API, Application, Domain, Infrastructure o tests. No se modificó código funcional ni se ejecutaron escrituras de negocio. Este documento describe lo que hace el código actual, no certifica equivalencia con el legacy. El coordinador de investigación conserva la responsabilidad de verificar REA, conexión/base y contratos SQL. La restricción vigente del usuario prohíbe modificar cualquier base: solo lectura y reutilización de objetos existentes, sin DDL/DML, ejecución de procedimientos mutantes, migraciones ni pruebas de escritura aunque usen rollback.

Comprobación propia de MCP: `probar_conexion_sql(Duke)` confirmó base `duke`; `listar_funciones(Duke)` devolvió una lista vacía y `describir_funcion(Duke,dbo,fun_gen_obtener_estatus_periodo_contable)` devolvió error genérico. El coordinador informa que una lectura directa de su instancia sí encuentra la función: se registra una discrepancia de destino/catálogo pendiente de resolver, no una dependencia inexistente. No se debe trasladar evidencia de una conexión a otra por coincidir el nombre de base.

## Estructura y componentes reutilizables

| Capa | Evidencia en el repositorio | Cobertura confirmada por lectura |
| --- | --- | --- |
| Domain | `src/Domain/DukeERP.Domain/Modules/Platform`, `Common/Results`, `Common/Errors` | Contexto, capacidades, resultados y errores tipados. No hay módulo Domain específico de pedidos/cotizaciones. |
| Application | `src/Application/DukeERP.Application/Modules/SalesOrders`, `Modules/Quotes` | Interfaces `ISalesOrderService`/`IQuoteService`, comandos, DTO y errores. |
| Infrastructure | `src/Infrastructure/DukeERP.Infrastructure/Modules/SalesOrders/SalesOrderService.cs`, `Modules/Quotes/QuoteService.cs` | Consultas, reglas de cálculo/validación, serialización XML y persistencia. Las reglas comerciales actuales residen principalmente aquí. |
| API | `src/Presentation/Api/DukeERP.Api/Controllers/SalesOrdersController.cs`, `QuotesController.cs` | Contratos MVC existentes para registrar, consultar, modificar, anular e imprimir. |
| Composición | `src/Presentation/Api/DukeERP.Api/Program.cs` | Registro de servicios scoped; Dapper 2.1.79, SqlClient 7.0.2, .NET 10; OpenAPI/Scalar, ProblemDetails, cancelación SQL y logging Serilog. |
| Persistencia compartida | `src/Infrastructure/DukeERP.Infrastructure/Persistence/SqlConnectionFactory.cs`, `SqlApplicationLock.cs`, `LegacyProcResult.cs` | Conexiones, bloqueo SQL de sesión/transacción y lectura de retornos legacy. |
| Catálogos | `Controllers/CustomersController.cs`, `InventoryController.cs`, `WhereHouseController.cs`, `PlatformController.cs` | Clientes/alta contextual, productos, almacenes, plataforma. Rutas y errores heterogéneos; permisos propios de cada catálogo. |
| Procesos relacionados | `Controllers/PreInvoicesController.cs`, `InvoicesController.cs`, `OrdersController.cs` | Prefactura y factura ya presentes. `api/orders` consulta prefacturas: no debe confundirse con `api/sales-orders`. |

Las referencias de proyectos mantienen Application → Domain, Infrastructure → Application/Domain y API → Application/Infrastructure/Domain. Reutilizar estas piezas evita crear una segunda arquitectura. Cualquier traslado de reglas a Domain/Application deberá justificarse por la especificación y conservar resultados verificados.

## Contratos HTTP actuales

| Operación | Pedidos | Cotizaciones | Permiso actual |
| --- | --- | --- | --- |
| Historial | `GET /api/sales-orders?search&customerId&page&pageSize` | `GET /api/quotes?search&page&pageSize` | 116 / 35, Consultar |
| Número propuesto | `GET /api/sales-orders/next-number` | `GET /api/quotes/next-number` | 11 / 10, Consultar |
| Formatos | `GET /api/sales-orders/formats` | `GET /api/quotes/formats` | 11 / 10, Consultar |
| Buscar cliente específico | `GET /api/sales-orders/customers?search&searchBy&page&pageSize` | No hay ruta equivalente propia | 11, Consultar |
| Detalle | `GET /api/sales-orders/{number}` | `GET /api/quotes/{number}` | 116 / 35, Consultar |
| Crear | `POST /api/sales-orders` | `POST /api/quotes` | 11 / 10, Crear |
| Modificar | `PUT /api/sales-orders/{number}` | `PUT /api/quotes/{number}` | 11 / 10, Modificar |
| Anular | `POST /api/sales-orders/{number}/cancel` | `POST /api/quotes/{number}/cancel` | 116 / 35, Cancelar |
| Datos para imprimir | `GET /api/sales-orders/{number}/print` | `GET /api/quotes/{number}/print` | 116 / 35, Imprimir |

Los códigos son metadatos encontrados en el código, todavía no una certificación de su correspondencia con menús/permisos legacy. `RequireAccessAttribute` exige además Consultar para cualquier capacidad. La acción print delega directamente al detalle y devuelve el DTO, no un reporte renderizado ni el formato binario de Crystal Reports.

Ambos comandos Save reciben `date?`, `reference`, `customerId`, `customerName?`, `conditionId`, `comment` y `lines[{productId,quantity,unitPrice,discountPercent}]`. El backend obtiene vendedor, unidad, costo e indicadores tributarios de los catálogos; no confía en totales enviados por el cliente. Pedidos conserva además la ruta del cliente. Los DTO incluyen totales, estado, factura asociada, `isEditable`, cabecera y líneas. La propiedad `Amount` de línea representa `monimp` (base), no el total final.

Paginación: página mínima 1 y tamaño entre 1 y 100. Historial de pedidos admite filtro por cliente; cotizaciones no tiene ese filtro. Ambos números propuestos leen una secuencia sin incrementarla: son una vista previa, no una reserva.

Errores de módulo usan `Common/ErrorResults.cs`: validación 400, no encontrado 404, conflicto 409 y fallo de procedimiento 500; 401/403 corresponden a sesión/permisos. El manejador global clasifica errores de conexión/SQL como 503. `ProblemDetails` incluye `title` con código y `traceId`; el middleware de acceso agrega además `code`. Los errores de otros catálogos no son uniformes y deben normalizarse en el consumidor o especificarse sin presumir un único contrato.

## Persistencia encontrada en el código

| Proceso | Implementación actual | Pendiente de revalidación SQL/REA |
| --- | --- | --- |
| Pedido alta/modificación | `SalesOrderService.SaveAsync`: lock de sesión `DukeERP:invdbfpedidos:write`, validación/referencias, XML y `dbo.pa_inv_pedidos` con INSERTAR/MODIFICAR. | Definición, parámetros, XML, transacción, errores, secuencia 9 y efectos reales del SP. |
| Pedido anulación | Mismo lock, consulta de editabilidad, `dbo.pa_inv_pedidos_cancelacion`, motivo 1–100. | Período, permisos de fechas anteriores y auditoría que los comentarios atribuyen al SP. |
| Cotización alta | Transacción .NET ReadCommitted, applock transaccional, `dbo.pa_gen_genera_secuencia`, INSERT directo a cabecera y detalle. | El comentario afirma que el SP de alta omite columnas NOT NULL; comprobar definición y restricciones actuales antes de conservar esta excepción. Secuencia 4, sucursal de secuencia 1. |
| Cotización modificación | Lock de sesión, comprobación de estado y `dbo.pa_inv_cotizaciones` con MODIFICAR. | Campos reemplazados, compatibilidad con INSERT directo y otros escritores. |
| Cotización anulación | Consulta de `numfac`, luego `dbo.pa_inv_cotizaciones_cancelacion`; no adquiere el applock de Create/Update. | Posible carrera frente a modificación/facturación y garantías internas del SP. |
| Historial/detalle | Tablas base de pedidos/cotizaciones y sus detalles. Historial usa NOLOCK. | Unicidad, consistencia de lectura, alcance por empresa/sucursal y duplicados existentes. |

Dependencias SQL referenciadas, sin afirmar que se inspeccionaron en esta revisión: `dbo.invdbfpedidos`, `invdbfdetpedidos`, `invdbfcotizaciones`, `invdbfdetcotizaciones`, `Invdbfsecuencias`, `invdbfreportes`, `nomdbfempleados`; en `Duke_Comun.dbo`, `cxcdbfclientes`, `cxcdbfcondiciones`, `cxcdbfciudades`, `cxcdbfrutas`, `InvdbfProductos` e `invdbfunidades`. SP: `pa_inv_pedidos`, `pa_inv_pedidos_cancelacion`, `pa_inv_cotizaciones`, `pa_inv_cotizaciones_cancelacion`, `pa_gen_genera_secuencia`. Facturación es dependencia por verificar: los comentarios atribuyen a `pa_inv_factura` el llenado de `estped`/`numfac`.

## Reglas actuales y discrepancias para investigación

Confirmado en implementación: precio considerado con ITBIS incluido; tasa fija 18%; exención por producto/cliente; redondeo monetario a 2 decimales AwayFromZero; descuento sobre base; vencimiento por días de condición no negativos; tipo contado/crédito según días. Producto único por documento; cantidad > 0; precio >= 0; descuento de 0 a 100; cliente, condición y vendedor válidos. Referencia hasta 15 y comentario hasta 200. Pedidos valida nombre hasta 100; verificar paridad exacta con cotizaciones y columnas reales.

| ID | Hallazgo confirmado en código | Impacto o duda pendiente |
| --- | --- | --- |
| B-01 | Pedido calcula ITBIS como bruto descontado menos base descontada; cotización usa `Round((base-descuento)*0.18)`. | Con 1 × 395 gravado sin descuento: pedido 395.00 y cotización 395.01. Los tests existentes no cubren ese precio para cotización. Resolver contra evidencia vigente antes de cambiar la regla. |
| B-02 | XML de ambos serializa `Canven` con formato monetario de 2 decimales; el comando acepta decimal sin escala explícita. Alta de cotización inserta cantidad decimal directamente. | Para cantidad 0.125 el cálculo usa tres decimales y el XML envía 0.13. Verificar escala de negocio y SQL; alta y modificación pueden diferir. |
| B-03 | Save no tiene clave de idempotencia ni token de versión; los locks serializan operaciones, no identifican reintentos. | Doble POST o reintento tras respuesta perdida puede crear documentos distintos; edición simultánea puede sobrescribir. Definir contrato y estrategia sin alterar datos legacy de forma improvisada. |
| B-04 | Locks son convenciones de DukeERP; no demuestran que el legacy use el mismo recurso. | No garantizan exclusión con aplicación original ni con facturación. Comprobar SP, índices y transacciones. |
| B-05 | Detalle, estado e historial filtran por número sin sucursal; contexto toma sucursal/terminal de cabeceras y servicios convierten sucursal inválida a 1. | Confirmar numeración global/por sucursal y autorización de contexto. Un fallback no prueba pertenencia ni aislamiento. |
| B-06 | Anulación de cotización no participa en el bloqueo compartido del módulo. | Confirmar carreras y estado interno del SP antes de definir corrección. |
| B-07 | Consultas de impresión traen datos actuales de catálogos para algunos campos. | Confirmar si impresión debe conservar instantánea histórica del cliente/producto/formato. |
| B-08 | Tasa 18%, moneda 1, Norma0707 y gravamen especial 0 están fijados en cotización; XML de pedido fija conversiones 1 y entregado 0. | Confirmar ámbito comercial permitido y documentar capacidades aún no migradas. |
| B-09 | No hay contrato dedicado de conversión pedido/cotización a factura en estos dos servicios. | La existencia de facturación general no demuestra conversión completa. Verificar flujo, referencias y efectos antes de ampliarlo. |

## Autenticación y contexto reutilizables

`Program.cs` configura cookie `DukeERP.Session` HttpOnly, SameSite Lax, 8 horas, sin renovación deslizante; TLS depende del entorno/configuración. Antiforgery usa `X-Duke-CSRF`. `Modules/Security/DukeCookieEvents.cs` revalida cuenta, bloqueo/inactividad y versión de seguridad en cada solicitud. `AccessMiddleware.cs` requiere metadatos explícitos, permisos actualizados y valida antiforgery en operaciones mutantes. `AuthenticatedActorFilter.cs` reemplaza campos de auditoría reconocidos por el usuario autenticado.

`Modules/Platform/OperationalContextAccessor.cs` obtiene usuario de claims, sucursal y terminal de cabeceras; devuelve contexto `Validado=false`. No se demostró validación de pertenencia de sucursal/empresa en los servicios analizados. No leer ni copiar configuraciones sensibles para resolver esta duda; investigación debe verificar alias/base sin revelar secretos.

## Cobertura automatizada disponible y brechas

`tests/Presentation/Api/DukeERP.Api.IntegrationTests` usa xUnit y `WebApplicationFactory<Program>` sobre .NET 10. `SalesOrderCalculationTests.cs` cubre cálculo, exenciones, vencimiento, XML, validación y filtros; `QuoteCalculationTests.cs` cubre cálculo, exenciones, totales y XML. Son pruebas de funciones internas: sus comentarios sobre casos reales no equivalen a verificación vigente del legacy. `ControllersContractTests.cs` verifica exposición de rutas; `AuthenticationTests.cs` cubre sesión, permisos, CSRF y revocación con repositorios sustitutos. Hay pruebas SQL de solo lectura para otros módulos, pero no se encontró archivo equivalente de pedidos/cotizaciones.

Faltan evidencias automatizadas específicas de: persistencia transaccional y rollback; cancelación repetida; concurrencia con legacy/factura; reintento de POST; aislamiento entre sucursales; edición simultánea; tres o más decimales de cantidad; regla tributaria divergente; matriz de permisos por acción de ambos módulos; y reproducción del formato impreso. Con la restricción vigente están prohibidas las pruebas de escritura contra cualquier base, incluido rollback. Usar dobles en memoria y lectura de metadatos; consignar que no prueban efectos reales de persistencia.

La ejecución consolidada de `npm run test`, `npm run build` y `npm run lint:web` se coordina con QA para evitar procesos simultáneos que escriban los mismos directorios de salida. Este diagnóstico no registra resultados de ejecución de esas comprobaciones.

## Handoff requerido

Antes de implementación, investigación debe cerrar B-01/B-02, contratos de procedimientos y restricciones vigentes; precisar alcance de sucursales, precios, descuentos, impuestos, unidades, estados y conversión; y clasificar B-03 a B-09 con criterios de aceptación. Backend podrá reutilizar las interfaces y rutas existentes o proponer cambios compatibles documentados. Frontend y QA deberán recibir contratos definitivos, códigos de error, estados editables, necesidades de contexto y mecanismo acordado contra duplicados/concurrencia.

Antecedentes leídos: `specs/12b-pedidos.md` y `specs/12-ventas-facturacion.md`. La segunda propone rutas y Orval que difieren del proyecto actual; prevalecen `AGENTS.md`, código vigente y futura especificación compartida. El estado «Implementada» de una especificación anterior no elimina los pendientes aquí registrados.

## Implementación acotada fase 1A

Tras leer el inventario y `orders-quotes-spec.md`, se implementó exclusivamente el alcance autorizado:

- `SalesOrderService.Validate` y `QuoteService.Validate` rechazan cantidad, precio y porcentaje que no sean iguales a su representación a dos decimales. La comparación es numérica: `0.1200` es válido y `0.125` se rechaza antes de abrir conexión. No se redondean entradas silenciosamente ni se modifican fórmulas tributarias o cotas anteriores. `InvalidLine` conserva su código y HTTP 400, con descripción que explica los dos decimales.
- `QuoteService.CancelAsync` toma el mismo applock de sesión que Update, lee `nulo` y `numfac` dentro de la sección protegida, devuelve `NotEditable` para anulada/facturada y libera en `finally` con `CancellationToken.None`. Conserva el procedimiento, parámetros y su responsabilidad sobre validaciones contables/auditoría. No se ejecutó contra SQL Server.
- `PreInvoiceLifecycleTests` corrige su doble: la consulta de cliente requiere cinco columnas del constructor `InvoiceCustomerRow`; antes era interceptada por la respuesta genérica de prefactura que contenía más columnas. Se agregó la respuesta específica antes del matcher genérico. No se cambió facturación productiva.
- El fixture de conversión a crédito usa cliente sintético identificado 2, coherente entre prefactura y consulta; el 1 representa al provisional y las reglas existentes rechazan crédito para ese cliente. Se corrigieron datos de prueba, no esa regla.
- `SalesDocumentPrecisionTests` ejercita Create/Update de ambos servicios con una fábrica que nunca conecta, incluyendo cantidades/precios/porcentajes de escala excesiva, valores exactos, ceros y ceros decimales finales. `QuoteCancellationTests` usa un proveedor ADO.NET enteramente en memoria para comprobar orden, parámetros, liberación en rechazo/error/cancelación y exclusión frente a Update concurrente. No sustituye pruebas de persistencia real ni demuestra coordinación con legacy.

Consulta MCP previa al cambio SQL en código: `probar_conexion_sql(Duke)` confirmó `duke`; `describir_tabla` confirmó `nulo`, `numfac` y escala 2 de detalles de pedidos/cotizaciones. `describir_procedimiento` continuó fallando; se consultaron las definiciones directas ya exportadas en `evidence/duke-order-quote-definitions.json`. El guard de estado reutiliza la consulta que ya usa Update, sin crear objetos SQL. Contratos ratificados y comunicados a frontend: mismos endpoints/cuerpos/DTO; 400 InvalidLine por precisión y 409 Quote.NotEditable para terminales.

B-02 queda corregido para nuevas solicitudes web válidas a escala 2; B-06 queda corregido entre escritores que comparten el applock. B-01 y B-03/B-04/B-05/B-07/B-08/B-09 siguen pendientes de fase 1B. Riesgo adicional B-10: las cotas individuales previas permiten combinar cantidad y precio cuyo producto exceda el rango numeric(18,2); no se amplió alcance ni se cambió esta validación en 1A. No presentar la fase 1A como equivalencia comercial completa.

Validación backend focal completada: `dotnet test tests/Presentation/Api/DukeERP.Api.IntegrationTests/DukeERP.Api.IntegrationTests.csproj --no-restore --filter "FullyQualifiedName~SalesDocumentPrecisionTests|FullyQualifiedName~QuoteCancellationTests|FullyQualifiedName~SalesOrderCalculationTests|FullyQualifiedName~QuoteCalculationTests|FullyQualifiedName~PreInvoiceLifecycleTests"`: **65 correctas, 0 fallidas, 0 omitidas**, sin SQL real. QA recibe la ejecución consolidada de test/build/lint y la validación de navegador.
