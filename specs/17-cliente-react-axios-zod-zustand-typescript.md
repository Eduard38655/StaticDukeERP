# SPEC 17 — Cliente React tipado con Axios, Zod y Zustand

> **Estado:** Borrador · **Depende de:** SPEC 16 · **Fecha:** 2026-08-28
> **Objetivo:** Migrar todo el código de aplicación React a TypeScript estricto y sustituir TanStack Query, Fetch, Context y Orval por Axios, contratos Zod manuales y stores Zustand por módulo.

## Alcance

**Incluido:**

- Convertir todos los `.js/.jsx` de `src` a `.ts/.tsx` con TypeScript estricto.
- Crear cliente Axios compartido, errores normalizados y schemas/tipos manuales.
- Crear stores Zustand por módulo y persistir solamente la sesión.
- Validar requests y responses con Zod.
- Retirar TanStack Query, Query DevTools, Fetch compartido, UserContext, Orval y cliente generado.
- Mantener UI, navegación y rutas existentes.

**Fuera de alcance:**

- Rediseño visual o nuevas funciones CRUD.
- Autenticación con tokens.
- Caché persistente o nuevas pantallas de negocio.

## Modelo de datos

- `sesionSchema` modela `{ employeeCode, username, role }`.
- `problemaApiSchema` modela `ProblemDetails`.
- `ErrorApi` distingue errores HTTP/red de `ErrorContratoApi`.
- Cada store expone datos, carga, error y acciones explícitas.
- Axios usa el usuario de sesión y sucursal/terminal de variables Vite.

## Plan de implementación

1. Restaurar configuración TypeScript.
2. Añadir Axios, Zustand, Vitest y Axios Mock Adapter.
3. Migrar usuarios/login y sesión.
4. Migrar empleados y clientes.
5. Migrar Platform, Accounting y System.
6. Convertir entradas, layouts y archivos restantes.
7. Retirar dependencias antiguas y activar `allowJs: false`.
8. Añadir pruebas, documentación y validaciones finales.

## Criterios de aceptación

- [ ] No existen `.js/.jsx` bajo `src`.
- [ ] TypeScript compila en modo estricto.
- [ ] Todo HTTP usa Axios y toda frontera usa Zod.
- [ ] Las respuestas incompatibles no entran a los stores.
- [ ] Solo la sesión se persiste y nunca la contraseña.
- [ ] Existen stores separados por módulo.
- [ ] Las búsquedas no permiten respuestas antiguas sobrescribir las nuevas.
- [ ] Pruebas, build y lint terminan sin errores.

## Decisiones

- **Sí:** TypeScript estricto, Zod manual, Axios y Zustand por módulo.
- **Sí:** sesión persistida y cabeceras operativas derivadas de sesión/entorno.
- **No:** TanStack Query, Orval, Fetch directo, Context de usuario o tipos duplicados.
- **No:** replicar una caché persistente de TanStack.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| Zustand no deduplica como TanStack | Recarga explícita y control de solicitudes fuera de orden. |
| Schemas manuales divergen | Validación de cada frontera y pruebas Vitest. |
| Casing tolerado por Windows falla en CI | Verificación TypeScript/Vite. |

## Qué no está incluido

- Rediseño visual, tokens, nuevas funciones, autenticación avanzada o persistencia de datos remotos.
