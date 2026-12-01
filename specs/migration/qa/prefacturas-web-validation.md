# Validación de trazabilidad de prefacturas web

Fecha: 2026-10-30. Referencias: [SPEC 12f](../../12f-prefacturas-web.md), [investigación SQL/REA](../evidence/prefacturas-web-investigation-2026-10-30.md).

## Alcance y revisión

Se revisaron el servicio compartido, la nueva ruta web, el cliente React, el script de instalación y las pruebas de autenticación y transacción. La creación web inserta su evento antes del commit en la misma transacción que el encabezado y los detalles. El usuario viene del contexto de sesión; la base y la fecha UTC se resuelven en SQL Server. La ruta genérica no consulta ni escribe el seguimiento. La edición conserva el evento original.

El script limita el DDL a `dbo.PrefacturasWeb` y sus restricciones/índice propios. No modifica objetos legacy. Su índice empresa/número no es único, para conservar eventos de números reutilizados. Comprueba el contrato existente y no intenta reparar objetos incompatibles. No reconstruye procedencia histórica.

No se encontraron defectos bloqueantes en el cambio. Las correcciones y ejecuciones posteriores se registran a continuación.

## Cobertura automatizada

| Caso | Evidencia prevista | Estado |
| --- | --- | --- |
| Alta web con documento y seguimiento en una transacción | `PreInvoiceWebTrackingTests` | Aprobada en filtro backend y suite global. |
| Ruta genérica sin dependencia de la tabla nueva | `PreInvoiceWebTrackingTests` | Aprobada en filtro backend y suite global. |
| Falta de tabla, usuario inválido y validaciones sin guardado parcial | `PreInvoiceWebTrackingTests` | Aprobada en filtro backend y suite global. |
| Rollback por error en detalle o seguimiento | `PreInvoiceWebTrackingTests` con frontera ADO.NET en memoria | Aprobada en filtro backend y suite global. |
| Número reutilizado conserva eventos separados | `PreInvoiceWebTrackingTests` | Aprobada en filtro backend y suite global. |
| Autenticación, cambio de contraseña obligatorio, CSRF y selección de método web | `AuthenticationTests` con servidor de prueba y servicios dobles | Aprobada en filtro backend y suite global. |
| Cliente web crea en la nueva ruta, mantiene edición y errores | `preInvoiceApi.test.ts` | Aprobada en filtro frontend y suite global. |
| Alta web real, usuario/base/UTC, edición conserva creador y alta genérica sin evento | `PreInvoiceWebTrackingSqlTests` | Aprobada: 1 prueba, 4 s, ejecutada por el coordinador sobre `L/duke`; limpieza comprobada por la prueba. |
| Script repetible | Dos ejecuciones del mismo archivo por el coordinador en Development | Aprobado: ambas devolvieron `Contrato verificado`; tabla nueva vacía antes de la prueba real. |

La prueba SQL solo se activa con `DUKEERP_ENABLE_WEB_PREINVOICE_SQL_TESTS=1`. Carga `appsettings.Development.json` y User Secrets de la API en memoria, sin usar conexiones arbitrarias de entorno; verifica servidor `L` y base `duke` antes de escribir. Usa una cuenta y catálogos existentes, un contexto operativo sintético y comentarios únicos `DUKEERP_QA_WEBTRACE_<GUID>`. No prueba autenticación real contra SQL.

Antes de cada alta, la prueba exige que el siguiente número calculado por `MAX(numfac)+1` no tenga detalles huérfanos previos. La limpieza conserva el bloqueo de escritura del módulo, selecciona solamente documentos por sus comentarios exactos y actor de prueba, rechaza números ambiguos y exige exactamente el único detalle esperado (producto, cantidad, precio y orden propios). Borra únicamente esos encabezados/detalles y los eventos de su ejecución posteriores al Id de referencia. Comprueba que no queden esos documentos, detalles ni eventos antes de confirmar la limpieza. No crea ni modifica estructura durante la prueba. La comprobación previa y el servicio usan conexiones separadas; no se declara aislamiento frente a un cliente legacy concurrente que ignore el bloqueo de aplicación.

## Comandos obligatorios

| Comando | Resultado |
| --- | --- |
| `npm run test` | Aprobado, código 0: backend 469 aprobadas y 10 omitidas de 479 (57 s); frontend 321 aprobadas en 38 archivos (7,09 s). La prueba SQL optativa se omitió correctamente en este pase. |
| `npm run build` | Aprobado, código 0: .NET sin advertencias ni errores; TypeScript, Vite, PWA y empaquetado IIS completados. Avisos no bloqueantes de tamaño de bundle y tiempo de plugin. |
| `npm run lint:web` | Aprobado, código 0, con advertencias previas. |
| `dotnet test ... --filter FullyQualifiedName~PreInvoiceWebTrackingSqlTests` con activación explícita | Aprobado: 1 prueba real, 4 s. La activación se retiró antes de la suite ordinaria. |

El filtro backend de prefacturas/autenticación aprobó 58 pruebas. Después de la corrección de hooks y el título de error 503, el filtro frontend de prefacturas/contabilidad aprobó 47 pruebas en cuatro archivos.

Después de la prueba real, el coordinador ejecutó una comprobación SQL independiente en Development `L/duke`: `dbo.PrefacturasWeb` contenía cero eventos y no quedaban encabezados con el marcador QA. La propia prueba había verificado también la ausencia de sus detalles. El archivo [02-query-web-tracking.sql](../../../sql/pre-invoices/02-query-web-tracking.sql) se ejecutó correctamente y devolvió cero filas, coherente con la limpieza.

## Incidencias y límites

| Incidencia | Severidad y reproducción | Esperado / observado | Corrección y revalidación |
| --- | --- | --- | --- |
| Imports NCF a un módulo inexistente | Alta para validación; compilar frontend o ejecutar sus pruebas | Resolución de imports válida / referencias a `Views/NCF/ncfApi` inexistente | Dos imports de `useNCFStore.ts` y `ncfApi.test.ts` corregidos hacia `api/NCF.api`; 17 pruebas focales y suite global aprobadas. |
| Firmas duplicadas en `INCFQueries` | Alta para validación; compilar backend | Contrato C# compilable / 17 errores CS0111 | Se retiró el bloque antiguo duplicado/obsoleto no implementado; sin cambios SQL NCF. Suite backend y compilación .NET aprobadas, cero advertencias/errores. |
| Hooks de contabilidad bajo cortocircuito | Alta para validación; ejecutar `npm run lint:web` | Hooks llamados incondicionalmente / cuatro infracciones rules-of-hooks | Llamadas incondicionales con reglas de permisos equivalentes; filtro frontend y lint aprobados. |

- No se añadió ni cambió interfaz visual. No se ejecutaron pruebas de navegador, tabletas ni resoluciones de pantalla en este pase; no se declara cobertura visual de dispositivos.
- Las pruebas ADO.NET en memoria verifican la orquestación transaccional, no la implementación de SQL Server. La prueba optativa SQL se ejecutó con persistencia real y limpieza de sus datos; no se ejecutó autenticación real contra SQL ni pruebas de facturación/inventario ajenas a este cambio.
- La ruta web identifica el canal usado por el cliente oficial; no certifica criptográficamente el tipo de dispositivo. No se agrega idempotencia duradera ante repetición de una solicitud tras perder su respuesta.
- La aceptación/rechazo de una tabla preexistente incompatible se revisó estáticamente; no se creó ni alteró un objeto incompatible para ensayar ese escenario en SQL Server.
- Producción no se conecta ni modifica durante QA. El operador debe ejecutar el script en la base empresarial seleccionada antes de desplegar API y React.

## Resultado

El alcance de SPEC 12f queda validado: las nuevas altas de la web guardan su seguimiento atómico con el usuario de sesión, la numeración existente, la identidad de base y la fecha UTC. La edición conserva el creador y la ruta genérica no genera seguimiento web. Las pruebas, compilación y lint requeridos aprobaron; no quedan defectos bloqueantes conocidos en este alcance. La publicación y comprobación operativa de producción corresponden al operador siguiendo el [procedimiento entregado](../../../sql/pre-invoices/README.md).
