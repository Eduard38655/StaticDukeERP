# QA de configuración de publicación, 2026-10-17

Especificación vigente: [configuración de publicación](../configuration-production.md). Investigación/coordinación verificó configuración y fuentes oficiales; backend implementó web.config y los Content/targets del proyecto; frontend confirmó que React/proxy no requiere cambios; QA revisó pruebas existentes y propuso el checklist. Coordinación ejecutó las verificaciones siguientes. No hubo cambios de reglas, SQL ni bases de datos.

La herramienta de shell del agente QA devolvió helper_sandbox_lock_failed, impidiendo su inspección independiente del paquete. Su dictamen se basa en pruebas existentes y evidencia saneada de coordinación; las comprobaciones de archivos/JSON/XML y los comandos de este informe sí fueron ejecutados por coordinación. El build final terminó con salida 0.

| Verificación | Resultado |
| --- | --- |
| `npm run test` | Salida 0: backend 205 aprobadas y 5 SQL opcionales omitidas; frontend 173 aprobadas en 22 archivos. Se desactivó la variable opcional SQL sólo en el proceso de pruebas. |
| Scalar/OpenAPI | La suite existente ApiDocumentationTests comprueba HTML 200 en `/scalar` y `/scalar/v1`, documento 200 y operaciones de controladores, en Development/Production/Staging con flag anónimo. Los endpoints de negocio probados siguen respondiendo 401 sin sesión. Con flag desactivado, documentación en Production/Staging exige sesión. TestServer en memoria; no ejecutar login ni operaciones reales. |
| `npm run build` | Salida 0, .NET sin warnings/errores; TypeScript/bundle/PWA/IIS generados. Conserva avisos de chunks mayores de 500kB y tiempo de plugins. |
| `npm run lint:web` | Salida 0 con avisos existentes de React/efectos/exportaciones; sin errores. |
| `dotnet publish` Release, FolderProfile | Salida 0 con PublishDir/PublishUrl explícitos a `src/Presentation/Api/DukeERP.Api/bin/config17-publish`. No se utilizó la carpeta de despliegue del perfil. |
| Configuración del paquete | appsettings.json idéntico al fuente, con Duke/Duke2/Duke_comun y sus catálogos esperados. Development fuente conserva SHA256 anterior y no se publica. Production fuente eliminado. Fixture Production obsoleto preexistente en salida fue eliminado por el target de publicación; el build también retiró el obsoleto de su salida. |
| XML IIS | Paquete contiene web.config válido, handler AspNetCoreModuleV2, inprocess, Production y OpenApi__AllowAnonymous=true; proceso/argumentos corresponden al ensamblado publicado. DLL/deps/runtimeconfig presentes. |
| Segundo perfil FolderProfile1 | Publicación local separada aprobada y validada; sus rutas IIS originales también se anularon explícitamente. Configuración/exclusiones y transformación del host coherentes. FolderProfile2 sólo revisado estáticamente, no publicado. |

Evidencia saneada: [configuration-2026-10-17.json](../evidence/configuration-2026-10-17.json). Los paquetes permanecen bajo bin, ignorados por Git, y contienen secretos: no versionarlos. appsettings.json fuente ya estaba versionado; este cambio local no autoriza un commit con credenciales.

No se desplegó en IIS ni se probó SQL. Las comprobaciones validan el paquete, el comportamiento HTTP del servidor en memoria y el contrato de configuración. No certifican Hosting Bundle instalado, bindings HTTPS, acceso de red/CDN del render Scalar o disponibilidad real del servidor. La política HTTPS existente se conserva. Scalar se abre en el dominio del API, no en el dominio React, cuyo proxy sólo cubre api/employees/health.

Si se publica directamente con los perfiles, el target retira el JSON Production obsoleto del destino de publicación. Si se copian manualmente archivos sobre una instalación anterior, eliminar también allí el antiguo appsettings.Production.json: copiar archivos nuevos no borra por sí solo los antiguos y ese archivo tendría precedencia sobre el base. Development local continúa usando su archivo actual.
