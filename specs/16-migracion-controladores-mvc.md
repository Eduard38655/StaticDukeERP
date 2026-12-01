# SPEC 16 — Migración de Minimal API a controladores MVC

> **Estado:** Borrador · **Depende de:** SPEC 03 y SPEC 04 · **Fecha:** 2026-08-28
> **Objetivo:** Reemplazar todos los endpoints Minimal API de DukeERP por controladores ASP.NET Core MVC sin cambiar sus rutas, códigos HTTP ni contratos JSON públicos.

## Alcance

**Incluido:**

- Migrar System, Platform, Accounting, Users, Employees, Customers e Inventory a controladores MVC.
- Registrar `AddControllers()` y `MapControllers()` y retirar todos los mapeos Minimal.
- Conservar rutas, verbos, parámetros, respuestas JSON, códigos HTTP, nombres OpenAPI y `ProblemDetails`.
- Reemplazar el filtro de capacidades por un filtro/atributo MVC equivalente.
- Mantener OpenAPI y Scalar.

**Fuera de alcance:**

- Normalizar rutas o cambiar contratos.
- Cambiar Domain, Application, Infrastructure o SQL.
- Añadir autenticación, endpoints o CRUD nuevos.
- Rediseñar React.

## Modelo de datos

No se introducen entidades ni DTOs de negocio. Los controladores reutilizan los contratos existentes y convierten `Domain.Error` a `ProblemDetails` manteniendo `traceId` y los códigos actuales.

## Plan de implementación

1. Crear pruebas de caracterización con xUnit y `WebApplicationFactory`.
2. Habilitar MVC y migrar System.
3. Migrar Platform y su autorización por capacidades.
4. Migrar Accounting.
5. Migrar Users, Employees, Customers e Inventory.
6. Retirar extensiones Minimal y actualizar documentación.
7. Ejecutar pruebas, build y verificación OpenAPI/Scalar.

## Criterios de aceptación

- [ ] Todos los endpoints responden en las mismas rutas, verbos, status y JSON.
- [ ] No quedan mapeos Minimal, `IResult`, `TypedResults` ni `IEndpointFilter`.
- [ ] Los errores mantienen `ProblemDetails` y `traceId`.
- [ ] La autorización por capacidad conserva su comportamiento.
- [ ] OpenAPI y Scalar siguen operativos.
- [ ] Las pruebas y `npm run build` terminan correctamente.

## Decisiones

- **Sí:** controladores MVC por módulo.
- **Sí:** compatibilidad HTTP total.
- **Sí:** pruebas de caracterización antes de retirar cada endpoint.
- **No:** convivencia permanente con Minimal API.
- **No:** normalizar rutas en esta migración.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| `[ApiController]` altera validación o status | Pruebas de caracterización y configuración explícita. |
| Los puertos SQL dificultan pruebas | Fakes de Application en `WebApplicationFactory`. |
| Se debilita la autorización | Pruebas de cabeceras, errores, denegación y concesión. |

## Qué no está incluido

- Cambios de rutas, contratos, reglas de negocio, SQL o autenticación.
