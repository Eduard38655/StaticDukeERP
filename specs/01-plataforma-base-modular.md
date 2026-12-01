# SPEC 01 — Plataforma base modular DukeERP

> **Estado:** Obsoleto · **Depende de:** `C:\Users\ce_19\OneDrive\Documentos\duke\PLAN.md` · **Fecha:** 2026-08-22
> **Objetivo:** Crear la base ejecutable de DukeERP como monolito modular en .NET 10 con Minimal API, Dapper y una presentación React preparada para implementar módulos de negocio de forma independiente.

> Esta SPEC documenta la estructura anterior. La arquitectura vigente separa
> Domain, Application e Infrastructure en proyectos Class Library y elimina
> BuildingBlocks y los proyectos de pruebas por decisión del propietario.

## Por qué existe este SPEC

DukeERP se construirá módulo por módulo sobre una base SQL Server cuya lógica está concentrada en vistas y Stored Procedures. Antes de implementar Identity o cualquier proceso de negocio se necesita una plataforma ejecutable que fije los límites de Clean Architecture, la integración con Dapper, el contrato HTTP y la estructura de presentación.

## Alcance

**Incluido:**

- Crear `C:\Users\ce_19\source\repos\DukeERP` e inicializar Git.
- Crear `DukeERP.slnx` con .NET 10 y nullable reference types.
- Crear `src/BuildingBlocks/DukeERP.BuildingBlocks` para resultados, errores y abstracciones técnicas compartidas.
- Crear `src/BuildingBlocks/DukeERP.Data` para Dapper, `Microsoft.Data.SqlClient`, opciones y fábrica de conexiones.
- Crear `src/Modules/README.md` con la plantilla modular obligatoria.
- Crear `src/Presentation/Api/DukeERP.Api` como ASP.NET Core Minimal API.
- Configurar OpenAPI, `ProblemDetails`, health checks y logging.
- Exponer endpoints técnicos de salud e información de versión.
- Crear `src/Presentation/Web` con React, Vite y TypeScript estricto.
- Configurar Tailwind CSS y shadcn/ui.
- Configurar TanStack Router y TanStack Query.
- Usar hooks de React y Context para estado local o transversal.
- Configurar Orval para generar contratos, cliente HTTP y hooks desde OpenAPI.
- Reservar `Presentation/Mobile`, `Presentation/Desktop` y `Presentation/Shared` mediante documentación.
- Configurar xUnit para pruebas unitarias, arquitectura, integración y contratos.
- Configurar Vitest, Testing Library y Playwright para Web.
- Configurar `.editorconfig`, análisis estático, warnings as errors, ESLint y Prettier.
- Añadir configuración por ambiente sin secretos.
- Dejar API y Web ejecutables con una pantalla técnica que confirme el estado de la API.

**Fuera de alcance:**

- Identity, usuarios, JWT, roles y permisos.
- Módulos de negocio o endpoints sobre `duke`.
- Conexión real obligatoria a SQL Server.
- Modificaciones de tablas, vistas, funciones, procedimientos o datos.
- Migraciones SQL.
- Aplicaciones Mobile o Desktop ejecutables.
- Despliegue, hosting y CI/CD.
- Credenciales reales o secretos versionados.
- Componentes visuales definitivos del ERP.

## Estructura prevista

```text
DukeERP/
├── DukeERP.slnx
├── global.json
├── Directory.Build.props
├── .editorconfig
├── README.md
├── specs/
│   └── 01-plataforma-base-modular.md
├── src/
│   ├── BuildingBlocks/
│   │   ├── DukeERP.BuildingBlocks/
│   │   └── DukeERP.Data/
│   ├── Modules/
│   │   └── README.md
│   └── Presentation/
│       ├── Api/
│       │   └── DukeERP.Api/
│       ├── Web/
│       ├── Mobile/
│       │   └── README.md
│       ├── Desktop/
│       │   └── README.md
│       └── Shared/
│           └── README.md
└── tests/
    ├── Architecture/
    └── Platform/
        ├── Unit/
        ├── Integration/
        └── Contract/
```

Cada módulo posterior seguirá esta estructura:

```text
Modules/<Module>/
├── Domain/
├── Application/
├── Infrastructure/
└── Contracts/
```

## Modelo de datos y contratos base

Este SPEC no introduce ni modifica estructuras en SQL Server.

Contratos técnicos:

```text
SqlConnectionOptions
└── ConnectionStringName = "Duke"

ISqlConnectionFactory
└── OpenConnectionAsync(CancellationToken) -> DbConnection abierta

ApiInfoResponse
├── Name
├── Version
├── Environment
└── UtcTime
```

Configuración backend:

```text
ConnectionStrings:Duke
ASPNETCORE_ENVIRONMENT
Logging
```

Configuración frontend:

```text
VITE_API_BASE_URL
```

Endpoints técnicos:

```text
GET /health/live
GET /api/system/info
```

`GET /health/live` devuelve HTTP 200 cuando el proceso está activo. `GET /api/system/info` devuelve `ApiInfoResponse`.

La cadena de conexión no tendrá un valor real en archivos versionados. `ISqlConnectionFactory` quedará preparado, pero SPEC 01 no abrirá una conexión real. Dapper no aparecerá en módulos, API ni Web. TanStack Query administrará el estado del servidor. `useState`, `useReducer` y Context administrarán estado local o transversal. Los contratos TypeScript se generarán con Orval.

## Plan de implementación

1. Crear el directorio raíz, inicializar Git y añadir README y archivos ignore.
2. Crear `DukeERP.slnx`, `global.json` y los proyectos .NET 10.
3. Configurar `Directory.Build.props`, nullable, implicit usings, warnings as errors, análisis estático y `.editorconfig`.
4. Implementar en BuildingBlocks los contratos de resultados y errores sin dependencias de infraestructura.
5. Configurar Dapper y `Microsoft.Data.SqlClient` en `DukeERP.Data`.
6. Implementar `SqlConnectionOptions` e `ISqlConnectionFactory` sin abrir conexiones durante el arranque.
7. Crear la Minimal API con composition root pequeño, `ProblemDetails`, OpenAPI, logging y configuración por ambiente.
8. Implementar `GET /health/live` y `GET /api/system/info` con resultados tipados.
9. Añadir el patrón `AddPlatformServices` y `MapSystemEndpoints`.
10. Documentar en `src/Modules/README.md` cómo registrar servicios y endpoints de cada módulo.
11. Crear pruebas xUnit de BuildingBlocks, configuración, endpoints y reglas de arquitectura.
12. Crear `src/Presentation/Web` con React, Vite, TypeScript estricto y npm.
13. Configurar Tailwind y shadcn/ui con una base neutral y accesible.
14. Configurar TanStack Router con rutas tipadas y layout raíz.
15. Configurar TanStack Query y el manejo uniforme de errores HTTP.
16. Implementar el estado técnico local con hooks de React, sin store global.
17. Configurar Orval y generar el cliente en `src/api/generated`.
18. Crear la pantalla técnica que consulte `/api/system/info` y muestre estado, versión y ambiente.
19. Configurar Vitest y Testing Library para componentes, navegación y consumo de API.
20. Configurar Playwright para verificar el arranque integrado de API y Web.
21. Crear documentación en `Presentation/Mobile`, `Presentation/Desktop` y `Presentation/Shared`.
22. Añadir scripts raíz para restaurar, compilar, ejecutar y probar backend y frontend.
23. Ejecutar restauración, builds, análisis y pruebas, y documentar los comandos en README.

## Criterios de aceptación

- [x] `DukeERP.slnx` abre y restaura con .NET SDK 10.
- [x] `dotnet build DukeERP.slnx` termina sin errores ni advertencias.
- [x] La solución contiene BuildingBlocks, Data, Minimal API y los proyectos de pruebas definidos.
- [x] Los módulos futuros podrán mantener Domain/Application sin dependencias de Dapper, SQL Server o Presentation.
- [x] Dapper y `Microsoft.Data.SqlClient` solo se referencian desde `DukeERP.Data`.
- [x] No existe ninguna referencia a Entity Framework.
- [x] La API inicia sin requerir credenciales reales de SQL Server.
- [x] `GET /health/live` devuelve HTTP 200.
- [x] `GET /api/system/info` devuelve nombre, versión, ambiente y hora UTC.
- [x] Los errores HTTP usan `ProblemDetails`.
- [x] OpenAPI incluye los endpoints técnicos.
- [x] Orval genera el cliente TypeScript desde OpenAPI.
- [x] `npm install` produce un `package-lock.json` versionado.
- [x] `npm run build` compila React con TypeScript estricto.
- [x] React utiliza TanStack Router y TanStack Query en sus responsabilidades definidas.
- [x] No se instala Zustand, Redux ni otra librería global de estado.
- [x] La pantalla técnica muestra online, versión y ambiente cuando la API responde.
- [x] La pantalla técnica muestra offline sin romper la aplicación cuando la API no responde.
- [x] Tailwind y shadcn/ui funcionan sin estilos específicos de módulos de negocio.
- [x] `dotnet test DukeERP.slnx` completa las pruebas backend.
- [x] Vitest y Testing Library completan las pruebas Web.
- [x] Playwright confirma el arranque integrado de API y Web.
- [x] Las pruebas de arquitectura impiden dependencias prohibidas.
- [x] No hay credenciales, tokens, cadenas reales ni secretos en Git.
- [x] Mobile y Desktop contienen solo documentación.
- [x] `src/Modules/README.md` define la plantilla modular obligatoria.
- [x] El README raíz documenta restauración, ejecución, generación del cliente y pruebas.

## Decisiones

- **Sí:** .NET 10 y `DukeERP.slnx`, porque el SDK 10.0.302 está instalado.
- **Sí:** monolito modular con Clean Architecture y módulos verticales.
- **Sí:** ASP.NET Core Minimal API con Route Groups.
- **No:** controladores MVC.
- **Sí:** Dapper sobre `Microsoft.Data.SqlClient`.
- **No:** Entity Framework, scaffolding y migraciones automáticas.
- **Sí:** React con Vite y TypeScript estricto.
- **No:** Next.js.
- **Sí:** TanStack Router para rutas tipadas.
- **Sí:** TanStack Query para estado del servidor.
- **Sí:** hooks de React y Context para estado local o transversal.
- **No:** Zustand, Redux u otro store global sin un caso real.
- **Sí:** Tailwind y shadcn/ui.
- **Sí:** Orval para contratos, cliente y hooks desde OpenAPI.
- **Sí:** npm y `package-lock.json`.
- **Sí:** xUnit, Vitest, Testing Library y Playwright.
- **Sí:** warnings as errors, analizadores y pruebas de arquitectura.
- **No:** conexión obligatoria a `duke` en SPEC 01.
- **No:** Identity, módulos de negocio, Mobile/Desktop ejecutables, despliegue o CI/CD.

## Riesgos

| Riesgo | Mitigación |
|---|---|
| Herramientas antiguas no entienden `.slnx` | Fijar .NET SDK 10 mediante `global.json` y documentar Visual Studio compatible. |
| Orval depende de OpenAPI accesible | Proveer un script que valide o inicie la API antes de generar el cliente. |
| Cambios futuros en paquetes frontend | Usar versiones estables y comprometer `package-lock.json`. |
| Dapper queda configurado sin validar `duke` | La primera prueba SQL será obligatoria en el SPEC del primer módulo con datos. |
| BuildingBlocks se convierte en contenedor genérico | Permitir solo contratos técnicos usados por más de un módulo. |
| Context se usa como store indiscriminado | Limitarlo a estado transversal estable y mantener estado remoto en TanStack Query. |
| Playwright requiere navegadores | Documentar el comando de instalación y reportar cualquier fallo del runtime. |
| Puertos de API o Vite ocupados | Configurar URLs mediante variables de ambiente. |
| `PLAN.md` está fuera del repositorio | Referenciar su ruta y evitar copias divergentes. |

## Qué no está incluido

- Identity y autorización.
- Acceso real a la base `duke`.
- Módulos operativos del ERP.
- Cambios SQL.
- Mobile o Desktop ejecutables.
- Despliegue y CI/CD.

Cada elemento excluido deberá tener su propio SPEC antes de implementarse.
