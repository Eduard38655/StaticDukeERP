# Auditoría de aislamiento de pruebas y conexiones

Fecha: 2026-10-17, continuación posterior al pase completo de consultas. Se leyó `AGENTS.md` vigente: siempre usar configuración/credenciales de `appsettings.Development.json` para investigación/verificación y nunca escribir en bases de datos. Auditoría estática; no se inició API, harness, autenticación real ni prueba SQL. No se ejecutó nuevamente test/build/lint porque no cambió producción y el coordinador solicitó evitar repeticiones completas sin cambios.

## Hallazgos confirmados

| Hallazgo | Riesgo y evidencia de código | Tratamiento requerido |
| --- | --- | --- |
| QA-ISO-01, alta | `SqlReadOnlyFactAttribute` habilita cinco pruebas si `DUKEERP_SQL_READONLY_CONNECTION` no está vacía. Cada prueba usa ese valor como conexión, sin cotejarlo con Development. Una variable heredada puede apuntar a L/Production u otra base. | Mantener opt-in deshabilitado. Antes de habilitar cualquier prueba viva, obtener exclusivamente Development y comprobar identidad del destino; no aceptar overrides arbitrarios como evidencia del runtime activo. |
| QA-ISO-02, alta | `OperationalSqlReadOnlyFactAttribute` habilita otra prueba mediante `DUKEERP_OPERATIONAL_READONLY_CONNECTION`; ésta construye `SqlConnection` con la variable. El SQL TOP(0)/sin filas es acotado, pero el destino tampoco queda vinculado a Development. | Mismo control de destino; un alias, una variable o el texto «read-only» no demuestran que sea Development. |
| QA-ISO-03, alta | `SalesReturnSqlReadOnlyTests` y `AdjustmentSqlReadOnlyTests` invocan `CancelAsync` para verificar rechazos anticipados. Actualmente pretenden terminar antes del procedimiento; una regresión, configuración u objeto distinto podría ejercer otro camino. | No ejecutar estos caminos contra ninguna base real bajo la restricción vigente. Mantener validación de cancelación en fakes que impidan SQL mutante; una transacción con rollback tampoco está autorizada. |
| QA-ISO-04, media | `npm run test` encadena `dotnet test` y Vitest; no vacía las dos variables SQL opt-in. Un entorno heredado puede activar pruebas vivas sin que el comando lo advierta. | Para el pase general, limpiar explícitamente ambas variables en el proceso. No imprimir sus valores ni conexiones. Verificar omisiones reales en la salida. |
| QA-ISO-05, media | Las factories HTTP generales cargan configuración de API, aunque los tests actuales anónimos rechazan antes de SQL. `SecurityFactory` sustituye autenticación y servicios ejercidos, pero no instala una fábrica SQL global que falle de forma cerrada. | Auditar cada endpoint nuevo autenticado y sustituir todas sus dependencias. No asumir que añadir una prueba HTTP a esa factory es automáticamente seguro. Valorar un `ISqlConnectionFactory` que lance al abrir en suites con dobles, sin cambiar producción. |
| QA-ISO-06, límite de evidencia | El harness calcula importes sintéticos de pedidos/cotizaciones con variantes del código actual y no reproduce toda autorización/antiforgery del servidor. Los procesos nuevos sí verifican consulta, pero eso no sustituye middleware real. | Usarlo como prueba de interacción/consumo del DTO. Validar cálculos y permisos con oráculos independientes y TestServer/fakes, respectivamente. |

Referencias inspeccionadas: `package.json`; `SalesReturnSqlReadOnlyTests.cs`; `AdjustmentSqlReadOnlyTests.cs`; `PreInvoiceSqlReadOnlyTests.cs`; `OperationalDocumentTests.cs`; `AuthenticationTests.cs`; `ControllersContractTests.cs`; `ApiDocumentationTests.cs`; tests Vitest de API; `mock-ui-server.mjs` y `vite.config.ts`. No se editaron estos archivos en esta pasada de auditoría.

## Pase automatizado general seguro

La pasada anterior terminó correctamente con seis SQL omitidas. El comando de seguridad reproducible en PowerShell, antes de otro pase autorizado, es:

```powershell
$env:DUKEERP_SQL_READONLY_CONNECTION = ''
$env:DUKEERP_OPERATIONAL_READONLY_CONNECTION = ''
$env:DUKEERP_ENABLE_SQL_READONLY_TESTS = ''
$env:ConnectionStrings__Duke = ''
npm.cmd run test
```

Estas asignaciones vacían el entorno del proceso para desactivar pruebas vivas; no proporcionan credenciales alternativas ni modifican `appsettings`. No habilitar SQL por medio de otra conexión para evitar el error 18456 de Development. La comprobación de Development sigue pendiente según [especificación y evidencia de destino](../remaining-process-screens-spec.md).

También debe revisarse antes de ejecutar si una nueva suite añadió otras variables de conexión, fixtures compartidos o servicios de fondo. No basta con repetir este comando indefinidamente sin auditar el cambio.

## Aislamiento confirmado del harness

- Sirve Vite y API sintética en `127.0.0.1:5199/5198`; el mock usa mapas en memoria y no importa cliente SQL ni API real.
- Fuerza `VITE_API_BASE_URL`, `VITE_API_URL` y el proxy API al origen local; las rutas API configuradas apuntan al mock. La CSP restringe conexiones del navegador al origen QA. Las rutas ausentes terminan en 501, sin fallback remoto.
- Los cinco procesos de consulta rechazan métodos mutantes con 405. Las escrituras de los flujos sintéticos antiguos cambian sólo memoria. `__qa/configure` controla fixtures y no pertenece a producción.
- No contiene credenciales de Development ni necesita leerlas. El entorno de pruebas en memoria no es una investigación SQL y no sustituye el destino exigido para metadatos reales.
- Debe usarse contexto aislado de navegador, datos ficticios y puertos propios; detener el proceso propio al terminar, sin cerrar servicios ajenos.

Límites observados: controles de escenario locales no son un mecanismo productivo de autorización; no hay garantía global de rechazo SQL en todas las factories; los fixtures no son un oráculo comercial independiente. Ninguno de estos límites exige conectar el mock a una base real.

## Corrección implementada después de publicar la auditoría

El coordinador incorporó el alcance a la especificación y autorizó corregir exclusivamente infraestructura de tests. QA implementó `DevelopmentSqlReadOnlyTestSettings`: requiere flag exacto `DUKEERP_ENABLE_SQL_READONLY_TESTS=1`, candidato presente y equivalencia mediante SqlConnectionStringBuilder con la conexión literal Development. Sólo lee el archivo después del opt-in; no crea ni abre SqlConnection. Los errores/omisiones son textos fijos sin secretos. Ambos atributos SQL usan este control. QA-ISO-01/02 quedan mitigados para los casos actuales: una conexión arbitraria no basta para habilitarlos. No se tocó ningún archivo de Prefactura ni SQL de aplicación.

Los dos casos de cancelación real tienen ahora `Fact(Skip=...)` fijo, independiente del entorno; QA-ISO-03 queda mitigado para esas ejecuciones. Se conservan las pruebas existentes con dobles. La suite ordinaria no abre SQL por la mera existencia de las variables antiguas. QA-ISO-04 queda parcialmente mitigado por el nuevo opt-in; el comando general sigue requiriendo limpiar los tres valores SQL si pudieran estar heredados de un pase intencional previo. No se afirma que comparar configuraciones convierta el login en un usuario SQL de sólo lectura.

La validación del coordinador ejecutó `npm.cmd run test` con las tres variables SQL y ConnectionStrings__Duke vacíos: código 0, backend **255 aprobadas, 6 omitidas, 261 totales**, frontend **189 aprobadas en 23 archivos**. Los 20 casos nuevos del gate usan conexiones ficticias y no realizan E/S SQL. `npm.cmd run lint:web` terminó con código 0 y los avisos previos. La compilación global se registra al terminar en el informe de continuación.

Pendiente QA-ISO-05: una fábrica SQL que lance ante cualquier apertura no prevista en TestServer con dobles. No se amplió esta corrección a todas las factories. QA-ISO-06 sigue siendo un límite de los fixtures, no un oráculo comercial. Todo test vivo futuro exige revisión de sus consultas: sólo SELECT autorizados, sin procedimientos comerciales, mutaciones, autenticación real, scripts ni rollback de escrituras.

Actualización posterior autorizada por el propietario: el gate compara ahora Development efectivo (JSON específico y User Secrets del ensamblado API), sin base/Production ni proveedores de entorno o argumentos. Conserva opt-in/equivalencia y omisiones permanentes. Los casos ficticios ascienden a 36 y la suite posterior aprueba 271 backend con seis omisiones y 189 frontend. Véase [revalidación efectiva](effective-development-revalidation.md), que también documenta el retest visual pendiente de FE-C01.
