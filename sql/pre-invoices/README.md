# Prefacturas creadas desde la web

La tabla `dbo.PrefacturasWeb` conserva un evento por alta desde DukeERP Web: empresa (nombre de la base), número, usuario creador y fecha UTC. No duplica el documento comercial ni clasifica datos anteriores a la activación.

## Publicación

1. En SSMS, selecciona la misma base empresarial que usa la conexión `Duke` de la API y que contiene `dbo.invdbfprefactura`.
2. Ejecuta [01-create-web-tracking.sql](01-create-web-tracking.sql) con una cuenta autorizada para crear la tabla y sus índices. El script muestra la base y confirma el contrato. Se puede repetir y conserva los datos; ante una estructura incompatible, se detiene sin repararla.
3. Verifica que la cuenta de ejecución de la API pueda insertar en la nueva tabla. Si no hereda ese permiso de su rol, el administrador debe conceder `INSERT` únicamente sobre `dbo.PrefacturasWeb` al principal real de la API. El script no crea usuarios ni cambia permisos generales.
4. Publica primero la API y después la web de esta versión. Un cliente web anterior todavía usa la ruta antigua y sus altas no quedan identificadas como web.
5. Crea una prefactura identificable desde la web y comprueba su número y usuario mediante la consulta siguiente. Editarla o cerrarla no debe crear otro evento. La app móvil mantiene su ruta y no genera eventos web.

La API no crea la tabla automáticamente. Si no está instalada, el alta web devuelve `PreInvoice.WebTrackingUnavailable` (HTTP 503). Cualquier fallo de seguimiento revierte también el encabezado y los detalles. La numeración comercial no cambia.

## Consulta

Puedes ejecutar directamente [02-query-web-tracking.sql](02-query-web-tracking.sql) para filtrar los eventos por número, usuario y rango de fechas. Esta consulta devuelve los códigos originales sin depender de que siga existiendo la ficha del usuario.

Las fechas del filtro están expresadas en UTC. En República Dominicana, 00:00 local corresponde a 04:00 UTC; usa el día final exclusivo para incluir el período completo. Deja los filtros en `NULL` para consultar todos los registros.

```sql
DECLARE @DesdeUtc datetime2(3) = NULL;
DECLARE @HastaUtc datetime2(3) = NULL;
DECLARE @Usuario int = NULL;
DECLARE @Numero int = NULL;

SELECT w.Id, w.Empresa, w.NumeroPrefactura, w.UsuarioCreador,
       LTRIM(RTRIM(e.NomEmp)) AS NombreUsuario,
       w.FechaCreacionUtc
FROM dbo.PrefacturasWeb AS w
LEFT JOIN dbo.nomdbfempleados AS e ON e.CodEmp = w.UsuarioCreador
WHERE (@DesdeUtc IS NULL OR w.FechaCreacionUtc >= @DesdeUtc)
  AND (@HastaUtc IS NULL OR w.FechaCreacionUtc < @HastaUtc)
  AND (@Usuario IS NULL OR w.UsuarioCreador = @Usuario)
  AND (@Numero IS NULL OR w.NumeroPrefactura = @Numero)
ORDER BY w.FechaCreacionUtc DESC, w.Id DESC;
```

`Id` identifica el evento. Si el sistema comercial elimina una prefactura y reutiliza su número, pueden existir varios eventos con ese número; el seguimiento se conserva y no bloquea el consecutivo. Por esa razón, un enlace posterior por número al documento actual no demuestra que sea el mismo documento histórico.

La ruta dedicada identifica el canal del cliente oficial, no el dispositivo físico: cualquier cliente autenticado y autorizado podría invocar explícitamente esa ruta. No hay reconstrucción de procedencia histórica, pantalla nueva ni idempotencia duradera para reintentos HTTP después de una respuesta perdida.

Para revertir la publicación, restaura las versiones anteriores de API y web y conserva la tabla con sus eventos. No se proporciona un `DROP TABLE` que borre el seguimiento.

Contrato y resultados de validación: [SPEC 12f](../../specs/12f-prefacturas-web.md) y [QA](../../specs/migration/qa/prefacturas-web-validation.md).
