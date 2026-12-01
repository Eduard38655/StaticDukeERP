# Lectura contable completa: contrato de implementación

Fecha: 2026-10-23. Estado: consultas y reportes implementados y validados, sin escritura SQL. Continúa [investigación general](accounting-migration-spec.md). Fuente SQL actual: [catálogo directo L](evidence/accounting-sql-catalog-2026-10-23.json), tras MCP y comprobación de identidad L/duke, L/duke2 y L/duke_comun. Las credenciales suministradas expresamente se mantienen en memoria; configuración no modificada. [Validación de la entrega](qa/accounting-read-validation.md).

## Evidencia y decisiones

LocalDB con Windows conecta pero no contiene las tres bases visibles bajo la instancia; la investigación continúa en L, donde MCP y acceso directo coinciden y VIEW DEFINITION está disponible. No se ejecutan escrituras, SP comerciales, autenticación de aplicación ni pruebas reales mutantes. La API conserva su fábrica/configuración de conexión actual; los lectores no contienen endpoints ni credenciales fijos.

Se leen tablas verificadas: condbfcatalogo, condbftipos, condbfregistros, condbfdetregistros y condbfcierre_fiscal. Las vistas INNER JOIN pueden ocultar/multiplicar documentos; no se usan para reconstruir detalle. La consulta de calidad actual detectó veinte cabeceras con importes distintos de sus líneas en duke y diecisiete códigos de tipo duplicados en duke2. Se conservan los valores; nunca se reparan ni se usa un maestro arbitrario.

## Contratos públicos

Todos los nombres JSON son camelCase; fechas son strings ISO del servidor; importes son decimal de servidor. Los campos son no nulos salvo donde se indica.

- GET /api/accounting/catalog?search=&includeInactive=false, 600 Consultar. Array de {code,description,parentCode,type,nature,group,level,initialDebits,initialCredits,rawStatus,createdAt}; códigos/textos string, createdAt fecha, demás numéricos. Búsqueda literal por código/descripción máximo70; códigos duplicados409. No editar ni recalcular saldos iniciales.
- GET /api/accounting/entry-type-catalog?includeInactive=false, 601 Consultar. Array {code,description,rawStatus,lastSequence,version,displayOrder}; version/displayOrder numéricos anulables, resto no nulos. Secuencia es valor almacenado, no próximo número. Código duplicado409.
- GET /api/accounting/journal-history?from=&to=&number=&reference=&type=&status=all&page=1&pageSize=25, 676 Consultar. from/to fechas civiles obligatorias1753..9999, ordenadas, máximo366 días inclusive; fecha final incluida con límite exclusivo al día siguiente. number subcadena literal máx10, reference subcadena literal máx15, type exacto máx2. status all/active/cancelled filtra nulo sin inventar estados; all conserva desconocidos. page1..1000000 y pageSize1..100. Resultado {items,page,pageSize,totalItems,totalPages}. Cada item JournalHeader={number,date,reference,type,concept,debits,credits,rawCancellationStatus,rawPostingStatus}. Documento paginado por cabecera; no por líneas. Código de documento ambiguo409 sin agrupar.
- GET /api/accounting/journal-entries/{number}, 676 Consultar. Número máx10;404 ausente/409 ambiguo. Resultado {header:JournalHeader,concept2:string|null,concept3:string|null,ncf:string,userId:number,createdAt:fecha|null,cancelledAt:fecha,cancelledBy:number,cancellationReason:string,typeDescription:string|null,lines:[{id,order,accountCode,accountDescription:string|null,debit,credit}],detailDebits,detailCredits,warnings:string[]}. Una descripción de maestro se muestra solo si ese código tiene exactamente una fila. Nunca elimina ni agrupa líneas. Conserva totales de cabecera y agrega sumas de detalle separadas; si difieren, advierte sin corregir.
- GET /api/accounting/fiscal-closes?year=&includeCancelled=true&page=1&pageSize=25, 631 Consultar. year opcional1753..9998, paginación igual al historial. Resultado paginado con items {id,year,userId,entryNumber,startDate,endDate,totalDebits,totalCredits,finalBalance,closingAccount,createdAt,observations,rawStatus,cancelledAt,cancelledBy,cancellationReason}. Todos no nulos conforme tabla actual. No se ejecuta cierre ni se interpreta su saldo como ganancia del período si falta regla.

Los errores propios son ProblemDetails400/404/409 con códigos Accounting.InvalidFilter/InvalidNumber/NotFound/AmbiguousIdentity; errores de proveedor siguen middleware común. Campos monetarios/códigos y estados guardados no se recalculan. Precisión desconocida/estado desconocido no se convierte a cero/Activo.

## Consistencia, seguridad y arquitectura

Nuevo puerto Application IAccountingReadQueries, adaptador Infrastructure AccountingReadQueries, controlador MVC AccountingReadController en API; ningún SQL en controlador ni React. Se mantienen endpoints históricos. SQL estático parametrizado; caracteres LIKE escapados y fechas tipadas. La fábrica de conexión existente determina empresa; no combinar bases por número ni elegir conexión desde el navegador.

El detalle utiliza transacción de lectura serializable corta para cabecera/líneas/maestros, sin sentencia mutante. Su commit libera bloqueos; no guarda datos. Índices actuales por número apoyan la lectura; timeout y cancelación se propagan. Count y página provienen de la misma sentencia con CTE para conservar total en página vacía. No garantizar snapshot frente a todas las operaciones legacy fuera de esa lectura ni paridad de runtime FoxPro.

## Interfaz y aceptación

Ampliar la página /contabilidad existente con componentes nuevos en modules/accounting. Conservar períodos actuales y mejoras de fechas/race/session. Mostrar catálogo buscable, tipos completos, historial con filtros/paginación, detalle accesible y cierres guardados. Las selecciones relacionales usan SlimSelect. Un usuario sólo631 puede abrir contabilidad; cada sección exige su permiso y no solicita endpoints de otras secciones.

- Contratos Zod manuales; datos numéricos sólo finitos.
- Carga, vacío, error y reintento; cancelar/descartar respuestas antiguas.
- Alertas de integridad legibles, totales guardados y sumas diferenciados.
- Mobile390×844, tablet768×1024 y desktop1440×900 realmente revisados.
- Pruebas SQL ADO.NET fake y HTTP con autenticación/fábricaSQL sustituidas; ninguna escritura real.
- Lecturas reales permitidas para compilar y comparar conteos anónimos contraL, sin exportar filas comerciales.
- npm run test/build/lint:web tras implementación; QA corrige y revalida.

## Límites del slice

### Extensión verificada de impresión: catálogo y diario

Se añaden sólo los reportes cuyos campos/reglas están confirmados en conrepcatalogo.FRX y conrepdiario001.FRX. GET /api/accounting/reports/catalog?search=&includeInactive=false exige651 Imprimir (incluye Consultar según política vigente) y devuelve el mismo array de catálogo. GET /api/accounting/reports/journal exige654 Imprimir y recibe from/to/number/reference/type/status del historial, sin paginación de usuario; devuelve {generatedAt,from,to,documents:AccountingJournalDetail[],totalDebits,totalCredits}. Se limita a50 documentos por emisión para acotar lectura y memoria; exceso400 Accounting.ReportTooLarge pide reducir filtros. No imprimir una página parcial como reporte completo.

El diario imprime cabeceras y líneas guardadas. Totales globales suman débitos/créditos de líneas únicamente cuando nulo=0, confirmado por IIf(Nulo=0,MonDeb,0) y equivalente crédito del FRX. No usar totales de cabecera para ocultar diferencias. Documentos se ordenan por fecha/número para lectura; se revalida que el conjunto de cabeceras y su estado no cambió durante la preparación y se rechaza409 si cambia. Cada detalle tiene lectura coherente independiente; no se promete snapshot global durante toda la emisión ni ausencia de cambios posteriores.

React ofrece Reportes y rutas de impresión específicas con permisos651/654 Imprimir. La vista permite revisar y pulsar Imprimir/GuardarPDF, conserva warnings y diferencia entre valores guardados/sumas. No convertir impresión en permiso676 ni600. Se prueban permisos, límite, totales de anulados, conjuntos cambiados y contratos con datos sintéticos.

No incorpora escritura de catálogo/tipos/períodos, modificación/anulación de asientos, cierre mensual, posteo inicial, pase, cambio de cuentas ni cálculo de BalAnt/balance/Resultado. El SP de cambio de cuenta referencia tablas ausentes; no se crean. El registrador/cierre existentes requieren otro gate de salvaguardas antes de ampliar comandos. No presentar este slice como toda la contabilidad operativa.
