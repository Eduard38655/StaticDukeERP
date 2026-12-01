# Validación de corrección CSRF en intranet HTTP

Fecha: 2026-10-17. [Especificación e investigación](../production-api-incident17.md). Corrección de configuración, sin cambios SQL, de contratos ni de reglas comerciales. El propietario confirmó explícitamente intranet HTTP. Backend propuso el override, coordinación completó la edición puntual, frontend confirmó rutas/proxy sin cambios y QA revisó XML/evidencia. Coordinación ejecutó los comandos y solicitudes de este informe; QA no ejecutó una sesión real.

## Incidencia confirmada y corrección

**HTTP-001, alta, backend/configuración.** Reproducción: publicación IIS Production en http://apiduke.com sin HTTPS configurado; GET /api/users/csrf devuelve 500 genérico, mientras Scalar/OpenAPI responden 200. Esperado: token CSRF y cookie aptos para el transporte configurado, manteniendo protección de sesión y solicitudes mutantes. Obtenido: Production exigía CookieSecurePolicy.Always y no disponía de HTTPS al que redirigir.

Se añadió únicamente `Security__RequireHttps=false` al web.config del API y, después de validar el paquete, al web.config del sitio local `C:/inetpub/wwwroot/apiduke`. Program conserva su valor predeterminado y la opción HTTPS para otras instalaciones; no se desactivaron autenticación, permisos ni antiforgery. No se copiaron DLL ni conexiones al sitio. La copia anterior del web.config quedó en bin/http17-private, ignorado por Git, fuera del paquete de publicación.

La primera comprobación tras escribir el archivo aún recibió500 mientras IIS reciclaba la aplicación. Se conservó ese resultado en la evidencia. Tras completarse el reinicio, se repitieron los GET sin cookies y el token respondió200. Esa repetición confirma la resolución del fallo de transporte en este sitio; no se interpreta una prueba local como validación de todas las operaciones del ERP.

## Resultados

| Comprobación | Resultado real |
| --- | --- |
| `npm run test` | Salida 0: backend 205 aprobadas, 5 SQL opcionales omitidas; frontend 173 aprobadas en 22 archivos. Incluye HTTP configurado, HTTPS, cookies y rechazo de POST sin CSRF con repositorio en memoria. Variable de SQL opcional desactivada sólo en el proceso de pruebas. |
| `npm run build` | Salida 0; .NET sin errores ni warnings; TypeScript y bundle web generados. Avisos existentes de tamaño de chunks y tiempo de PWA. |
| `npm run lint:web` | Salida 0 con avisos existentes de React; sin errores. |
| Publicación Release FolderProfile1 | Salida 0, destino privado `src/Presentation/Api/DukeERP.Api/bin/http17-publish`, anulando las rutas IIS del perfil. Variable HTTP en XML publicado verificada. Base JSON idéntico al fuente, hash Development intacto, JSON Development/Production excluidos como antes. |
| GET http://apiduke.com/api/users/csrf | 200 JSON, token no vacío, cookie presente y HttpOnly, sin Secure porque el transporte es HTTP. Valores del token/cookie nunca impresos ni guardados. |
| GET /api/users/session, /api/system/info, /api/inventario/obtener-items | 401 SessionRequired, sin enviar cookies ni autenticar. |
| GET /scalar/v1 y /openapi/v1.json | 200. OpenAPI conserva el servidor raíz HTTP y la ruta CSRF esperada. |

Evidencias: [antes y rutas consultadas](../evidence/production-routing-readonly-2026-10-17.json), [paquete, cambio local y repetición](../evidence/production-http-fix-2026-10-17.json). El JSON de corrección conserva checks iniciales durante reciclado, finales y hashes del web.config. El paquete y copia privada contienen configuración y no deben versionarse. No se modificó appsettings ni Development durante esta corrección.

## Pendientes y límites

**HTTP-002, severidad pendiente, investigación.** El propietario reportó404 al llamar endpoints; no entregó aún URL/método exactos. Se solicitaron sin tokens/credenciales. No se reproduce un 404 general en los endpoints examinados ni se declara resuelto. El contrato expone GET /api/users/csrf, no /api/users/token ni JWT. Un 401 anónimo por sí solo no demuestra que una URL exista: la política fallback también protege solicitudes sin endpoint; la existencia de rutas se confirma mediante código/OpenAPI. No añadir alias ni relajar controles para intentar corregir un 404 desconocido.

No se ejecutaron login/logout, POST de negocio, procedimientos ni consultas SQL. Login real, persistencia y permisos con datos reales siguen sin comprobarse por la prohibición de escrituras, incluida auditoría. Si al iniciar sesión el propietario encuentra otro error, investigar su status/traceId y metadatos de lectura sin ejecutar autenticación real ni modificar tablas. Este cierre cubre CSRF/transporte y continuidad de protección anónima, no toda la operativa del API.
