# Auditoría de configuración Development

Fecha: 2026-10-17. Auditoría estática de backend después de releer AGENTS.md y la especificación compartida. No se abrió conexión SQL, no se autenticó la API, no se cambiaron archivos de configuración y no se consultó appsettings base/Production como alternativa. Solo se extrajeron nombres de claves y valores no secretos; ninguna credencial ni cadena completa se imprimió o almacenó.

## Hallazgos confirmados

- `src/Presentation/Api/DukeERP.Api/appsettings.Development.json` declara Duke/duke, Duke2/duke2 y Duke_comun/duke_comun en `(localdb)\MSSQLLocalDB`, con Integrated Security=False, Encrypt=False, TrustServerCertificate=False y Connect Timeout=15. Hay claves de usuario/contraseña; sus valores no forman parte de esta evidencia.
- `Properties/launchSettings.json` solo contiene perfiles `http` y `https`, ambos `commandName=Project` y `ASPNETCORE_ENVIRONMENT=Development`. No hay variables de conexión declaradas dentro de esos perfiles. Estos perfiles se aplican cuando el launcher los selecciona; no prueban el entorno de un proceso ya iniciado de otra forma.
- El proyecto tiene `UserSecretsId`. El archivo de secretos correspondiente existe y contiene `ConnectionStrings:Duke`. Su destino no secreto es servidor `L`, base `duke`, Integrated Security=True, Encrypt=True y TrustServerCertificate=True. Es distinto del archivo Development tanto en destino como en modo de autenticación y TLS. No se conectó con este valor.
- `Program.cs` usa `WebApplication.CreateBuilder(args)` y no agrega proveedores personalizados de configuración. Lee `builder.Configuration.GetConnectionString("Duke")` y captura el resultado en `SqlConnectionOptions` singleton al iniciar.
- `SqlConnectionFactory.OpenConnectionAsync` construye `new SqlConnection(_options.ConnectionString)` y abre esa conexión. No reemplaza usuario/contraseña, no usa `SqlCredential` ni AccessToken y no intenta credenciales alternativas tras fallar. Solo envuelve el fallo en `DatabaseUnavailableException` y libera la conexión.
- La comprobación `remaining-development-target.json` del archivo literal registra SQL 18456 antes de leer metadatos. Después, el coordinador leyó el log local sin abrir otra conexión: [diagnóstico sanitizado](development-localdb-auth-diagnostic.json) conserva severidad14, estado5 y categoría `login_name_not_found`, determinada por el motivo explícito del log. No se guardó ningún nombre de login, IP ni texto crudo. No se atribuye el fallo a una contraseña incorrecta ni se creó el login que falta.

## Precedencia y conclusión

La configuración estándar de aplicación prioriza argumentos, variables de entorno, secretos en Development y después JSON específico del entorno. Por tanto, para los perfiles Development y en ausencia de overrides superiores, `ConnectionStrings:Duke` del archivo de secretos sustituye el valor literal de appsettings.Development.json. Esto explica por qué el runtime podría acceder a `L` mientras la investigación obligatoria del archivo literal falla en LocalDB. La fábrica no realiza la sustitución; la realiza el proveedor de configuración antes de construirla. Fuente: [configuración oficial ASP.NET Core 10](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/configuration/?view=aspnetcore-10.0).

El coordinador comprobó los nombres de variables SQL estándar en su proceso: no encontró overrides de ConnectionStrings ni SQLCONNSTR/CUSTOMCONNSTR. La búsqueda acotada de procesos .NET que identificaran DukeERP.Api no devolvió una API activa; no se afirma una fuente efectiva de un proceso no observado. Los workers conservaron un error de sandbox en algunas lecturas, pero las consultas del coordinador respondieron. No se usaron credenciales del secreto como alternativa a las del archivo obligatorio.

18456 por sí solo admite diferentes causas. En esta continuación se obtuvo el motivo concreto mediante lectura del log local; aun así no autoriza crear usuarios, cambiar Integrated Security ni sustituir la configuración elegida por el propietario. Fuente de contexto: [documentación oficial SQL 18456](https://learn.microsoft.com/en-us/sql/relational-databases/errors-events/mssqlserver-18456-database-engine-error?view=sql-server-ver17).

## Decisión posterior del propietario y comprobación

Después de esta auditoría estática, el propietario respondió «ok» a «¿Autorizas usar Development efectivo, incluyendo User Secrets, para continuar?». La autorización queda registrada en AGENTS. El recopilador resolvió el JSON Development y el secreto asociado al csproj, sin leer configuración base/Production ni aplicar variables arbitrarias. Abrió esa conexión y consultó únicamente identidad y catálogos: servidor L, base duke, 269 columnas, nueve procedimientos y seis vistas. El alias MCP Duke volvió a comprobarse disponible en L/duke y coincide. [Evidencia sanitizada](remaining-effective-development-target.json).

Las afirmaciones anteriores «no se conectó» describen el momento de la auditoría inicial. Esta comprobación posterior sí usa la fuente aprobada. No se cambió ningún archivo de configuración, secreto, login, permiso ni ajuste de base. No se ejecutaron procedimientos comerciales, autenticación de aplicación ni escrituras. La evidencia del fallo LocalDB se conserva como antecedente, sin presentarlo como bloqueo de la conexión efectiva autorizada.

## Endpoint explícito posterior: 18 de octubre

El propietario indicó usar la instancia `.` con autenticación SQL y credenciales de Development. Se verificó de nuevo MCP y se consultaron identidad/catálogos mediante ese endpoint: servidor real L, bases duke/duke2/duke_comun, coincidentes con los alias. La conexión funcionó en las tres. El fallo 18456 del LocalDB literal permanece como antecedente, no como bloqueo actual. [Evidencia sin secretos](explicit-instance-workflows-2026-10-18.json) y [recopilador](../inspect_explicit_instance.ps1).

No se almacenó la cadena suministrada, no se modificaron appsettings/User Secrets ni la configuración del API, y no se ejecutaron procedimientos comerciales. Este perfil se usó exclusivamente para la investigación de solo lectura autorizada.
