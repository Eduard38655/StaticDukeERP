# Contabilidad: contratos SQL y reutilización

Fecha: 2026-10-23. Responsable: backend. Estado: investigación de contratos, sin implementación operativa nueva. Este documento complementa [la especificación compartida](accounting-migration-spec.md) y [la auditoría de código](accounting-backend-coverage.md).

## Restricción y origen

Todos los accesos SQL de esta investigación son SELECT. No se ejecutan procedimientos de negocio, guardados, cambios de períodos, cierres, autenticación con auditoría ni pruebas mutantes con rollback. No se modifica configuración ni estructura SQL.

La continuación seleccionó la instancia local que identifica `L`, coincidente con MCP, después del diagnóstico de los otros destinos. La identidad y equivalencia proceden de las pruebas actuales del coordinador. Cada conclusión siguiente distingue estructura/definición confirmada de comportamiento runtime no observado. Fuente actual: [catálogo directo de las tres bases](evidence/accounting-sql-catalog-2026-10-23.json), recolectado mediante SELECT; VIEW DEFINITION=1. Las definiciones recuperadas no sustituyen una prueba de ejecución.

## Metadatos confirmados por MCP

Fuente: [metadatos MCP de L](evidence/accounting-mcp-metadata-2026-10-23.json). La llamada backend actual a listar conexiones volvió a identificar Duke/duke, Duke2/duke2 y Duke_comun/duke_comun en L versión17.0.1145.4. Describir `dbo.pa_con_registros` volvió a fallar, por lo que procede inspección directa SELECT.

| Área | Estructura confirmada | Implicación de contrato |
| --- | --- | --- |
| Catálogo | codcue/cuecon char25; descue nvarchar70; tipo/naturaleza/grupo numeric18,0; nivel int; fecha datetime; nulo numeric18,0; debini/creini numeric18,2 | Puede consultarse cuenta padre y saldos iniciales almacenados, sin inventar cálculo ni editor de jerarquía. El DTO actual omite padre/saldos/fecha. |
| Tipos | codtip char2; destip nvarchar70; nulo numeric18,0; ultsec int; ver/numord int nullable | La secuencia es estado persistido; no obtener el siguiente número desde el navegador ni asumir unicidad/concurrencia sin SP/índices. |
| Períodos | numper/Ordper/estper int; desper char15; fecini/fecfin datetime | Hace falta comprobar identidad año/orden y superposiciones; no suponer que estado siempre es0/1 ni que cada año tiene12 filas. |
| Cabecera de asiento | numreg char10; fecreg datetime; refreg char15; codtip char2; totdeb/totcre numeric18,2; conreg nvarchar70; conreg2/3 nvarchar100 nullable; ncfreg char19; codusu/estreg/nulo int y campos de cancelación | Límites de tabla más estrechos que referencia20/concepto100 del escritor actual: verificar parámetros/camino de SP antes de permitir guardar. Rango SQL numeric18,2 máximo absoluto9999999999999999.99; el test decimal.MaxValue del servicio solo verifica ausencia de overflow artificial y no declara admisibilidad SQL. |
| Detalle de asiento | numreg char10; codcue char25; mondeb/moncre numeric18,2; orden/idregistro int | No agrupar líneas por cuenta; puede repetirse. Identidad/duplicados y significado idregistro requieren definición/índices. |
| Cierre fiscal | idperiodo/idusuario/Idcierre int; codtra varchar10; fechas datetime; totales/saldo decimal18,2; cuenta varchar50; observaciones nvarchar500; campos nulo/cancelación | Consultar valores almacenados no acredita fórmula del cierre ni origen del asiento. Debe distinguirse cierre activo de cancelado. |
| Estados financieros | cabecera numero/fecha/títulos; detalle orden/tipo/codcue/descue/estilos/imprimir/valor | Son configuraciones, no una fórmula de estados ya conocida. No ejecutar `valor` como SQL o código. |
| Resultados | cuenta y pares totdeb1..24/totcre1..24 numeric18,2 | Slots no prueban períodos, ejercicios ni algoritmo: cualquier significado comercial queda pendiente. |
| Cuentas de integración | invdbfcuentas numero/descri/codcue/sucursal?/moneda?; configuración por codtip con cueinv/cuecos/nulo | No asignar papel contable a un número ni aplicar fallback global sin rastrear escritor y formulario. |

## Lectura segura candidata

Consulta ampliada de catálogo, tipos y períodos; historial por cabecera con paginación; detalle de entrada por identidad verificada; lectura del diario y cierre guardados. Estos son candidatos, no un handoff operativo: requieren verificar las vistas, índices, datos ambiguos y permisos actuales antes de fijar rutas nuevas.

Las fórmulas de balanza/mayor/actividad/estados deben rastrearse al origen de sus campos. Los FRX confirmaron expresiones de presentación, pero no cómo se construyen los saldos previos ni los conjuntos de datos. No presentar totales precomputados externos como si fueran un algoritmo del SP o del reporte.

## Definiciones actuales confirmadas

En `duke` hay 59 módulos en el catálogo focal; `duke2` tiene45 y `duke_comun` cero bajo ese filtro. Esto no es un inventario de todos los objetos del sistema. Los tres SP contables de registros/secuencia/cierre y la función de período tienen definiciones idénticas entre duke y duke2. `View_Con_Diario` y `pa_con_cambiocuentas` aparecen únicamente en duke; no proyectar su disponibilidad a otra empresa.

### Períodos

`fun_gen_obtener_estatus_periodo_contable(@Fecha DATE)` devuelve SMALLINT: asigna `estper` de filas donde la fecha cae BETWEEN fecini/fecfin y devuelve-1 si no obtuvo valor. Los comentarios definen0 activo y1 cerrado. **Confirmado:** no cuenta coincidencias ni ordena para resolver períodos solapados. El código no prueba que exista un solo período ni que estado sea exclusivamente0/1. No hay índice único, CHECK ni relación declarada visible para condbfperiodos en el catálogo actual. **Pendiente:** reglas de creación/cierre/reapertura del formulario y efectos del proceso629. Puede implementarse consulta de filas y diagnóstico de superposición; no transiciones inferidas.

### Registro de diario y secuencia

`pa_con_registros` recibe XML, proceso VARCHAR15, número VARCHAR10 OUTPUT, fecha DATETIME, referencia VARCHAR20, tipo VARCHAR2, concepto VARCHAR100, NCF VARCHAR19 y conceptos2/3 VARCHAR100. Lee actor, Retorno tinyint y totales numeric18,2 del nodo Encabezado. Número vacío convierte el proceso a INSERTAR incluso si el llamador pidió MODIFICAR.

**Validaciones confirmadas:** proceso INSERTAR/MODIFICAR, fecha distinta del sentinel vacío SQL/null, tipo/actor no vacíos, totales iguales y positivos. No compara los totales XML con las líneas ni valida cada cuenta, período, clasificación, tipo activo, escala previa a conversión o identidad única.

INSERTAR abre transacción, crea automáticamente un tipo inexistente como «NO DEFINIDO», obtiene secuencia, inserta cabecera con nulo0/estreg0 y campos de cancelación vacíos, y agrega líneas. `pa_con_genera_secuencia` incrementa `condbftipos.ultsec` y concatena codtip + ocho dígitos por RIGHT. No valida límite99999999, número duplicado ni cantidad de filas de tipo. No hay unicidad declarada visible de codtip/numreg; un contenedor debe bloquear y exigir identidad única, secuencia dentro de rango y número destino ausente.

MODIFICAR borra todos los detalles del número, actualiza cabecera y reinserta líneas; restablece nulo/cancelación, toma codtip/estreg/notpag del XML y cambia actor/fecha de registro. **No es una modificación inocua:** puede reactivar documentos y afectar enlaces externos si se habilita sin reglas. No implementar modificación en el siguiente slice.

Éxito hace COMMIT del nivel interno y devuelve SELECT Retorno solo si XML Retorno=1. Fallo devuelve Retorno vacío más datos técnicos después de hacer ROLLBACK si hay transacción. El output puede haberse asignado antes de un rollback. El wrapper no debe confiar solo en OUTPUT ni en el primer resultset. Si hay transacción externa, el rollback interno puede abortarla entera; comprobar estado vivo antes de commit externo.

### Vistas

`View_Con_Diario` y `view_con_detalle_registros` hacen INNER JOIN cabecera-detalle-catálogo-tipo sin filtrar nulo/estreg. Un maestro ausente oculta el detalle; un maestro duplicado lo multiplica. `view_con_registros` hace INNER JOIN de cabecera y tipo. No sirven como única fuente de una consulta que deba conservar registros huérfanos o identificar anomalías. La lectura robusta debe usar tablas verificadas y resolver maestros sin multiplicar, preservando siempre las líneas almacenadas.

`view_con_detalle_registros2` une únicamente cabecera/detalle y filtra explícitamente estreg0 y nulo0. Expone cuenta/débito/crédito/fecha. **Confirmado:** proporciona movimientos de ese subconjunto. **Pendiente:** su papel runtime en balanza/actividad/estados y cómo integra apertura, arrastre o asientos de cierre. No asumir que estreg1 significa cierre: el SP fiscal inserta con estreg0.

### Cierre fiscal

El SP recibe año/actor/observación. Busca fechas mínima/máxima por ordper y cuenta TOP1 de invdbfcuentas numero200, sin sucursal/moneda/orden ni identidad única. Rechaza año/fecha final/actor/cuenta inválidos, ausencia de período y cualquier fila abierta estper0 cuyo ordper no sea12. No exige12 meses únicos ni calendario consistente, y no comprueba cierre previo.

**Algoritmo confirmado en definición:** calcula saldos por cuenta de detalles unidos a cabecera y catálogo, con cabecera nulo0, grucue>3 y fecha<=EOMONTH de la fecha final. No filtra fecha inicial, estreg ni catálogo nulo/tipcue. Si débito-crédito>0 crea crédito compensador; de lo contrario débito por valor absoluto. Diferencia=total créditos compensadores-total débitos compensadores. Agrega la cuenta de cierre por esa diferencia, crea asiento tipoCI/concepto «CIERRE CUENTAS NOMINALES» y registra cierre con fechas/totales/saldo/cuenta/observación. Las sumas aquí sí se calculan en el SP; no confundirlas con campos externos de reportes.

**Defectos o límites confirmados:** diferencia0 se considera «ya cerrado» aunque varias cuentas tengan saldos no nulos compensados; sin movimientos, SUM puede resultar NULL y la lógica de IF conNULL no equivale a cero; alcance acumulado sin fecha inicial y selección TOP1 de cuenta; ROW_NUMBER de líneas ordena solo por registro0/1 mientras su XML ordena registro/cuenta; ausencia de control duradero de duplicado por año. Hay transacción y llamada anidada al SP contable, pero su catch puede devolver error y OUTPUT ya asignado. No cambiar la fórmula ni ejecutar este cierre; implementar únicamente consulta de cierres existentes y, si se especifica, diagnóstico con el alcance exacto descrito, sin llamarlo cierre anual equivalente.

### Cambio de cuentas y pase

`pa_con_cambiocuentas` registra cabecera/detalles de auditoría y cambia todas las líneas con cuenta origen por destino; comprueba origen/destino no vacíos y distintos y actor no0. No valida cuentas, período ni estado de asientos. Referencia condbfcambiocuentas y condbfcambiocuentas_Detalle, tablas no presentes en el catálogo actual de duke. **No implementable** mediante ese SP sin crear objetos, acción prohibida.

En duke, 32 SP externos del inventario focal llaman `pa_con_registros`: activos/depreciación, bancos, caja, CxC, CxP, inventario/ventas/compras/devoluciones y nómina. Los casos inspeccionados `pa_inv_factura`, `pa_Inv_compras`, `pa_cxp_registros_facturas`, `pa_caj_procesar_gastos_menores` y `pa_nom_nomina_cierre` reciben Contabilidad_xml y pasan sus líneas al registrador; guardan la referencia codtra en el documento origen. **Confirmado:** vínculo y reutilización técnica. **Pendiente:** el algoritmo del llamador FoxPro que construye cuenta/importes/XML y las reglas del proceso633/18. No convertir invdbfcuentas/configuracioncuentas por sí solas en algoritmo de posteo.

## Integridad visible y consecuencias

En la familia contable, solo se identificó PK única de condbfcierre_fiscal.Idcierre. Catálogo, cabeceras y detalle tienen índices no únicos; períodos/tipos sin índice visible en este catálogo. Detalle.idregistro es IDENTITY aunque no se muestra clave única declarada; no confundir IDENTITY con garantía de unicidad. No aparecen FK/CHECK/triggers de tablas contables en los conjuntos actuales. Esta conclusión está limitada al catálogo consultado, no a escritores externos ni SQL dinámico.

La lectura debe rechazar cabecera ambigua por número y nunca colapsar sus líneas. Para descripciones de cuenta/tipo, usar maestro sólo cuando tenga una coincidencia inequívoca; si falta o se duplica, devolver null más advertencia y conservar los datos base. Un detalle repetido por cuenta es una línea real, no un duplicado a eliminar. Validar id/orden sin presumir unicidad que no existe.

## Propuesta de slice de implementación para aprobación del coordinador

Los endpoints actuales permanecen compatibles. Todas las nuevas fechas de filtro son fechas civiles ISO; rango invertido/fecha inválida/page inválida producen400 antes de abrir SQL. Los rangos usan inicio inclusivo y día posterior al final exclusivo, con control del máximo SQL/DateTime. Se propone límite366 días en historial para acotar consulta; es una decisión web explícita de rendimiento, no una regla atribuida al legacy.

| Ruta propuesta | Permiso | Respuesta y reglas |
| --- | --- | --- |
| `GET /api/accounting/catalog?search=&includeInactive=false` | 600 Consultar | Lista `{code,description,parentCode,type,nature,group,level,initialDebits,initialCredits,rawStatus,createdAt}`. Datos guardados, sin saldo calculado. Preservar todos los tipos/grupos/estados como números crudos; no filtrar por tipcue2 sin evidencia de la captura. |
| `GET /api/accounting/entry-type-catalog` | 601 Consultar | Lista `{code,description,rawStatus,lastSequence,visible,sortOrder}` desde tabla. No expone/genera número siguiente como reserva. |
| `GET /api/accounting/journal-history?from=&to=&number=&reference=&type=&status=all&page=1&pageSize=25` | 676 Consultar | `{items:[{number,date,reference,type,concept,debits,credits,rawCancellationStatus,rawPostingStatus}],total,page,pageSize}`. Paginación de cabeceras, pageSize<=100, status all/active/cancelled. No pagina el detalle aplanado. Si la identidad seleccionada es ambigua,409; sin sumas inventadas. |
| `GET /api/accounting/journal-entries/{number}` | 676 Consultar | Cabecera completa, conceptos1/2/3/NCF/actor/fecha de registro/cancelación/estados y `lines:[{id,order,accountCode,accountDescription,debit,credit}]`, más advertencias de maestro.404 ausente,409 cabecera ambigua. No usar INNER JOIN que pierda líneas. |
| `GET /api/accounting/fiscal-closes?year=&includeCancelled=true&page=1&pageSize=25` | 631 Consultar | `{items:[{id,year,userId,entryNumber,startDate,endDate,totalDebits,totalCredits,finalBalance,closingAccount,createdAt,observations,rawStatus,cancelledAt,cancelledBy,cancellationReason}],total,page,pageSize}`. Totales almacenados; no recalcular ni presentar el SP como fórmula anual acotada. |

Los períodos siguen consultándose mediante GET periods actual. Se propone enriquecer solo mediante un nuevo contrato si hace falta estado/solapamiento explícito; no cambiar silenciosamente su respuesta. La lectura de configuración/definición de estados se puede agregar después de verificar permiso propio del menú: retornar campos guardados y líneas sin evaluar `valor`, sin `Resultado` calculado. Los reportes651–655 y su permiso Imprimir no se sustituyen por676 ni se declaran completos por estas consultas.

### Alta de entrada manual: guardas mínimas para un gate separado

Reutilizar POST journal-entries y `pa_con_registros` únicamente tras contrato aprobado. El actor es claims; el navegador no elige proceso/número/XML. Validar longitud efectiva referencia15/concepto70/conceptos2/3 hasta100/NCF19/tipo2/cuenta25, fecha SQL válida y representable, caracteres compatibles con parámetros VARCHAR, importes y totales numeric18,2 exactos, líneas no nulas y órdenes válidos/únicos. Estas salvaguardas de integridad no prueban elegibilidad comercial del catálogo: la clasificación capturable de cuentas debe verificarse por formulario/evidencia equivalente antes de habilitar editores con toda la jerarquía.

Abrir una transacción externa; volver a comprobar y bloquear período único/activo para la fecha, tipo único/activo y cuentas únicas/activas. Bloquear secuencia y rango de número de destino; exigir siguiente secuencia dentro de0..99999999 y que el número generado no exista en cabeceras/detalles ni enlaces inesperados. Los locks pueden ser amplios al faltar índices, por lo que el timeout y error recuperable deben ser explícitos. No prometer idempotencia duradera: doble envío de creación necesita una solución verificada existente o revisión de resultado desconocido antes de reenviar.

Construir un solo Encabezado con Retorno1 y totales recalculados. Consumir todos los resultados, rechazar error técnico/cErrorMessage/no retorno/retornos múltiples o contradictorios y comprobar transacción viva. Releer antes de commit externo: un único número, todos los campos comerciales y actor coinciden exactamente, detalles preservan cuenta/importes/orden/cantidad y el tipo incrementó una sola secuencia sin creaciones implícitas. El output por sí solo no demuestra éxito. Fallo implica rollback externo cuando siga vivo y mensaje sanitizado. Ninguna prueba de este wrapper puede llamar SQL real mientras rija solo lectura.

**Pendientes esenciales para la creación completa:** clasificación de cuentas capturables (control/auxiliar), tratamiento de importes negativos/débito-crédito simultáneos, reglas de edición concurrente con legacy, validación de VARCHAR para la intercalación real, prevención de reenvíos de resultado incierto y enlace seguro con procesos origen. La investigación debe resolverlos o acotar de forma explícita una creación nueva con diferencias aprobadas; no habilitar funcionalidades desconocidas por disponer del SP.
