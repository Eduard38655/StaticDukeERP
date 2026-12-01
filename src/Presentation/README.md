# Presentaciones de DukeERP

La solución separa los clientes de presentación del backend para que el mismo
API pueda servir a Web, Mobile y Desktop. Cada cliente se implementará como un
proyecto independiente y consumirá contratos HTTP, no tablas ni Stored
Procedures directamente.

```text
src/Presentation/
├── Api/       # ASP.NET Core MVC con controladores
├── Web/       # React + TypeScript (cliente actual)
├── Mobile/    # React Native + Expo (login y pre-facturas de taller)
└── Desktop/   # Cliente de escritorio futuro
```

## Reglas comunes

- La API es la única frontera autorizada para acceder a SQL Server.
- Los clientes usan contratos versionados y manejo uniforme de errores
  `ProblemDetails`.
- La autenticación, autorización y permisos se validan en la API; el cliente
  solo refleja las capacidades que recibe.
- La lógica de negocio no se duplica en las presentaciones. Las validaciones
  de experiencia de usuario pueden repetirse, pero la API es la autoridad.
- Cada cliente debe organizarse por módulos verticales (`technical`, `users`,
  `customers`, etc.) y no por una carpeta global de componentes de negocio.
- Las lecturas y comandos siguen los contratos del módulo y, detrás de la API,
  respetan vistas y Stored Procedures existentes.

## Estado

`Web` es el cliente principal. `Mobile` (React Native + Expo) cubre login y
pre-facturas de taller; ver `Mobile/README.md`. `Desktop` sigue siendo un punto
de extensión documentado para futuras SPEC.
