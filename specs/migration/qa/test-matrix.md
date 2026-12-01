# Matriz de cobertura integral: pedidos y cotizaciones

La tabla conserva la propuesta inicial de cobertura integral 1B y sus pendientes históricos. Las ejecuciones y correcciones del alcance técnico 1A están en [validación final](final-validation.md), basada en la [especificación compartida](../orders-quotes-spec.md). Ese informe prevalece sobre los estados iniciales de incidencias abajo; no convierte los casos integrales pendientes en aprobados.

| ID | Prioridad | Caso | Esperado a confirmar | Responsable ante incidencia | Estado |
|---|---|---|---|---|---|
| PQ-01 | P0 | Alta con cliente/productos válidos y posterior lectura | Cabecera, líneas, totales, número y contexto persistidos según contrato | Backend | Pendiente |
| PQ-02 | P0 | Precio con ITBIS incluido, descuentos y redondeos límite | Coincidencia decimal con casos vigentes de investigación; backend recalcula | Investigación/backend | Parcial automatizado histórico |
| PQ-03 | P0 | Producto exento, cliente sin ITBIS, cambio de cliente | Recalcular todas las líneas conforme regla verificada | Investigación/backend/frontend | Parcial automatizado histórico |
| PQ-04 | P0 | Falta cliente, condición, vendedor, producto; duplicados; cantidades/precios/descuentos extremos | Error consistente sin persistencia parcial | Backend | Validación de pedidos parcial automatizada |
| PQ-05 | P0 | Estado activo/procesado/anulado y transición permitida/prohibida | API y UI aplican la misma matriz; estado final coherente | Investigación/backend/frontend | Pendiente |
| PQ-06 | P0 | Permisos crear/modificar/anular/imprimir separados | API deniega acceso y UI ofrece sólo acciones permitidas, incluyendo create sin modify | Backend/frontend | Hallazgo QA-BASE-002 abierto |
| PQ-07 | P0 | Doble toque, F10 repetido, reintento tras timeout | No duplicar documento según política de idempotencia acordada | Backend/frontend | Pendiente definición |
| PQ-08 | P0 | Modificación/anulación simultánea y convivencia con legacy | Sin actualización perdida ni modificación de estado cerrado | Backend | Pendiente entorno y regla |
| PQ-09 | P0 | Error intermedio SQL y rollback | No deja cabecera/detalle/secuencia/efectos parciales incorrectos | Backend | Pendiente entorno autorizado |
| PQ-10 | P0 | Empresa/sucursal ajena, documento repetido entre contextos | Aislamiento, numeración y permisos coherentes con contexto | Investigación/backend | Pendiente |
| PQ-11 | P1 | Selección/creación contextual de cliente y búsqueda de productos | SlimSelect buscable; entidad recién creada seleccionada; foco y teclado táctil correctos | Frontend | Hallazgo QA-BASE-003 abierto |
| PQ-12 | P1 | Edición y eliminación de líneas; productos repetidos | Totales consistentes; regla de consolidar/rechazar verificada | Investigación/frontend | Pendiente |
| PQ-13 | P1 | Red lenta, sin resultados, error catálogo y fallo al guardar | Carga/vacío/error visibles; formulario conserva entradas tras fallo | Frontend | Pendiente |
| PQ-14 | P1 | Historial, filtros, paginación, reapertura, impresión | Contratos, datos y permisos correctos; salida web y PDF acordados | Backend/frontend | Parcial contrato simulado pedidos |
| PQ-15 | P1 | Conversiones a pedido/factura y efectos inventario/cartera | Sólo flujos expresamente especificados; sin asumir alcance histórico | Investigación/backend | Pendiente alcance |
| PQ-16 | P1 | Navegación, foco, etiquetas, lector/teclado y touch | Acciones alcanzables, diálogos accesibles y errores asociados | Frontend | Pendiente |

## Dispositivos y tamaños

Propuesta integral: móvil 390×844 y 360×800; tablet 768×1024 y 1024×768; escritorio 1440×900. En el corte 1A se comprobó emulación 390×844, 768×1024, 1024×768, 1280×800 táctil y 1440×900, con alcance diferente por tamaño documentado en [validación final](final-validation.md). 360×800 y dispositivos físicos no se comprobaron. Completar teclado en pantalla, flujos por tamaño y accesibilidad sin extrapolar las mediciones de distribución a todos los casos.

## Condiciones de ejecución

Por instrucción expresa vigente del usuario, **ninguna prueba debe modificar bases de datos**, aunque sea en una transacción con rollback o en otro entorno. Los casos que normalmente implican altas, cambios, anulaciones, locks o numeración sólo pueden probarse con dobles, memoria o simulación sin SQL real. Las consultas SQL deben ser exclusivamente de lectura y revisarse antes de ejecución. No activar la variable de pruebas SQL sin comprobar la seguridad de la suite. No usar la interfaz real para guardar/anular ni para iniciar sesión si ello genera auditoría persistente. La evidencia de sólo lectura y las simulaciones no certifican persistencia real. Vincular cada caso con la regla y objeto SQL verificados, distinguiendo confirmado/inferido/pendiente.

Una incidencia incluye ID, severidad, responsable, versión/entorno, pasos, esperado, obtenido, evidencia y resultado de repetición. Tras una corrección ejecutar el caso afectado, las regresiones relacionadas y los tres comandos obligatorios. QA aprueba únicamente el alcance con criterios cumplidos y sin bloqueantes conocidos.
