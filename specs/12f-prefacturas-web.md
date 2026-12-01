# Trazabilidad de prefacturas creadas desde la web

Fecha: 2026-10-30. Estado: implementado y validado en Development; script de producción entregable para ejecución del usuario. Referencias: [ciclo de vida](12c-cierre-prefacturas.md), [inventario de migración](migration/README.md), [investigación actual](migration/evidence/prefacturas-web-investigation-2026-10-30.md).

## Objetivo y autorización

Identificar cada alta de prefactura realizada mediante DukeERP Web, su numeración, usuario creador y fecha. El usuario solicitó implementar el cambio y entregar un script para crear la tabla en producción. Esta autorización es una excepción limitada a la tabla nueva `dbo.PrefacturasWeb` y sus claves/índices propios. No autoriza modificar tablas legacy, procedimientos, configuración de conexiones ni estructura ajena al seguimiento.

## Alcance confirmado

- El documento comercial y sus detalles siguen guardándose en `dbo.invdbfprefactura` y `dbo.invdbfdetprefactura`, con cálculos, permisos y numeración existentes.
- La web y la app móvil actualmente consumen el mismo POST; por eso la procedencia no puede deducirse del usuario compartido ni recuperarse retrospectivamente con certeza.
- El usuario viene de `ClaimTypes.NameIdentifier` mediante `IOperationalContextAccessor`; no se admite un usuario creador enviado en el cuerpo.
- El guardado actual ya contiene una transacción y el bloqueo `DukeERP:invdbfprefactura:write`. El seguimiento debe insertarse dentro de esa misma transacción, antes del commit.
- No se cambia el flujo de edición, cierre, anulación o facturación. Estos procesos no insertan eventos de creación ni reemplazan al creador original.

## Contrato de persistencia

Crear `dbo.PrefacturasWeb` en la misma base de datos empresarial que contiene las prefacturas:

| Columna | Tipo | Regla |
| --- | --- | --- |
| `Id` | `bigint IDENTITY` | Clave primaria del evento de creación. |
| `Empresa` | `sysname` | `DB_NAME()` resuelto por SQL Server; identifica la base empresarial, no la razón social ni una cabecera cliente. |
| `NumeroPrefactura` | `int` | Número generado por el guardado existente. |
| `UsuarioCreador` | `int` | Código positivo de usuario autenticado, igual al `codusu` del encabezado. |
| `FechaCreacionUtc` | `datetime2(3)` | Hora UTC del servidor con `SYSUTCDATETIME()`. |

Índice de consulta no único por empresa/número; puede añadirse un índice propio por fecha/usuario para el reporte. No se modifica ningún índice legacy. No hay FK hacia prefacturas ni empleados: los objetos legacy no exponen claves candidatas adecuadas y el seguimiento conserva eventos aunque se elimine un documento. No se establece unicidad empresa/número: la numeración existente usa `MAX(numfac)+1` y podría reutilizar el número si el mayor documento desaparece. `Id` distingue esos eventos.

El script debe ser repetible sin borrar datos, comprobar que un objeto existente tenga el contrato esperado y detenerse con explicación ante incompatibilidad. No incorpora credenciales ni una base de producción fija. El operador lo ejecuta en la base empresarial seleccionada antes de desplegar API y web. No se rellena con prefacturas históricas de procedencia desconocida.

## API y frontend

- Nuevo `POST /api/pre-invoices/web`, con la misma autorización `Capability.Crear` y el mismo cuerpo `CreatePreInvoiceCommand` y respuesta `PreInvoiceDto` del alta actual.
- El controlador elige `CreateFromWebAsync`; la procedencia no depende de campos `source`, usuario o empresa del JSON ni de `User-Agent`.
- `POST /api/pre-invoices` conserva el contrato actual y no registra seguimiento web. La app móvil permanece en esa ruta.
- Ambos métodos reutilizan un único núcleo de guardado y validación. Para el alta web se exige usuario positivo; un usuario inválido devuelve HTTP 400 con código `PreInvoice.InvalidCreator` antes de abrir la conexión. La fecha y empresa se resuelven en el servidor.
- Solo la función de alta de prefacturas de React cambia a la nueva ruta. No se añaden campos o pasos al formulario y se conservan los estados de error/guardado y los datos ante fallo.
- Si falta la tabla o falla el seguimiento, falla el alta completa y se revierte encabezado y detalles. Nunca se devuelve éxito de una prefactura web sin su seguimiento. La ausencia de tabla devuelve HTTP 503 con código `PreInvoice.WebTrackingUnavailable`, sin filtrar SQL ni secretos. Los demás errores conservan la gestión de errores existente y el rollback completo.
- Una ruta separada identifica el canal que usa el cliente oficial; no constituye prueba criptográfica de que un cliente autenticado sea un navegador. Cualquier cliente autorizado podría invocar esa ruta explícitamente.

## Consulta y limitaciones

El script o documentación entregará una consulta por fecha, usuario y número sobre `dbo.PrefacturasWeb`, con `LEFT JOIN dbo.nomdbfempleados` para mostrar el nombre cuando exista. La existencia de un evento identifica una creación web desde la activación de esta versión. Dado el posible reciclaje de numeración, un JOIN posterior por número no debe presentarse como identificación inequívoca del documento actual; el registro contiene el evento, usuario y fecha originales. Esta fase no agrega una pantalla o reporte nuevo salvo acuerdo posterior.

No se implementa idempotencia duradera de solicitudes HTTP, recuperación de borradores ni trabajo sin conexión. El bloqueo y las defensas de doble envío actuales se conservan; una petición nueva después de una respuesta perdida todavía puede generar otra prefactura.

## Aceptación y QA

1. Alta web válida: conserva encabezado, detalles y un evento con mismo número, usuario de sesión, base efectiva y hora UTC del servidor.
2. Alta móvil/ruta original: conserva comportamiento y no inserta eventos web.
3. Intentos de enviar usuario/empresa/origen en JSON no cambian los valores auditados elegidos por el servidor.
4. Validación o permisos fallidos no guardan documentos ni seguimiento.
5. Error o ausencia de tabla de seguimiento produce rollback completo, respuesta fallida y formulario conservado.
6. Editar/cerrar/facturar conserva el evento y su creador; no agrega otro evento.
7. Numeración potencialmente repetida en momentos distintos no queda bloqueada por un índice único del seguimiento.
8. Script repetido conserva tabla/datos; objeto incompatible falla explícitamente; no altera objetos legacy.
9. Ejecutar `npm run test`, `npm run build` y `npm run lint:web`; registrar resultados reales, alcance de dobles y SQL/UI efectivamente probado.

## Evidencia y puntos pendientes

Confirmado durante la investigación por MCP y consulta directa Development: servidor `L`, base `duke`, objetos y tipos de claves, ausencia inicial de la nueva tabla y de triggers directos en encabezado/detalle. REA confirma identidad del ejecutable legacy con el mismo hash previo, sin ejecutar el sistema ni probar sus reglas runtime. El cambio de procedencia es una regla nueva solicitada por el usuario, no una regla heredada deducida.

Validación completada: script de creación ejecutado dos veces en Development, consulta SQL entregada ejecutada correctamente, prueba real de alta/edición/alta genérica y limpieza aprobada, 469 pruebas backend y 321 frontend aprobadas, 10 pruebas optativas omitidas en la suite ordinaria, compilación y lint correctos. Los errores y rollback se verificaron también con la frontera ADO.NET en memoria; no se provocaron fallos estructurales en SQL real. Ver [QA y límites](migration/qa/prefacturas-web-validation.md).

Producción queda bajo ejecución del usuario con [el script y las instrucciones](../sql/pre-invoices/README.md); no se afirma despliegue ni creación en producción. El cliente web y la API deben actualizarse después de instalar la tabla.
