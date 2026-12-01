# Revalidación de aislamiento SQL en la continuación

Fecha: 2026-10-17. Referencias: [especificación compartida](../remaining-process-screens-spec.md), [continuación de investigación](../continuation-access-and-test-isolation.md), [auditoría QA](test-isolation-audit.md).

## Alcance verificado

Se revisó el helper de tests `DevelopmentSqlReadOnlyTestSettings`, su delegación desde ambos atributos SQL optativos y los dos casos con omisión fija que antes invocaban `CancelAsync` real. La validación no abre SQL. Los 20 casos unitarios nuevos usan únicamente cadenas ficticias; cubren habilitador exacto, configuración ausente, sintaxis inválida, diferencias de destino/autenticación y equivalencia de alias de claves. Los mensajes del gate son fijos y no contienen valores de conexión.

No se modificó ningún archivo de Prefactura ni SQL de aplicación. Tampoco se cambió producción, configuración Development, secretos, login, permisos ni bases de datos. No se ejecutaron procedimientos comerciales, guardados, cancelaciones ni autenticación de aplicación real. Los casos con dobles existentes conservaron su cobertura de servicios y HTTP.

## Resultados reales

| Comando | Resultado |
| --- | --- |
| `npm.cmd run test` | Código 0. Backend: 255 aprobadas, 6 omitidas, 261 totales (1 min 24 s). Frontend: 189 aprobadas en 23 archivos (23,78 s). |
| `npm.cmd run build` | Código 0. .NET: 0 advertencias y 0 errores. TypeScript/Vite/PWA/IIS completados; permanece el aviso previo de chunks grandes. |
| `npm.cmd run lint:web` | Código 0, con avisos previos fuera del alcance corregido. |
| `git diff --check` | Sin errores de espacio/formato en la revisión. |

El comando de pruebas vació `DUKEERP_ENABLE_SQL_READONLY_TESTS`, `DUKEERP_SQL_READONLY_CONNECTION`, `DUKEERP_OPERATIONAL_READONLY_CONNECTION` y `ConnectionStrings__Duke` en su proceso. Las seis omisiones son cuatro pruebas de consulta optativas sin habilitar y dos pruebas de cancelación con omisión fija, independiente del entorno. No se habilitaron SQL ni la autenticación real para verificar el guard.

No hubo cambios de interfaz ni un nuevo pase visual en esta continuación; la [QA anterior](remaining-screens-validation.md) conserva sus pruebas a 390×844, 768×1024 y 1440×900 como evidencia de las consultas ya entregadas. No se presenta esa evidencia como QA de editores aún inexistentes.

## Límites y pasos pendientes

El archivo literal Development sigue rechazando acceso. La [lectura sanitizada del log LocalDB](../evidence/development-localdb-auth-diagnostic.json) registra 18456, severidad14, estado5 y categoría observada `login_name_not_found`. No se guardaron nombres de login ni contenido crudo del log. El override User Secrets hacia L no fue utilizado para conectar: requiere resolver con el propietario qué fuente Development autoriza la regla vigente.

REA ahora admite abrir e inventariar el ejecutable; el análisis profundo requiere un proveedor disponible y no hay captura de formularios por REA en Windows. El helper Computer Use falló al inicializar. Siguen pendientes evidencia del formulario, reglas esenciales y contrato de mutaciones. No se habilitó registro, recepción ni cierre.

Comparar conexiones no transforma el usuario SQL en uno de solo lectura ni reemplaza la revisión de cada test vivo. QA-ISO-05 (fábrica global de SQL que falle cerrada para TestServer) y QA-ISO-06 (limitaciones del oráculo sintético) permanecen como deuda documentada, sin ampliar esta corrección.
