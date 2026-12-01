# AGENTS.md

Instrucciones fijas para cualquier IA (Claude Code, Codex u otra) que trabaje en este repositorio. `CLAUDE.md` solo importa este archivo; todo lo que deba valer para todas las herramientas va acá.

## Continuidad entre sesiones

**Al empezar, leé STATUS.md y las últimas entradas de CHANGELOG.md. Al terminar, actualizá los dos.**

- `STATUS.md` es el presente: Ahora, Próximo, Decisiones vigentes, Dudas abiertas. Se **reescribe**; no se le agregan secciones históricas.
- `CHANGELOG.md` es el pasado: entradas con fecha (`AAAA-MM-DD`), la más nueva arriba, con qué se hizo, qué se decidió y por qué, y qué se aprendió. **Nunca se borra ni se reescribe** una entrada; si algo estaba mal, se agrega una entrada nueva que lo corrige.
- Si una decisión de `STATUS.md` deja de valer, se quita de ahí y se registra el cambio en `CHANGELOG.md`.
- Lo que no se sabe se marca como **pendiente**; no se inventan datos.

## El proyecto

DukeERP es un ERP modular para una empresa dominicana que reemplaza, módulo por módulo, el sistema de escritorio legacy `C:\Sistema_SPS` (FoxPro migrado a SQL Server, ejecutable `duke4.exe`), cuya lógica vive en vistas y procedimientos almacenados. Backend .NET 10 (Clean Architecture, Dapper, SQL Server) y frontend React + Vite; el objetivo es la migración web completa conservando las reglas comerciales y cálculos verificados del legacy.

- **Para quién:** la empresa usuaria del sistema (nombre y usuarios finales: *pendiente*).
- **Quién trabaja:** Luis Miguel Cabrera Garcia con asistentes de IA (Claude Code y Codex), y otras personas (quiénes y con qué rol: *pendiente*).

## Cómo trabajamos

- **Idioma:** todo lo de negocio en español: identificadores, SQL, comentarios, textos de UI, specs y estos archivos. La estructura y las palabras clave de C#/TypeScript siguen en inglés, igual que los nombres de controladores y acciones (ver Convenciones).
- **Tono:** directo y honesto. Informar el alcance real, las diferencias deliberadas con el legacy y las limitaciones pendientes; nunca presentar como terminado algo sin verificar. Resumir resultados y fallos en vez de pegar logs completos.
- **Modo por alcance:**
  - **Enfocado (por defecto):** correcciones, ajustes y cambios dentro de un módulo ya especificado. Un solo agente: leer la spec del módulo, inspeccionar solo el código y los objetos SQL que toca el cambio, implementar y validar. Sin subagentes, sin rehacer inventarios.
  - **Migración completa (solo si el usuario lo pide explícitamente para un módulo nuevo o una fase):** investigación legacy + SQL → especificación compartida → backend/API → web React → QA → correcciones → revalidación. Subagentes solo si el usuario los pide o el trabajo es realmente paralelo, con un brief corto y las rutas que necesitan.
- **Especificaciones:** antes de tocar un módulo, leer su spec en `specs/` y las que declara en **Depende de**. Cada conclusión material se etiqueta como confirmada, inferida o pendiente; las reglas, cálculos o persistencia esenciales se resuelven antes de implementar esa parte.

## Qué no hacer

- **Nunca cambiar la estructura de ninguna base de datos:** nada de crear, alterar ni eliminar tablas, columnas, claves, restricciones, índices, vistas, procedimientos, funciones ni triggers, y nada de migraciones. Si los objetos existentes no alcanzan, documentar la limitación y dejar esa parte pendiente.
- **Escrituras de datos** (insert/update/delete, ejecutar procedimientos de escritura existentes, pruebas reales) **solo en la instancia local de desarrollo** (`Server=.`) y **solo cuando el usuario lo autoriza en la sesión** (ver Decisiones vigentes en `STATUS.md`). Usar registros identificables (`QA-DUKEERP-<fecha>`) y limpiar solo esos.
- **Nunca** conectarse a producción (`SERVER1\VILLA_LUBRI_NEW`) ni a servidores compartidos sin un pedido explícito; **nunca** enviar nada a la DGII (e-CF, firma, servicios fiscales externos) durante pruebas.
- Al corregir un script SQL/PS1 de mantenimiento, solo editar el archivo: no ejecutarlo ni conectarse a la base, ni siquiera para lecturas, salvo pedido explícito.
- Nunca commitear ni imprimir credenciales, tokens ni cadenas de conexión reales; nunca guardar datos de clientes sin anonimizar en entregables.
- Nada de Entity Framework ni Docker. Dapper/SqlClient solo en Infrastructure.
- No hacer commit ni push si el usuario no lo pide.

## Dónde está cada cosa

| Qué | Dónde |
| --- | --- |
| Estado actual y decisiones vigentes | `STATUS.md` |
| Historial de lo hecho y aprendido | `CHANGELOG.md` |
| Specs de diseño por área (01 a 19, en orden de dependencia) | `specs/*.md` (SPEC 01 está Obsoleto: manda la estructura actual de `src/`) |
| Migración: índice, inventario, trazabilidad, fases | `specs/migration/README.md` |
| Evidencia sanitizada / informes de QA | `specs/migration/evidence/`, `specs/migration/qa/` |
| Inventario de las bases legacy | `docs/database/` (`README.md`, `duke.md`, `duke2.md`, `duke_comun.md`) |
| Scripts de diagnóstico SQL previos | `sql/diagnostico/`, `sql/vehiculos/` |
| Backend (Domain, Application, Infrastructure, Api) | `src/<Capa>/DukeERP.<Capa>/` |
| Web React | `src/Presentation/Web` (reglas propias en su `AGENTS.md`) |
| Móvil Expo | `src/Presentation/Mobile` (reglas propias en su `AGENTS.md`) |
| Tests de integración backend | `tests/Presentation/Api/DukeERP.Api.IntegrationTests` |
| Sistema legacy | `C:\Sistema_SPS` (reportes FRX en `C:\Sistema_SPS\Reports`) |

## Arquitectura

Clean Architecture en cuatro capas bajo `src/`, dependencias en un solo sentido:

```
Domain  ←  Application  ←  Infrastructure  ←  Presentation.Api
```

- **`Domain`**: entidades, objetos de valor, `Result`/`Error` (`Common/Results`, `Common/Errors`). Sin referencias externas.
- **`Application`**: casos de uso y puertos (interfaces), p. ej. `Abstractions/Persistence/ISqlConnectionFactory.cs`. Solo referencia Domain.
- **`Infrastructure`**: implementaciones con Dapper y `Microsoft.Data.SqlClient` sobre vistas y procedimientos existentes. Único proyecto que puede referenciar Dapper/SqlClient.
- **`Presentation/Api`**: controladores ASP.NET Core MVC y raíz de composición (`Program.cs` registra a mano las consultas/comandos de cada módulo, sin escaneo de ensamblados). Sin reglas de negocio. Los controladores están en `Controllers/` (plano); `Modules/<Nombre>` solo guarda DTOs HTTP (`Contracts/*Request.cs`/`*Response.cs`).
- **`Presentation/Web`**: React 19 + Vite + TypeScript estricto, Tailwind v4, Axios, Zod y Zustand. UI de negocio en `src/Views/<área>` (`api/`, `components/`, `lib/`, `pages/`); contratos Zod y lógica pura más nueva en `src/modules/<nombre>` con sus tests Vitest al lado. Clientes Axios escritos a mano en `src/api/` (llaman a `solicitar(...)` de `@/lib/http`), stores en `src/store`, tipos compartidos en `src/Types`.
- **`Presentation/Mobile`**: React Native + Expo (SDK 57, Expo Router, Zod); solo login y prefacturas. Misma API (cookie de sesión + `X-Duke-CSRF`), contratos Zod copiados a mano en `src/api/`. Agregar paquetes con `npx expo install` dentro de esa carpeta.
- **`Presentation/Desktop`**: solo documentación; sin código hasta que una SPEC lo justifique.

`DukeERP.slnx` lista exactamente los cuatro proyectos de `src` más el de tests. Un `.cs` solo compila si está dentro de la carpeta de su proyecto: mantener el código de cada capa en `src/<Capa>/DukeERP.<Capa>/`.

**Módulos:** cada módulo de negocio tiene una carpeta con el mismo nombre en cada capa backend (`Domain/Modules/<Nombre>`, `Application/Modules/<Nombre>`, `Infrastructure/Modules/<Nombre>`, `Presentation/Api/Modules/<Nombre>`). `Modules/` es solo para módulos reales; lo transversal va en `Application/Abstractions`, `Infrastructure/Persistence` o `Program.cs`. Hoy los nombres no siempre coinciden entre capas (Infrastructure usa `Departamentos`/`Employee`, Application `Departments`/`Employees`; Vehiculos está en `Application/.../WhereHouse/Vehiculos`): respetar el nombre existente en la capa que se edita y alinear al crear módulos nuevos. Ver la lista de módulos implementados en `src/**/Modules/` y el estado de cada uno en `specs/migration/README.md`.

## Contrato HTTP y errores

- Un controlador MVC por módulo, con routing por atributos. Clases/archivos en inglés con sufijo `Controller` (`WhereHouseController.cs`); acciones con verbos en inglés (`GetAll`, `GetById`, `Create`, `Update`, `Delete`).
- Todos los errores HTTP son `ProblemDetails` con `traceId`. `UseExceptionHandler` mapea `DatabaseUnavailableException` y "connection string not configured" a 503; el resto a 500.
- OpenAPI con `AddOpenApi()`/`MapOpenApi()` (Scalar en `http://localhost:5030/scalar/v1` en Development). Los contratos del frontend se mantienen a mano con Zod y `z.infer`.
- `src/lib/http.ts` valida con `problemaApiSchema`, lanza `ErrorApi` ante `ProblemDetails` y `ErrorContratoApi` si una respuesta 2xx no cumple su esquema Zod. URL base en dev: `VITE_API_BASE_URL` → `VITE_API_URL` → `window.location.origin`.
- Cadena de conexión con nombre fijo `"Duke"` (`SqlConnectionOptions.DefaultConnectionStringName`); `SqlConnectionFactory` lanza `InvalidOperationException` si no está configurada.
- CORS solo en Development, para los orígenes de Vite (`http://127.0.0.1:5173`, `http://localhost:5173`).

## Base de datos legacy

Son **tres bases** en la **instancia local por defecto** (`Server=.`), no en LocalDB (aunque los `appsettings` commiteados apunten a `(localdb)\MSSQLLocalDB`) ni en el servidor del MCP `Grupovdt`. Verificar en cada máquina con `sqlcmd -S "." -E -Q "SELECT name FROM sys.databases WHERE name LIKE 'duke%'"`.

| Base | Rol |
| --- | --- |
| `duke` | Empresa operativa principal (~171 tablas, 124 vistas, ~149 procedimientos; alto volumen) |
| `duke2` | Segunda empresa, mismo esquema, poco uso, sin módulo de Vehículos |
| `duke_comun` | Datos maestros compartidos: clientes, productos, almacenes, departamentos, geografía |

- Prefijos por módulo: `bandbf` Bancos, `cajdbf` Caja chica, `condbf` Contabilidad, `cxcdbf` CxC, `cxpdbf` CxP, `gendbf` General/auditoría/NCF, `invdbf` Inventario/Ventas/Compras, `ncfdbf` NCF/DGII 606-607-608, `nomdbf` Nómina, `vehdbf` Vehículos. Procedimientos: `pa_<prefijo>_<acción>`.
- **Regla cruzada:** los joins a maestros (`invdbfunidades`, `invdbfmarcas`, `invdbfdepartamentos`, `InvdbfProductos`, clientes…) se califican **siempre** como `Duke_Comun.dbo.*`. Sin calificar, resuelven a la copia vacía de `duke`/`duke2` y devuelven NULL, lo que rompe los contratos Zod no anulables o produce `InvalidReference`.
- Para inspeccionar el esquema, usar primero el MCP `MCPConnectionSql`; si no muestra lo necesario (p. ej. procedimientos de `duke`), usar `sqlcmd` de solo lectura (`OBJECT_DEFINITION(...)`). Inspeccionar solo los objetos que toca el cambio y preferir una vista o procedimiento existente con contrato verificado antes de escribir SQL nuevo.
- Regenerar el inventario de `docs/database/` con `sql/diagnostico/05-inventario-todas-bases.sql`.

## Comandos

```bash
npm run restore     # dotnet restore + npm ci (web)
npm run build       # dotnet build DukeERP.slnx + tsc -b && vite build && scripts/prepare-iis.mjs
npm run api:run     # API en 0.0.0.0:5030
npm run web:run     # Vite en 0.0.0.0:5173
npm run test        # dotnet test DukeERP.slnx + vitest run
npm run lint:web    # oxlint sobre src/Presentation/Web
```

- API y Web en terminales separadas. La API se suele correr desde Visual Studio (F5): entonces la dirección sale de `src/Presentation/Api/DukeERP.Api/Properties/launchSettings.json`, no del script npm. Si falla el acceso desde la LAN, revisar ambos lugares y reiniciar el proceso.
- `scripts/prepare-iis.mjs` escribe la config de proxy inverso de IIS a partir de `API_PROXY_TARGET` en `.env.production` y falla si `VITE_API_BASE_URL`/`VITE_API_URL` están definidas para producción.
- **Mientras se itera:** solo chequeos puntuales (un archivo Vitest con `npm --prefix src/Presentation/Web run test -- <ruta>`, `dotnet test ... --filter FullyQualifiedName~<Clase>`, o `dotnet build` del proyecto afectado).
- **Una vez, antes de terminar:** `npm run build`, `npm run test` y `npm run lint:web`.

## Convenciones de código

- `.editorconfig`: CRLF, UTF-8, salto de línea final; 4 espacios en C#/csproj/props, 2 en JSON/YAML/JS/TS/CSS/Markdown.
- C#: namespaces de archivo, nullable y implicit usings activados (`Directory.Build.props`), `TreatWarningsAsErrors=true` con `AnalysisLevel=latest-recommended`: un warning rompe el build. PascalCase en miembros públicos, camelCase en locales.
- React: componentes en PascalCase (`TechnicalStatusPage.tsx`), hooks y stores `useCamelCase`.
- Selecciones relacionales o con búsqueda: `components/ui/SearchableSelect.tsx` (SlimSelect), nunca `<select>` nativo. Si la entidad se puede crear desde el flujo, poner una acción de creación rotulada dentro del desplegable y autoseleccionar lo creado.
- Frontend en la migración: priorizar teléfonos y tabletas (controles táctiles, estados de carga/vacío/error/confirmación, evitar doble envío, conservar lo escrito si falla).

## Commits y PR

Asuntos cortos, imperativos y acotados (p. ej. `Add customer health endpoint`). Commits enfocados. Los PR explican intención e impacto en la arquitectura, listan los comandos de validación, enlazan la spec y llevan capturas si cambia la UI.

## Clave diaria

Cuando el usuario diga `dame la clave` o pida la clave de hoy, calcularla para la fecha actual en la zona `America/Santo_Domingo`: `tarea0` + (día del mes × 2, con al menos dos dígitos) + `77` + número del día de la semana (domingo = 1 … sábado = 7) + `88`. Conservar el cero fijo de `tarea0`. Ejemplo: miércoles 16 → `tarea03277488`.
