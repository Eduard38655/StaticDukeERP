# Frontend: implementación fase 1A

Fecha: 2026-10-16. Fuente normativa: [especificación compartida](orders-quotes-spec.md). Se leyó el contrato final comunicado por backend antes de implementar. Este documento actualiza el diagnóstico inicial de [cobertura](frontend-coverage.md); no declara terminada la equivalencia comercial 1B.

## Cambios implementados

- `SessionGuard` deja de redirigir todas las rutas a prefactura. Conserva verificación de sesión, cambio obligatorio de clave y `canVisit`, incluida la capacidad separada de impresión.
- Aclaración A1b: el menú compartido por escritorio y cajón móvil ofrece prefactura, pedidos y cotizaciones, siempre filtrados por `canVisit`. Se conserva la agrupación y el filtro que mantiene fuera los demás módulos de esta fase.
- Pedidos y cotizaciones muestran Procesar con permiso create en documento nuevo y Guardar cambios con modify en documento cargado. La entrada compartida de productos recibe esa misma capacidad; el comportamiento predeterminado de otras pantallas permanece create.
- Cliente de pedido incorpora búsqueda SlimSelect y hoja táctil por nombre/código, conservando consulta detallada/código. Reutiliza el alta contextual de clientes con permiso 39 create y selecciona el resultado mediante el lookup de pedidos. Si el POST ya tuvo éxito y falla el lookup posterior, reintentar ese diálogo sólo repite la consulta, no el POST.
- Cliente de cotización, condiciones y formatos de ambos documentos utilizan los selectores existentes con hoja de búsqueda para teléfonos/tablets y pantallas táctiles anchas. Las condiciones/formato dejaron de usar selectores nativos. La salida pantalla/impresora sigue siendo una opción fija, sin entidad relacional.
- Productos usan la disposición por ancho disponible del contenedor y hoja también en tablets táctiles anchas. Se propagan errores al agregar productos desde la hoja. No se modifica la política existente de productos sin stock.
- Guards síncronos por ref impiden repetir save/cancel antes del siguiente render; el diálogo compartido de alta contextual usa la misma protección. F10 respeta la capacidad vigente y no dispara guardados desde diálogos abiertos.
- Cantidad/precio/descuento se validan contra límites del API y representación numérica de dos decimales. Se rechazan 0.125, NaN e infinitos. Al fusionar cantidades previamente válidas se suman centésimas, evitando producir 0.30000000000000004 a partir de 0.1 y 0.2. Un borrador con cantidad inválida no se redondea al agregar más unidades.
- Error del API conserva cliente, líneas y comentario. Un usuario sin permiso print conserva la confirmación tras guardar y no es enviado a una ruta de impresión denegada.
- Aclaración A9: si el código manual de cliente aún no coincide con el cliente resuelto, F10/guardar pide confirmarlo con Enter y conserva el borrador; no envía el identificador de la selección anterior. El guard se contrastó con A9 durante la revisión de entrega.

No se cambiaron endpoints, DTO, fórmulas monetarias, política de stock/precios ni interpretación de importes históricos. Tampoco se añadió almacenamiento para idempotencia o concurrencia duraderas. El guard del navegador cubre la solicitud en curso; no garantiza un reintento seguro tras pérdida de respuesta.

## Diferencias deliberadas de experiencia

La búsqueda táctil, creación contextual y selección posterior evitan depender de teclado físico, doble clic o códigos memorizados. Los controles conservan componentes/navegación/estilo existentes. La disposición por contenedor toma en cuenta el espacio que consume el menú lateral en tablets. La nueva precisión explícita explica el rechazo en lugar de truncar números de usuario al serializar XML.

## Validación realizada por frontend

| Comando | Resultado |
| --- | --- |
| `npm.cmd run test:web` | 22 archivos, 173 pruebas aprobadas. Incluye 13 casos nuevos de precisión, límites, fusión de cantidades y ausencia de redondeo de borrador inválido. |
| `npm.cmd run build:web` | Aprobado: TypeScript y bundle Vite/PWA/IIS. Warning de chunks mayores de 500 kB. |
| `npm.cmd run lint:web` | Código de salida 0, warnings existentes de efectos/exportaciones/librerías; sin errores. |

Estos comandos no ejecutan transacciones contra SQL. Frontend no inició sesión real, creó clientes reales ni guardó/anuló documentos reales. QA coordina `npm run test`, `npm run build` y `npm run lint:web` completos después de la entrega de backend; su resultado y las pruebas de navegador aisladas se registran bajo `qa/`. Ningún viewport se da por probado en este documento de implementación: debe constar en el informe QA con evidencia sintética.

Tras esos comandos se añadió el guard A9 y se ajustó la columna del botón de agregar a 2.75rem para sus 44px de ancho. La batería final de QA debe incluir ambos cambios; este registro no presenta el build previo como validación de su estado posterior.

La revisión posterior de QA encontró que el menú seguía mostrando exclusivamente prefactura. Investigación agregó A1b y se amplió únicamente la lista de esas tres rutas, manteniendo los permisos existentes. La comprobación final debe verificar enlaces visibles y navegación en escritorio y cajón móvil con permisos permitidos y denegados. El agente frontend no pudo repetir shell/build por `helper_sandbox_lock_failed`; coordinación realiza la validación de este último ajuste.

QA también reprodujo desbordamiento a 390×844 con cliente de nombre largo, línea y mensaje de error: el contenido principal medía 409px y la cabecera fieldset imponía un mínimo de 393.45px dentro de un contenedor de 358.4px. Conforme a la aclaración A7b se añadió `min-w-0` exclusivamente a los fieldsets de cabecera de pedidos y cotizaciones para permitirles contraerse al ancho disponible. Coordinación repetirá la medición y la validación visual; este ajuste CSS no cambia reglas, contratos ni importes.

La primera repetición redujo el fieldset a 358.4px, pero la tarjeta interior conservó 393.45px de ancho intrínseco y el contenido principal siguió midiendo 409px. Se completó A7b con `min-w-0` en la tarjeta inmediata y una columna explícita en las dos grillas móviles de cabecera, manteniendo los breakpoints de tablet/escritorio y `overflow-visible` para los desplegables. La comprobación visual posterior queda a cargo de coordinación.

A3b: QA en escritorio 1440px encontró que la actualización de opciones de SlimSelect podía emitir la selección del placeholder y llevar condición/formato a cero antes de reafirmar el valor controlado. El componente compartido `SearchableSelect` ahora incluye las marcas `selected` del valor controlado al construir los datos, seleccionando el placeholder únicamente cuando no existe valor. El efecto de reafirmación también responde al cambio de hoja móvil a desplegable. Se conserva `setSelected(..., false)` para no emitir cambios de usuario artificiales. El ajuste afecta a todos los consumidores del selector compartido y requiere comprobar valores predeterminados, llegada asíncrona de opciones, alta contextual y cambio móvil/escritorio; coordinación realiza esas regresiones sin compilaciones paralelas.

## Límites pendientes

La fórmula fiscal normativa, stock/precios especiales, contexto por sucursal, conversiones y política de consulta histórica permanecen en 1B. El alta/modificación/anulación sólo puede verificarse con mocks/fakes mientras rija la prohibición de escribir en cualquier base. La persistencia SQL real y la equivalencia completa con el legacy no están certificadas.
