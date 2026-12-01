# Continuación: acceso legacy, Development y pruebas

Fecha: 2026-10-17. Estado: investigación actualizada y aislamiento de pruebas corregido; registro/recepción/cierre no están listos para implementar. Se releen las instrucciones reemplazadas del usuario, AGENTS raíz/Web y la especificación compartida. Prefactura permanece intacta.

## Acceso comprobado de nuevo

- REA `binary_session`, `open_binary` e `inspect_artifact` responden después del cambio de permisos. El rechazo anterior del cliente quedó resuelto. Ejecutable PE x86 y hash coinciden con la investigación previa. El inventario no recupera formularios ni código FoxPro. El intento profundo `binary_overview` falla con provider_unavailable por motores no configurados/incompatibles. No se instaló ni configuró motor. [Evidencia actual](evidence/rea-access-recheck-2026-10-17.json).
- `observe_native_ui` de REA no admite este host Windows. Se leyó la habilidad Windows Computer Use y sus guías obligatorias; el import oficial `@oai/sky` en node_repl terminó inesperadamente dos veces, sin llegar a observar ventanas ni enviar entradas. No se ejecutó el legacy ni se autenticó.
- La búsqueda acotada en `C:\Sistema_SPS` y `C:\Users\ce_19\source` no encontró SCX/SCT/VCX/VCT/PJX/PJT/MNX del proceso. `C:\Fuentes` no existe. La fuente auxiliar main.PRG refiere `invmanentrada`; no contiene las reglas del formulario de compras. Esto no prueba ausencia de fuentes en otras ubicaciones.
- MCP sigue publicando alias Duke/Duke2/Duke_comun sobre L, disponibles. Tras la autorización del propietario, el destino Duke coincide con Development efectivo; la comprobación real devuelve servidor L y base duke.
- La comprobación inicial literal Development falló con SQL18456. Backend identificó override de User Secrets para Duke hacia L/duke con autenticación integrada; tras la autorización descrita abajo se verificó esa conexión. El proceso del coordinador no declara variables SQL estándar; no se identificó una API activa en la comprobación acotada. [Auditoría de fuentes de configuración](evidence/development-configuration-audit.md).

El propietario respondió «ok» a la autorización solicitada para usar Development efectivo, incluido User Secrets. Se actualizó AGENTS y el recopilador: lee JSON Development y el secreto del proyecto en memoria, sin base/Production ni overrides arbitrarios. La [comprobación nueva](evidence/remaining-effective-development-target.json) obtiene 269 columnas, nueve procedimientos y seis vistas mediante SELECT; conserva aparte el fallo histórico del archivo literal. Se corrigió un conflicto de collations en el UNION del recopilador con COLLATE DATABASE_DEFAULT en la consulta, sin alterar ninguna base. No se solicitaron contraseñas ni se imprimieron cadenas de conexión.

## Corrección de pruebas necesaria para continuar

La [auditoría QA](qa/test-isolation-audit.md) encontró casos SQL optativos que admitían conexiones arbitrarias por entorno y dos casos que llamaban cancelación real esperando rechazo. Se implementó `DevelopmentSqlReadOnlyTestSettings` exclusivamente en tests: requiere `DUKEERP_ENABLE_SQL_READONLY_TESTS=1`, candidato explícito y equivalencia con Development efectivo autorizado (JSON y User Secrets de la API). Errores y omisiones tienen mensajes fijos, sin secretos. La validación sólo construye SqlConnectionStringBuilder; no crea/abre conexiones. Los tests de precedencia usan JSON ficticio en memoria.

Los dos casos de cancelación real tienen omisión fija independiente del entorno. Se conservan los casos con dobles de los servicios/controladores. No se modificaron archivos de Prefactura ni SQL de aplicación. La suite general debe ejecutarse con el flag, las dos variables SQL y ConnectionStrings__Duke vacíos. El gate tiene 36 casos ficticios: 20 de opt-in/equivalencia y 16 de resolución/prelación/errores JSON.

La equivalencia del texto de configuración no demuestra permisos SQL de solo lectura ni protege una regresión futura que agregue comandos: cada prueba viva sigue requiriendo revisión de su SQL y autorización dentro de la restricción. No ejecutar procedimientos comerciales, guardar/anular ni usar rollback para probar escrituras.

## Handoffs listos y gate comercial pendiente

- [Frontend del editor de órdenes](frontend-purchase-order-editor-handoff.md): SlimSelect/PickerSheet, alta contextual de proveedor, selección de unidades, borradores, preservación de entrada y errores; evita componentes de ventas compartidos con Prefactura.
- [Matriz QA de próxima fase](qa/purchase-orders-next-phase.md): 26 casos de orden/edición/recepción/UX y reglas esenciales por confirmar.

La fuente Development ya está autorizada y accesible. Para continuar con comandos reales en el código falta evidencia de las reglas esenciales del formulario (fuentes o análisis/runtime permitido): cálculo de costo/precio, descuentos/impuestos/flete, unidades/conversiones, estados, recepción parcial, numeración/concurrencia y efectos sobre inventario/CxP/contabilidad. La especificación histórica de compras y los parámetros de SP no resuelven por sí solos estas reglas. La nueva revisión de catálogo no encuentra claves foráneas, triggers ni columnas de índices en las dos tablas de órdenes bajo la visibilidad de esta conexión; no equivale a una prueba de unicidad de datos ni de ausencia de escritores dinámicos.

No se presenta el cierre de las consultas de la fase previa como implementación de registro/recepción/cierre. La [revalidación posterior](qa/continuation-test-isolation-validation.md) terminó con test/build/lint correctos: 255 pruebas backend aprobadas y seis omitidas; 189 pruebas frontend aprobadas. El código corregido no cambia las pantallas. Los comandos comerciales siguen pendientes de las puertas anteriores.
