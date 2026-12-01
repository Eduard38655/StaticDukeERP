# Cierre de prefacturas

Implementado: cierre manual que bloquea la captura y permite facturar una sola vez con los datos guardados. Al generar una factura, incluso a crédito, el vínculo `factura` bloquea la prefactura inmediatamente.

- `POST /api/pre-invoices/{number}/close` requiere `Modificar` y devuelve el documento actualizado. Repetir el cierre conserva el usuario original.
- `status`: `open`, `closed`, `invoiced`, `canceled`. `isEditable` exige abierta; `canInvoice` permite abierta o cerrada sin factura y sin anulación.
- `cierre` conserva el formato legacy: cero significa abierto; el cierre guarda el código positivo del usuario operativo. Los valores históricos coinciden con empleados; no hay definición SQL que documente esta semántica.
- Edición, cierre y ambas rutas de facturación comparten `DukeERP:invdbfprefactura:write`. Los números duplicados se rechazan antes de escribir.
- En Prefactura, el botón «Cerrar prefactura» bloquea agregar, editar y guardar; la lista deja de permitir seleccionar documentos cerrados, facturados o anulados, y abrir por número aplica el mismo control. El cierre limpia la captura y deja la pantalla lista para otra prefactura; conserva solo la confirmación del cierre.
- En Factura se pueden seleccionar abiertas y cerradas pendientes; las facturadas se abren solo para consulta y las anuladas no se pueden seleccionar. Las pendientes muestran «Activa para facturar», incluidas las cerradas. Al facturar se conserva el documento en modo consulta, sin captura ni pagos ni procesamiento habilitado.
- Las cerradas se facturan mediante `POST /api/invoices/from-pre-invoice`. La facturación directa las rechaza para impedir sustituir sus datos por el cuerpo de una petición.
- Se conserva `pa_inv_ventas_villa_lubri`: marca `factura` dentro de su propia transacción. No se agrega una transacción exterior ni una escritura posterior al COMMIT.
- Sin nuevas columnas, cambios de procedimientos, reparaciones históricas ni reapertura.

La conexión `Duke` y las columnas se verificaron con MCPConnectionSql; su listado de procedimientos estaba vacío, por lo que la definición y las dependencias se consultaron directamente en SQL Server en modo de solo lectura.

Las pruebas de ciclo de vida ejecutan los servicios reales sobre un adaptador ADO.NET en memoria: cierre, repetición, rollback, bloqueo de edición, facturación a crédito, errores de pago y procedimiento, duplicados y concurrencia. La prueba SQL opcional usa `DUKEERP_SQL_READONLY_CONNECTION` y solo consulta datos.
