# Menú web de CW7

Fecha: 2026-10-30. Estado: implementado y validado; [QA](migration/qa/menu-cw7-validation.md).

## Objetivo y alcance

Regla nueva solicitada por el usuario: cuando el nombre de usuario de la sesión sea `CW7`, mostrar únicamente `Prefactura` entre las opciones de navegación de negocio del menú web. La regla se aplica en escritorio, tablet y móvil web, con menú expandido, contraído y panel móvil. Los demás usuarios conservan su menú según permisos existentes.

Corrección 2026-10-30 (confirmado por el usuario): el usuario correcto es `CW7`; la primera versión usaba `WC7` y no aplicaba la regla.

Se conserva el menú de cuenta, nombre del usuario, cambiar clave y cerrar sesión. No se modifican autenticación, permisos API, autorizaciones de rutas, navegación por URL directa ni el flujo comercial dentro de Prefactura. No se crea una restricción de seguridad nueva ni se modifica la aplicación móvil nativa. No hay cambios SQL ni estructura o datos de usuarios.

## Evidencia confirmada

- Se leyeron `AGENTS.md` raíz y `src/Presentation/Web/AGENTS.md`.
- `MenuBar.tsx` contiene el catálogo con entrada `Prefactura`, ruta `/inventario/prefactura`, y un único filtro `visibleItems` con `canVisit(session, item.route)` antes de agrupar. Sus grupos alimentan los modos de navegación del componente.
- `useAppStore` contiene `sesion`; `Sesion` incluye `username`. `UserMenu.tsx` consume la misma sesión y mantiene separadas las opciones de cuenta.
- `modules/security/access.ts` controla permisos/rutas por capacidad y sesión; no debe usarse para incorporar una ocultación exclusivamente visual.
- MCPConnectionSql revalidado mediante llamadas reales: alias `Duke` disponible, servidor `L`, base `duke`; coincide con `appsettings.Development.json` más User Secrets, verificados en memoria sin mostrar conexión ni credenciales. Metadatos de `dbo.nomdbfautenticacion`: `codemp int` y `nomusu_normalizado nvarchar`. No se consultaron registros personales ni se modificó SQL.
- Se reutiliza [la evidencia REA de esta sesión](migration/evidence/prefacturas-web-investigation-2026-10-30.md): mismo ejecutable legacy identificado y límites estáticos documentados. Esta es una regla nueva explícita de interfaz; no se deduce una regla legacy ni se requiere reanalizar el artefacto.

## Contrato de implementación

Comparar el `username` de la sesión normalizado con `trim()` y una conversión estable a mayúsculas: `CW7`, `cw7`, `Cw7` y espacios externos representan el mismo usuario. No comparar con `displayName`, código de empleado, texto del formulario de login ni una copia en almacenamiento local.

Aplicar la condición en un único punto del filtrado del menú, manteniendo también `canVisit`. Para CW7 solo pasa la ruta exacta `/inventario/prefactura`; los demás elementos se excluyen antes de construir grupos y subcategorías, evitando secciones vacías y diferencias entre modos. La condición se deriva de la sesión vigente en cada render, por lo que cambiar de usuario actualiza el menú sin recargar la página. Puede extraerse un helper de visibilidad de menú si mejora claridad y pruebas, conservando separada la autorización de rutas.

## Criterios de aceptación

1. Con sesión CW7 válida, el menú de negocio muestra únicamente Prefactura y el grupo que la contiene.
2. La comparación acepta diferencias de mayúsculas/minúsculas y espacios externos; nombres como `CW70` o nombres visibles que contengan `CW7` no activan la regla.
3. El resultado es coherente en menú expandido/contraído y panel móvil/tablet; Prefactura sigue navegando a su ruta habitual y se conserva el cierre del panel al navegar.
4. Cuenta, cambiar clave y salir permanecen disponibles mediante `UserMenu`.
5. Otra sesión conserva exactamente las opciones permitidas actuales. Una sesión ausente, expirada o con cambio de clave obligatorio conserva la protección existente.
6. Cambiar la sesión entre CW7 y otro usuario actualiza la navegación sin contaminación de la restricción.
7. No cambian permisos API, guardado de prefacturas, numeración ni tablas.
8. Ejecutar `npm run test`, `npm run build` y `npm run lint:web`; documentar resultados y los tamaños de UI realmente verificados.

## Validación

El cambio se limita al filtro compartido de `MenuBar.tsx`, manteniendo los controles de sesión y permisos. Las 19 pruebas del menú aprobaron; el pase global aprobó 469 pruebas backend (10 optativas omitidas) y 331 frontend. Compilación y lint aprobados; se conservan los avisos previos no bloqueantes. La cobertura fue de inspección de componentes y renderizado SSR de ambas navegaciones, sin pruebas reales de navegador o tamaños de pantalla. No se modificaron datos ni estructura SQL.
