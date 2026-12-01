# DukeERP

ERP modular construido con .NET 10, ASP.NET Core MVC, Dapper y React.

## Arquitectura

La solución usa Clean Architecture separada por proyectos Class Library:

```text
src/
├── Domain/
│   └── DukeERP.Domain/
├── Application/
│   └── DukeERP.Application/
├── Infrastructure/
│   └── DukeERP.Infrastructure/
└── Presentation/
    ├── Api/DukeERP.Api/
    ├── Web/
    ├── Mobile/
    └── Desktop/
```

Las dependencias avanzan en una sola dirección:

```text
Domain
  ↑
Application
  ↑
Infrastructure
  ↑
Presentation.Api
```

- `Domain`: entidades, objetos de valor, errores, resultados y reglas puras.
- `Application`: casos de uso y contratos que necesita el negocio.
- `Infrastructure`: Dapper, SQL Server, vistas, Stored Procedures y servicios externos.
- `Presentation`: API y clientes Web, Mobile o Desktop.

Cada proyecto contiene una carpeta `Modules`. Un módulo futuro, por ejemplo
`Customers`, se distribuye de esta manera:

```text
Domain/Modules/Customers
Application/Modules/Customers
Infrastructure/Modules/Customers
Presentation/Api/Modules/Customers
Presentation/Web/src/modules/customers
```

`Modules` contiene únicamente módulos reales del sistema. Las abstracciones y
utilidades técnicas se mantienen fuera de esa carpeta, en ubicaciones como
`Common`, `Abstractions`, `Persistence` o `Program.cs`.

## Principios

- ASP.NET Core MVC con controladores por módulo.
- Dapper y `Microsoft.Data.SqlClient` únicamente en Infrastructure.
- Sin Entity Framework.
- Vistas para consultas y Stored Procedures para procesos existentes.
- Sin credenciales ni cadenas de conexión reales en el repositorio.
- Sin Docker.

## Comandos

```bash
# Iniciar la demostración web estática
npm run web:run

# Compilar los archivos estáticos de la web
npm run build:web

# Ejecutar pruebas de la web
npm run test:web

# Analizar el frontend
npm run lint:web
```

## Demostración web estática

La aplicación React conserva los módulos y su diseño, pero usa información
ficticia generada por los contratos de la interfaz y guarda las operaciones
de demostración en el almacenamiento local del navegador. No llama a la API
ni a bases de datos.

```bash
npm run web:run
npm run build:web
npm run lint:web
```

En el login, correo y contraseña de demostración: `example@gmail.com`.
El acceso es solo una simulación local; no protege información real. El backend
se conserva como código, pero sus archivos `appsettings` ya no incluyen
conexiones. Para volver a conectar una API haría falta configurar un entorno
seguro por separado y adaptar explícitamente el modo estático.
