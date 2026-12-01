# Edición de referencia de inventario inicial pendiente de cierre

Fecha: 2026-10-18. Alcance verificado: cambiar únicamente Refreg de un inventario inicial existente, conservando fecha, almacén, sucursal y todos los campos de sus líneas; el actor de modificación es el autenticado. No es alta, conteo, modificación de cantidades, procesamiento ni cierre. Prefactura excluida.

## Investigación y evidencia

REA confirmó nuevamente el hash del ejecutable registrado; no se recuperaron reglas de formularios. MCP confirma L/duke, duke2 y duke_comun. Describir SP falla y se usa catálogo directo con la instancia explícita autorizada y credenciales Development, exclusivamente SELECT. [Dependencias actuales](evidence/opening-dependencies-2026-10-18.json): búsquedas en definiciones por inventarioinicial/Canant/Conant de las tres bases; no aparece un escritor adicional del cierre en los módulos visibles. No prueba ausencia de SQL embebido/dinámico ni de objetos no visibles.

Confirmado en `duke.dbo.pa_Inv_inventario_inicial`: un parámetro XML, proceso MODIFICAR. Reemplaza detalles compartidos Duke_comun, actualiza Fecha/Codemp/Procesado/Codalm/Sucursal/Refreg/Codtra y conserva Hora/Nulo/cancelación. Extrae Canpro/Canant/Conpro/Conant a numeric(18,4), Costo a numeric(18,6), unidad/producto/orden enteros y referencia nvarchar(50). No toca movimientos ni existencias al guardar. Su falta de validación de estado exige proteger este comando. La edición usa exclusivamente ese procedimiento existente; no añade SQL de escritura.

## Contrato backend y frontend

GET `/api/inventory/opening-balances/{number}/reference-review`, permiso15 Consultar: `{number,reference:string|null,fingerprint:64hex,canEdit:boolean,reason:string|null}`. Huella de cabecera y detalle completos ordenados canónicamente. No exponer las filas internas. Revisión de referencia separada del lector histórico para no reconstruir líneas desde descripciones.

PUT `/api/inventory/opening-balances/{number}/reference`, permiso15 Modificar y CSRF: `{reference:string,expectedFingerprint:string}`. Referencia puede estar vacía, máximo50 caracteres UTF-16, sin caracteres no válidos XML. Número no vacío máximo10; huella64hex; actor positivo desde NameIdentifier. No recibir cantidades, costos, sucursal, actor ni proceso del cliente.

El comando abre transacción, bloquea cabecera UPDLOCK/HOLDLOCK y líneas HOLDLOCK en Duke_comun, exige identidad única y vuelve a calcular huella. Elegibilidad estricta: Nulo0, Procesado exactamente1900-01-01 (sentinel del SP), Codtra exactamente cadena vacía (no nulo ni espacios); fecha desde1753 con hora00:00:00, Codalm/Sucursal1..255; al menos una línea con forma/tipos verificables y claves únicas. Rechazar cualquier estado desconocido o dato que no pueda conservarse exactamente. No recalcular ni corregir datos históricos. Estado/fingerprint distintos dan409 antes del SP; número ausente404. El catálogo actual no muestra triggers ni relaciones entrantes/salientes para ambas tablas; el comando vuelve a comprobar su ausencia antes del SP y rechaza nuevas dependencias para evitar efectos del borrado/reinserción de detalles. Este chequeo se limita a la visibilidad del catálogo y no prueba ausencia de escritores externos.

Construir internamente un único Encabezado XML MODIFICAR con número/fecha/actor autenticado/almacén/sucursal/referencia y cada Detalle original con producto/unidad/cantidades/valores/orden/costo originales, decimales invariantes sin redondeo. No inferir qué representan Conpro/Conant. No cambiar Codemp con un actor elegido por navegador. Si la referencia no cambia, devolver revisión actual sin ejecutar SP.

Consumir todos los resultados, exigir un único Retorno igual al número sin error técnico ni mensaje de fallo y transacción activa. Releer bajo el mismo bloqueo: Refreg y Codemp deben corresponder al comando/actor; todos los demás campos de cabecera y todas las líneas deben ser exactamente los anteriores. Solo entonces commit. Resultado contradictorio, normalización inesperada, datos perdidos o rollback interno producen fallo y nunca éxito. Rollback externo cuando aún esté activo. No ejecutar este flujo en SQL real durante QA.

Éxito200 devuelve la revisión actual. Errores400 InvalidReference;404 NotFound;409 AmbiguousNumber/NotEditable/StaleReview/Rejected;500 ProcedureFailed/InconsistentUpdate, sanitizados. Errores de proveedor siguen middleware común. Ante respuesta perdida consultar revisión antes de nuevo envío; no existe reintento automático ni garantía duradera inventada.

UI dentro del detalle de Inventario Inicial: mostrar Editar referencia solo con permiso15 Modificar y elegibilidad; carga/error/reintento, input50, confirmar cambio, bloqueo síncrono de doble envío/cierre mientras guarda. Retener texto tras fallo y exigir revisión explícita ante error de guardado. Recargar detalle/lista tras éxito; no fingir estado local guardado. No ofrecer edición de cantidades ni botón de cierre dentro de este alcance.

La revisión muestra también la referencia actualmente guardada, separada del borrador. Tras conflicto o respuesta perdida, el usuario puede comparar ambos valores sin sobrescribir su texto ni reenviar automáticamente.

## Aceptación y QA

Tests con ADO.NET fake y HTTP aislado: número/huella/ref inválidos sin abrir SQL; cabecera ausente/duplicada, nulo/procesado/codtra desconocido, sucursal/almacén inválidos y detalle inválido rechazan antes del SP. Versionado de cabecera y líneas; actor confiable; un parámetro XML; escaping y precisión exacta4/6; conservación de todos los campos; múltiples resultados/error posterior/rollback y postcondiciones. Caso sin cambios no ejecuta SP. Frontend Zod, permisos, errores, doble clic y conservación del borrador. QA móvil390×844, tableta768×1024 y escritorio1440×900 con API sintética; test/build/lint obligatorios. Persistencia/concurrencia real quedan sin verificar por la restricción de solo lectura.

La edición acotada permite avanzar sin inventar fuentes de valores anteriores o fórmulas de cierre. Altas/edición numérica/procesamiento y los demás procesos pendientes requieren todavía esa evidencia esencial y no se consideran terminados.
