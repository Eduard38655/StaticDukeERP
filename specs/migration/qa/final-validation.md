# Validación de pedidos y cotizaciones: corte 1A

Fecha: 2026-10-16. Especificación: [pedidos y cotizaciones](../orders-quotes-spec.md). QA especializada realizó la línea base y primeras reproducciones; coordinación completó las correcciones y repeticiones de navegador. El código de 1A está implementado y los controles enumerados pasan. La cobertura de interacción no equivale a certificación comercial completa; 1B sigue pendiente. No se modificó ninguna base de datos ni se ejecutó el API real para operaciones mutantes.

## Entorno y resultados

Pruebas automatizadas en Windows con .NET 10 y Vitest, sin activar pruebas SQL opcionales. Chromium mediante Chrome DevTools MCP sobre el [harness aislado](browser-harness.md): UI real en 5199 y respuestas sintéticas en 5198, sin upstream ni cliente SQL. Los orígenes API observados fueron exclusivamente 5199. El estado y los documentos de ejemplo se guardan sólo en memoria. Sus importes no validan independientemente la fórmula de negocio.

| Comprobación | Resultado observado |
| --- | --- |
| `npm run test` | Salida 0: backend 205 aprobadas, 5 omitidas; frontend 173 aprobadas en 22 archivos. Las omitidas son SQL opcionales de otros módulos. |
| `npm run build` | Salida 0 en el estado final: solución .NET sin warnings/errores, TypeScript y bundle/PWA/IIS generados. Avisos de chunk mayor de 500kB y duración del plugin PWA; no fallos de compilación. |
| `npm run lint:web` | Salida 0; conserva avisos de efectos React, exportaciones Fast Refresh y componentes compartidos. No equivale a una ejecución sin warnings. |
| A4 precisión API y frontend | Nuevos tests con dobles verifican escala 2, límites, rechazo previo a abrir SQL y suma de centésimas sin redondear un borrador inválido. Cantidad 0.125 también rechazada en navegador. |
| A5 cancelación de cotización | Tests fake verifican recurso compartido con Update, existencia/estado bajo lock, liberación tras éxito/error/cancelación y exclusión de actualización concurrente web simulada. No se ejecutó un lock ni procedimiento real. |
| A1/A1b navegación | Rutas pedido/cotización permanecen abiertas; enlace Cotización del menú móvil navega correctamente. Escritorio presenta los tres accesos permitidos. Sin permisos ambas rutas se deniegan; print sin permiso se deniega; sesión ausente y cambio obligatorio de clave conservan redirecciones. [Evidencia de permisos](../evidence/qa-permissions.json). |
| A2 permisos de alta | Escenario createOnly ofrece Procesar, permite alta sintética y conserva confirmación sin redirigir a impresión prohibida. Documento procesado cargado desde historial deshabilita Guardar cambios y campos editables. No es una matriz exhaustiva de todas las combinaciones de permisos. |
| A3/A3b selectores | Cliente/producto/condición funcionan mediante hoja táctil; SlimSelect de escritorio conserva condición 1 y formato 1 al llegar opciones. Alta contextual sintética crea cliente 9010 con un POST y lo selecciona. Cambio 1024→1440 con las mismas capacidades del dispositivo conserva cliente/condición/formato. [Mediciones y documento terminal](../evidence/qa-selectors-final.json). |
| A6 doble envío/error | Pedidos: clic+F10 durante demora 1500ms produce un POST fallido; borrador conservado y reintento exitoso con dos F10 produce un POST. Cotización: mismo caso produce un POST 503; cliente/línea/comentario permanecen; reintento con dos F10 produce un POST y confirmación EQA000001. Sólo cubre solicitudes en curso; no idempotencia tras respuesta perdida. |
| A7/A7b distribución | Medición de ambos formularios en 768×1024, 1024×768 y 1280×800 táctiles, y 1440×900 escritorio: sin desbordamiento horizontal del contenido principal. A 390×844 se probaron selección, línea, error y reintento; cotización con nombre largo y error mide main.clientWidth=main.scrollWidth=390 tras corrección. [Mediciones](../evidence/qa-viewports.json). |
| A9 cliente pendiente | Pedido a 768×1024: escribir 9002 conservando cliente resuelto 9001 y pulsar F10 sin blur muestra la petición de confirmar código y no emite mutación. |
| Historial | Pedido procesado GQA000002 abierto desde historial queda de consulta, conserva formato y no permite guardar. No se certifican filtros, paginación, impresión física ni todos los ciclos de edición/anulación por este caso. |

Emulación, DPR 1, no dispositivos físicos. 390×844 mobile/touch; tablets con touch y orientaciones indicadas; 1440×900 con puntero fino. No se verificaron 360×800, teclado virtual físico, lector de pantalla, impresora real ni equivalencia de FRX. Las mediciones de tamaños grandes cubren disposición y controles, no un flujo completo por cada tamaño. Cambiar isMobile/touch en DevTools puede recargar la página; no se interpreta esa recarga como pérdida de borrador del producto.

Capturas: [móvil sintético](../evidence/qa-quote-390x844.png), [escritorio final con pedido procesado](../evidence/qa-final-desktop-1440x900.png). La captura [escritorio anterior](../evidence/qa-quote-desktop-1440x900.png) corresponde al defecto de selección y no al estado corregido.

## Incidencias y repetición

| ID / severidad / responsable | Reproducción y obtenido | Esperado / corrección | Revalidación |
| --- | --- | --- | --- |
| QA-BASE-001 / alta / backend | Suite baseline: cuatro fallos al materializar InvoiceCustomerRow en fake de prefactura. | El doble debe exponer el contrato de columnas real. Se corrigió exclusivamente el fixture. | Suite final: 205 aprobadas, 0 fallidas. |
| QA-BASE-002 / alta / frontend | createOnly con documento nuevo ocultaba Procesar por exigir modify. | Usar create para nuevo, modify para cargado, igual en F10/productos. | Alta sintética createOnly disponible; guardado sin print permanece en confirmación. |
| QA-BASE-003 / media / frontend | Condición/formato usaban selectores nativos relacionales. | SlimSelect buscable y hoja táctil conforme a AGENTS. | Selectores usados en navegador móvil y escritorio; alta contextual seleccionada. |
| QA-BASE-004 / bloqueante / frontend | Abrir ambas rutas redirigía a prefactura. [Antes](../evidence/qa-a1-before-390x844.png). | Conservar ruta autorizada y controles de sesión/permiso. | Ambas abren; denegaciones y cambio de clave siguen vigentes. |
| QA-1A-005 / alta / frontend | Tras corregir guard, menú aún filtraba sólo prefactura y no ofrecía los módulos. | Ampliar filtro a pedido/cotización respetando canVisit. | Enlaces visibles; navegación móvil ejecutada. Criterio A1b incorporado antes del cambio. |
| QA-1A-006 / media / frontend | A390, cliente largo+error: main.scrollWidth409 con clientWidth390; fieldset/tarjeta medían393.45 dentro de358.4. | Permitir contracción y columna móvil explícita en ambas cabeceras, conservando overflow de dropdowns. | Primera corrección insuficiente; segunda repetición con línea/error da390/390. A7b actualizado. |
| QA-1A-007 / alta / frontend | A1440, llegada de opciones de SlimSelect emitía placeholder y borraba condición/formato. | Datos selected coherentes con value; reafirmar al cambiar hoja/escritorio sin emitir cambio artificial. | Valores1/1 persistentes, creación/selección9010 y cambio1024→1440 verificados; tests frontend pasan. A3b actualizado. |
| QA-1A-008 / alta / frontend | Texto del código cliente podía diferir de selección resuelta al guardar por F10. | Rechazar envío hasta confirmar código; mantener borrador. | Caso9002/9001 no emite POST y presenta mensaje. A9 actualizado. |

## Límites y continuación

No hay bloqueantes conocidos en las correcciones técnicas revalidadas. La aceptación integral A7 (flujo completo por cada tamaño) y la matriz exhaustiva de permisos/historial/impresión siguen con cobertura parcial. No se declara terminada toda la funcionalidad. Continuar los casos restantes mediante dobles seguros; actualizar este informe después de cada ampliación.

1B permanece bloqueada para cambios de reglas esenciales: variantes fiscales históricas, stock/precios especiales, contexto por sucursal, conversiones, concurrencia con legacy e idempotencia duradera. Faltan fuentes de pantallas FoxPro; REA abre el PE pero no dispone de proveedor profundo configurado en este host. La restricción de ninguna escritura SQL impide certificar persistencia real, numeración simultánea o convivencia mutante con el legacy. No debe resolverse instalando objetos SQL ni alterando la base.

Las diferencias deliberadas son búsqueda táctil, alta contextual, navegación web y errores de precisión explícitos. No se cambiaron fórmulas comerciales ni se ratificó la paridad de cálculos porque una prueba histórica pase.
