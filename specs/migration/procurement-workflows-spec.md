# Comandos de compras: primera fase verificable

Actualización 2026-10-18: revisión y cancelación protegida de órdenes implementadas en API/React y verificadas con dobles; [resultados finales](qa/cancellation-workflows-validation.md). El estado inicial «lista para implementar» que sigue es histórico. Las demás operaciones mantienen sus pendientes esenciales.

Fecha: 2026-10-17. Estado: lista para implementar exclusivamente revisión y cancelación protegida de órdenes de compra. No autoriza alta/modificación de órdenes, compras o devoluciones mientras falten sus fórmulas esenciales. No se modifica Prefactura ni ningún objeto de base. Los comandos se verifican únicamente con dobles: nunca ejecutar los procedimientos mutantes contra la base real.

## Evidencia vigente y alcance

MCP actual confirmó Duke/duke en L y describió secuencias y unidades de producto; volvió a fallar la descripción del SP. El coordinador verificó el Development efectivo autorizado JSON+User Secrets. El catálogo directo de solo lectura produjo [investigación de compras](evidence/procurement-deep-contracts.json) y [dependencias](evidence/workflow-dependency-catalog.json). Se inspeccionaron las definiciones, sin ejecutarlas.

Confirmado: `pa_inv_ordenes_compras_cancelacion` recibe número varchar(10), motivo varchar(100), fecha date, usuario int y sucursal tinyint. Valida no anulada, no procesada, existencia del empleado, período contable de la fecha de la orden y permiso adicional 9 para fecha original anterior; actualiza Nulo/Feccan/Notcan/Usucan y audita con `pa_gen_auditoria_cancelacion`. El período devuelve 0 activo, 1 cerrado o -1 inexistente. Auditoría inserta un registro; ambas operaciones son mutantes y quedan prohibidas durante investigación/QA real.

El SP comprueba estados antes de su transacción y actualiza por número sin guard de estado ni sucursal. La API añadirá bloqueo transaccional de cabecera/detalles, identidad única, pertenencia al documento revisado y comparación de fingerprint antes de invocarlo; no modifica el procedimiento. Se rechazan órdenes con estado desconocido, anuladas, vínculo de compra, procesado o cantidades recibidas distintas de cero. Esta protección más estricta es una mejora deliberada que evita reabrir o invalidar procesos relacionados. No se afirma coordinación con una copia legacy que reabra documentos posteriormente.

## Contratos HTTP definitivos para frontend

- `GET /api/purchasing/orders/{number}/review-state`, permiso 12 Consultar. Devuelve `{number:string,branchId:int|null,rawStatus:int,orderStatus:int|null,linkedPurchase:string|null,processed:string|null,hasReceivedLines:boolean,fingerprint:string,canCancel:boolean,reason:string|null}`. `fingerprint` es SHA-256 hexadecimal de cabecera y detalle completos, ordenados de forma canónica. No expone sus contenidos como texto ni incorpora secretos. `canCancel` refleja elegibilidad documental; la capacidad Cancelar del usuario y las validaciones finales del SP siguen siendo obligatorias.
- `POST /api/purchasing/orders/{number}/cancel`, permiso 12 Cancelar y protección CSRF existente. Cuerpo `{date:"YYYY-MM-DD",reason:string,expectedFingerprint:string,expectedBranchId:int}`. Fecha desde 1753-01-01, motivo no vacío hasta 100 caracteres, fingerprint exactamente 64 dígitos hexadecimales, branch entre 1 y 255. No recibe usuario ni totales. La acción obtiene el código del actor desde el claim autenticado NameIdentifier y lo pasa explícitamente al servicio; no confía en cabeceras ni campos de actor del navegador.
- Éxito 200: `{number:string,date:"YYYY-MM-DD",reason:string,rawStatus:1,reviewState:review-state}`. La UI refresca el documento guardado y no reconstruye un estado cancelado local a partir del borrador. Tras respuesta perdida debe recargar review-state; nunca reenviar automáticamente una cancelación con fingerprint nuevo.

Errores: 400 `PurchaseOrders.InvalidCancellation` antes de SQL; 401 actor no válido/sin sesión; 403 sin capacidad; 404 `PurchaseOrders.NotFound`; 409 `PurchaseOrders.AmbiguousNumber`, `NotCancelable`, `StaleReview`, `BranchChanged` o `CancellationRejected`; 500 `ProcedureFailed`/`InconsistentCancellation` sin detalles SQL sensibles. Los mensajes de procedimiento no se exponen sin clasificar. Un error inesperado se propaga al manejador común para traceId y clasificación de indisponibilidad.

## Flujo y consistencia

Historial existente → abrir detalle → cargar revisión documental → confirmar fecha/motivo → POST con fingerprint y sucursal revisados → consultar resultado. La UI muestra la acción solo con permiso 12 Cancelar y `canCancel`, conserva motivo ante rechazo y vuelve a revisar tras conflicto. Deshabilita envíos simultáneos. No ofrece registro ni recepción en esta fase.

La transacción de cancelación comienza antes de leer la cabecera con UPDLOCK/HOLDLOCK y sus detalles con HOLDLOCK. Se valida que haya exactamente una cabecera y que la sucursal pertenezca al documento revisado. Se vuelve a calcular fingerprint dentro del bloqueo; una edición, recepción o cancelación previa provoca conflicto antes del SP. Para lecturas de revisión no se adquieren rangos serializables ni applocks.

El servicio usa exclusivamente el procedimiento existente para actualizar estado y auditoría. Lee todos los resultsets, exige retorno válido y verifica después estado, fecha, motivo, actor, identidad, cabecera comercial y detalles sin cambios inesperados antes de confirmar la transacción exterior. Si el legacy hace ROLLBACK y termina la transacción exterior, el servicio no intenta confirmar ni atribuye éxito. La protección de concurrencia y persistencia se prueba con proveedor ADO.NET en memoria; no queda validada operativamente en SQL real bajo la prohibición vigente.

## Nueva investigación: límites concretos de las demás operaciones

La búsqueda de módulos por cálculos/costos/ITBIS/compras/órdenes y escritores de canrec/unidades encontró 21 módulos. La única función con nombre de cálculo es `fun_pre_calculo_mora`, de préstamos; las vistas de compra/orden proyectan importes guardados. `pa_inv_ordenes_compras_cementero` apareció y también copia importes; su presencia no demuestra uso por INVPROORDEN.

Se confirmó una fórmula limitada al costo maestro en `pa_Inv_compras`: tipos ITBIS 1/2 usan precio menos descuento/cantidad; tipo 3 usa precio por (1+tasa/100) menos descuento/cantidad, convertido a numeric(18,4). No calcula Totfac/Monimp/Monitb ni prueba la fórmula del formulario. Precisión efectiva de Compra: cantidad 2, precio 5, conversión 2, contenido 4; no heredar escala 6 de las tablas. Devolución extrae cantidad 4 para guardar pero 2 para acumular en compra: no habilitar cantidades de mayor escala sin resolver la discrepancia.

Secuencias 5/6/7/45 tienen una fila de sucursal 1 y contador dentro del rango; la PK es solo numero. No se garantiza existencia para otras sucursales ni idempotencia duradera. Las tablas de OC y devolución no muestran índices en esta consulta de catálogo; compras/detalles tienen índices no únicos. No hay triggers para esas tablas en el catálogo leído, sin generalizar a objetos no inspeccionados ni cambios futuros.

Cancelación de devolución compra contiene dos defectos confirmados: el XML de inventario se construye desde `invdbfdetdevventas` y la reversión de compra une por producto sin limitar número de compra; además resta costo unitario redondeado. Cancelación de compra intenta liberar órdenes buscando Numcom pero modificando numord con otro filtro. Estas cancelaciones no se habilitan ni se corrigen modificando la base.

Altas/modificaciones necesitan todavía reglas verificadas del formulario para tipo de precio, impuestos/exención, descuento/flete, costo, moneda y redondeo; las demás operaciones necesitan además resolver efectos y vínculos anteriores. No se propone una captura manual distinta del legacy mientras el propietario no la haya aprobado expresamente.

## Aceptación y QA

1. Ninguna acción nueva de guardar OC/compra/devolución; solo dos rutas de revisión/cancelación OC con capacidades independientes.
2. Casos sintéticos de cabecera ausente/duplicada, estado desconocido/anulado/procesado/vinculado/recibido, sucursal distinta y fingerprint desactualizado rechazan antes del procedimiento.
3. Actor del claim prevalece; payload no puede elegir Usucan. Cubrir anonimato, consultar sin cancelar, permiso ajeno y CSRF.
4. Procedimiento recibe exactamente cinco parámetros verificados; error, resultsets contradictorios, excepción y rollback interno no dan éxito. Doble cancelación no vuelve a auditar.
5. Verificar resultado y conservación de detalles con dobles. Ningún test conectado invoca cancelar, incluso esperando rechazo.
6. Frontend confirma motivo/fecha, conserva borrador al fallar, controla doble envío y recarga tras conflicto. QA a 390×844, 768×1024 y 1440×900, seguido de test/build/lint consolidados.
