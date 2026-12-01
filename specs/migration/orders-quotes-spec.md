# Pedidos y cotizaciones: especificación compartida de migración

Fecha: 2026-10-16. Investigación/coordinación: raíz. Consumidores: backend, frontend, QA. **Estado: correcciones 1A implementadas y revalidadas según [informe QA](qa/final-validation.md), con cobertura de interacción parcial; fase 1B bloqueada por reglas esenciales pendientes.** No es certificación de paridad completa. Los documentos anteriores `12b-pedidos.md` y `12-ventas-facturacion.md` se reutilizan como antecedentes, no como prueba actual de ejecución.

## Objetivo, alcance y fuentes

Completar progresivamente los flujos web ya existentes, conservando arquitectura y contratos. Flujo: abrir módulo autorizado → seleccionar cliente/condición → buscar productos → editar cantidades/precios/descuentos → revisar importes → guardar → consultar historial/estado → imprimir; sólo documentos activos editables pueden modificarse/anularse. Conversiones/fiscal/precios especiales pertenecen a profundización 1B/2.

Fuentes C: [REA/MCP](evidence/rea-mcp-initial.json), [archivos/reportes](evidence/legacy-files.json), [catálogo directo](evidence/duke-catalog.json), [definiciones existentes](evidence/duke-order-quote-definitions.json), [cobertura backend](backend-coverage.md), [frontend](frontend-coverage.md) y [baseline QA](qa/baseline.md). C=confirmado por esa fuente; I=inferencia; P=pendiente. Sólo inferencias claramente técnicas y consistentes con contratos pueden entrar en 1A; ninguna regla comercial ambigua.

## Reglas y cobertura

| Regla | Estado/evidencia | Decisión |
| --- | --- | --- |
| Alta y modificación están separadas por permisos | C controladores: crear códigos 11/10, modificar mismos códigos; consultar/cancelar/imprimir códigos 116/35 | UI debe usar create para documento nuevo y modify para cargado, conservando consulta requerida. Nunca conceder permisos adicionales. |
| Las rutas protegidas respetan canVisit | C rutas registradas y función access; SessionGuard fuerza prefactura antes de comprobarlas | Quitar la redirección global incondicional y conservar sesión, vencimiento/cambio de clave y denegación. No relajar seguridad API. |
| Selecciones relacionales buscables | C AGENTS y SearchableSelect/SlimSelect existente | Cliente, condición y formato se seleccionan con componente existente; usar hoja táctil en compactos. Reutilizar alta contextual de cliente y seleccionarlo al terminar, bajo permiso 39 create. Pruebas con fake. |
| Cantidad/precio/descuento XML/persistidos a escala 2 | C columnas numeric(18,2), SP XML Canven/Preven/Pordes numeric(18,2); serializer actual escribe 2 decimales | Rechazar inputs que no puedan representarse exactamente con 2 decimales antes de calcular/persistir; no redondear silenciosamente cantidades o precios. Mantener cotas previas. QA sólo con dobles. |
| Cotización modificada/anulada en simultáneo desde web | C Create/Update usan mismo recurso de SqlApplicationLock; Cancel no lo usa; SP de modificación borra/reinserta y restablece estado | Cancel debe tomar mismo lock de sesión, revisar existencia/estado bajo lock, llamar SP existente y liberar en finally. Usar guard de nulo/facturada y 409 NotEditable. Lock sólo coordina escritores web que lo respetan; no protege frente a legacy. |
| Numeración | C SP secuencia actual incrementa ultsec y concatena letra + nueve dígitos; pedido secuencia 9 por sucursal, cotización secuencia 4 fija sucursal 1 en SP | Reutilizar; no incrementar en next-number. No cambiar política de sucursal/letra sin resolver 1B. |
| Alta de cotización por SP incompleta | C INSERT SP omite numpla/desveh; tabla NOT NULL sin default; SP fija sucursal secuencia 1 | Conservar estrategia actual de INSERT transaccional sobre objetos existentes; no modificar SP/tabla. Verificación real de alta prohibida. |
| Estados | C SQL/código: pedido nulo=anulado, estped informado=procesado; cotización nulo=anulada, numfac informado=facturada | Reutilizar precedencia de cancelado y bloquear edición/anulación de procesado/facturado. No resetear documentos terminales. |
| Cancelación | C definición SP: empleado, permiso nomdbfpermisos2 número 9 para otras fechas, período contable y auditoría | Conservar SP existente y sus validaciones, sin ejecutarlo en esta sesión. Cancelación puede escribir auditoría: pruebas sólo fake. |
| ITBIS | C código actual: pedido resto de bruto, cotización 18% sobre base descontada; histórico mezcla variantes | P fórmula normativa por variante/fecha. No cambiar cálculo en 1A. |
| Stock/precio/Norma0707/moneda | Código actual y columnas observados; P regla legacy operativa | No retirar bloqueo ni introducir norma por inferencia; profundizar antes de ampliar comportamiento. |

## Entradas, resultados y validaciones vigentes

`SaveSalesOrderCommand` y `SaveQuoteCommand`: fecha opcional, referencia (≤15), customerId>0, customerName opcional (≤100), conditionId>0, comment (≤200), al menos una línea con productId>0 único, quantity>0 (≤99,999,999), unitPrice≥0 (≤999,999,999), discountPercent 0..100. Fase 1A añade representación exacta con escala 2 a esos tres números. Los valores nulos/malformados se rechazan por contrato/validación HTTP vigente. Referencias deben existir y estar activas; vendedor del cliente debe ser válido. El servidor toma usuario/sucursal del contexto existente y carga referencias; no confía en totales enviados por la UI.

Respuesta documento: número, fecha/vencimiento, referencia, cliente/nombre/datos, condición, vendedor (pedido también ruta), comentario, subtotal/descuento/impuesto/total, estado, factura asociada, isEditable y líneas con importes. Historial paginado de 1..100 filas. `next-number` es orientativo de lectura, nunca reserva un número. Fecha/vencimiento y tipo contado/crédito siguen comportamiento actual verificado estáticamente; detalle runtime de casos excepcionales P.

Cálculo actual (no se modifica): bruto redondeado quantity×unitPrice; gravado según producto itbpro=1 y cliente no exento; base=bruto/1.18 redondeado, descuento=base×porcentaje redondeado; pedido calcula impuesto por diferencia con bruto descontado y cotización calcula 18% de base neta. Exentos: base=bruto, impuesto=0. Totales suman líneas. Backend ya recalcula; frontend ofrece vista previa. Que pruebas actuales pasen no establece origen legacy correcto.

## Evidencia de incertidumbre monetaria

Consulta directa SELECT, sin clientes/IDs ni documentos exportados, sobre las últimas 5,000 líneas de cotización ordenadas por numcot/numord: 4,987 tienen monitb>0; 4,955 coinciden con resto del bruto descontado y 4,401 con 18% de base neta. Coincidir con mayoría no prueba una regla universal. Agrupación anónima de quantity=1, price=395, discount=0, tax>0 encontró base=334.75/impuesto=60.25 en 324 líneas y base=334.75/impuesto=60.26 en 39, además de variantes con base=395. No cambiar todos los documentos a una fórmula por esta estadística. En pedidos sólo hay cuatro líneas con impuesto y ninguna coincide con ambas fórmulas comparadas usando sus importes guardados; no ratifica la especificación histórica como universal.

P: localizar pantallas fuente/reglas de variante y verificar casos en entorno permitido sin escritura; las fuentes solicitadas al propietario podrían resolverlo estáticamente. Al consultar documentos históricos, P política de preservar importes persistidos ante cambios de catálogos; no introducir recálculo adicional ni reescritura masiva.

## Objetos SQL y efectos

Lecturas: cabecera/detalle, catálogos comunes de clientes/condiciones/rutas/productos/unidades, vendedor local, formatos y secuencias. Persistencia actual: pedido `pa_inv_pedidos`; cotización alta por transacción C# y secuencia existente, modificación `pa_inv_cotizaciones`; anulación SP correspondiente → nulo/feccan/notcan/usucan y `pa_gen_auditoria_cancelacion`. No hay FK declaradas ni PK en tablas focales; no añadirlas. Catálogo y definiciones están en evidencia con su origen; SP aceptan importes XML en lugar de calcularlos. No hay evidencia de movimiento de inventario/CxC/asiento en los siete objetos focales inspeccionados, pero sus interacciones con conversión/factura siguen pendientes y no se afirma ausencia global de efectos.

**Prohibición operativa:** no ejecutar POST/PUT/cancel/login contra API real, SP de escritura, DML/DDL/migraciones ni tests rollback contra SQL. Es válido modificar código del API que reutiliza los objetos actuales; su ejecución mutante se comprueba exclusivamente con dobles y se declara pendiente en la base real.

## Contratos ratificados para 1A

- Pedidos: `GET /api/sales-orders?search&customerId&page&pageSize`, `GET /next-number`, `/formats`, `/customers?search&searchBy&page&pageSize`, `GET /{number}`, `GET /{number}/print`, `POST /api/sales-orders`, `PUT /{number}`, `POST /{number}/cancel` con `{reason}`.
- Cotizaciones: equivalentes bajo `/api/quotes` (sin lookup específico ni customerId de historial).
- Guardar conserva cuerpo y respuesta existentes; no se añaden totales confiados ni campos SQL. Falta de escala produce el error InvalidLine existente (400); documento terminal 409 NotEditable; inexistente 404; referencia/validación 400; sin sesión 401, sin permiso 403; errores SP como ProblemDetails vigente. No confundir fallo de transporte con rechazo confirmado: conservar borrador y mostrar mensaje.
- El código de permiso de impresión permanece separado de consulta. No permitir que corrección del guard abra vistas sin print. Las mismas capacidades rigen clic y F10.
- Evitar doble envío antes del siguiente render usando guard síncrono del frontend para save/cancel; no afirmar idempotencia duradera del backend ni garantía de reintento después de respuesta perdida. No inventar almacén SQL para esa garantía.

## Orden de implementación y traspaso

1. Backend confirma contrato y aplica exclusivamente precisión y coordinación de cancelación (más pruebas fake). Puede corregir el fixture baseline de prefactura si demuestra incompatibilidad del doble con la consulta real; no cambiar reglas de factura por ese fallo.
2. Backend comunica contrato final sin cambiar endpoints. Frontend aplica navegación, permisos, SlimSelect/alta contextual, prevención síncrona de envíos y validación decimal correspondiente. Mantener los cálculos existentes y no cambiar política de stock/históricos sin investigación adicional.
3. QA valida navegador con mock HTTP aislado sin upstream ni SQL. Prioridad teléfonos/tablets; luego escritorio. Investiga incidencias, dirige correcciones y repite afectados.
4. Ejecutar `npm run test`, `npm run build`, `npm run lint:web` secuencialmente cuando comparten salida .NET; registrar todas las fallas y warnings, sin declarar completada 1B.

## Criterios de aceptación fase 1A

| ID | Caso aceptado | Validación |
| --- | --- | --- |
| A1 | Sesión autorizada abre pedido/cotización e impresión sin redirección a prefactura; no autorizada sigue denegada; mustChangePassword sigue imponiéndose | Pruebas de guard/acceso y navegador fake. |
| A1b | El menú de escritorio y cajón móvil muestran pedidos/cotizaciones para usuarios que pueden visitarlos, junto a la prefactura existente | QA detectó filtro exclusivo de prefactura en MenuBar. Ampliar filtro exclusivamente a los tres módulos de 1A y aplicar canVisit; no habilitar indiscriminadamente los demás módulos pendientes. Navegar desde enlace visible, no sólo URL directa. |
| A2 | create=true/modify=false ve acción de alta; cargado exige modify; sólo consultante no guarda; F10 respeta lo mismo | Navegador fake y pruebas relevantes. |
| A3 | Condición/formato/clientes usan búsqueda SlimSelect; alta contextual selecciona nuevo cliente y respeta permiso 39 | Navegador fake móvil/tablet, sin crear cliente real. |
| A3b | El desplegable de escritorio conserva el valor controlado al llegar opciones asíncronas o pasar de hoja táctil a escritorio | Chromium1440 reprodujo condición/formato vacíos tras cargar opciones; SlimSelect4.2.3 encola setData/selección y puede notificar placeholder transitorio. Codificar selected según value en los datos y reafirmar al cambiar useSheet sin notificar cambio del usuario. Verificar valores y alta contextual con datos sintéticos, sin cambiar contratos. |
| A4 | API rechaza cantidades/precios/porcentajes no representables con 2 decimales antes de abrir SQL; acepta valores válidos previos sin cambiar fórmula | Tests fake/unidad significativos, incl 0.125 y 0.12. |
| A5 | Cotización update/cancel comparten recurso de lock; cancel libera en éxito/error/rechazo y bloquea terminales | Tests con doble verifican orden y liberación; SQL real pendiente. |
| A6 | Doble toque/F10 durante solicitud no emite segundo envío; error conserva cliente/líneas/comentario y permite corregir/reintentar | HTTP mock con respuesta demorada/error; no deducir idempotencia persistente. |
| A7 | Formularios, búsqueda, edición de líneas y acciones utilizables a 390×844, 768×1024, 1024×768, 1280×800 táctil y 1440×900 | Registrar únicamente tamaños realmente comprobados, capturas sintéticas y límites de emulación. |
| A7b | Seleccionar cliente con nombre largo y mostrar un error no desborda el formulario móvil | Reproducción Chromium390: fieldset con min-width:min-content mide393.45px dentro de padre358.4px, main.scrollWidth409. Dar min-w-0 al fieldset de ambas pantallas; repetir con cliente/línea/error sin alterar datos o cálculos. |
| A8 | Tests/build/lint y regresiones afectadas pasan, no hay bloqueantes conocidos de 1A | Informe QA final, separar limitaciones 1B. |
| A9 | Si el código de cliente manual de pedido cambió y aún no coincide con la selección resuelta, F10/guardar pide confirmar cliente sin enviar el cliente anterior | Revisión estática confirma que el input conserva la selección anterior hasta blur/Enter; guard de consistencia previo al POST, caso de navegador fake. |

Fase 1B NO está lista ni terminada: requiere resolver fórmula, stock/precios, estados/conversiones, idempotencia/concurrencia legado y alcance por empresa/sucursal. La prohibición de modificar bases impide certificar persistencia real; ninguna prueba con mocks sustituye esa evidencia.

Aclaración de investigación 1A (revisión de entrega): el código manual de cliente de pedido y el objeto seleccionado deben referirse al mismo cliente antes de guardar. Esta corrección técnica evita enviar una selección anterior mientras el texto está pendiente de resolver; no cambia condiciones, cálculo ni política de selección. Frontend y QA reciben A9 antes de aplicar la prevención.

## Traspaso backend implementado 1A

Implementación 2026-10-16: validación numérica exacta a dos decimales en Create/Update de ambos servicios; ceros finales como `1.2300` siguen válidos. Se conserva `SalesOrder.InvalidLine`/`Quote.InvalidLine` con HTTP 400 y descripción explícita. Cancelación de cotización adquiere el recurso de sesión usado por Update, verifica existencia/anulada/facturada bajo bloqueo, devuelve 404/409 según contrato y libera siempre tras adquirir, incluso si se cancela la solicitud. Ningún endpoint, DTO, permiso o cálculo cambió. Frontend recibió el contrato para continuar; QA debe revalidar los criterios A4/A5 con los tests nuevos y los demás con HTTP mock.

Pruebas nuevas: `SalesDocumentPrecisionTests` y `QuoteCancellationTests`, exclusivamente con dobles sin conexión SQL. Se corrigió el fixture de `PreInvoiceLifecycleTests` para responder las cinco columnas de `InvoiceCustomerRow`, sin cambios productivos en factura. Resultados de ejecución se registran en QA. Riesgo adicional pendiente 1B: límites individuales de cantidad/precio pueden producir importes que exceden numeric(18,2); conservar cotas anteriores en 1A no certifica ausencia de overflow monetario. Ninguna operación real de persistencia se ejecutó.
