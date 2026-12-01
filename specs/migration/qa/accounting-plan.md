# QA de migración integral de contabilidad

Fecha: 2026-10-23. Estado: preparación y auditoría estática; investigación REA/SQL y contrato compartido en curso. Este documento no acredita equivalencia comercial ni persistencia ejecutada.

## Restricción vigente y fuentes

La instrucción expresa del usuario para esta tarea es **SQL exclusivamente de lectura**. Se conserva la historia de los intentos contra SERVER1 y LocalDB, y la continuación autorizada selecciona `L` mediante la instancia local punto, bases `duke`, `duke2` y `duke_comun`, coincidente con los alias MCP. No se afirma que L sea equivalente a SERVER1 o LocalDB. Esto sustituye para este alcance las autorizaciones históricas de escritura. No ejecutar INSERT/UPDATE/DELETE, procedimientos mutantes, login de aplicación con auditoría SQL, fixtures con rollback ni cambios de estructura/configuración. No almacenar credenciales ni cadenas de conexión. Verificar el destino real antes de usar sus hallazgos; si MCP no expone el contrato, inspección directa de metadatos de solo lectura en el destino autorizado.

Leídos `AGENTS.md`, `src/Presentation/Web/AGENTS.md`, `specs/03-contabilidad-general.md` y `specs/migration/README.md`. La SPEC 03 es antecedente: sus resultados de agosto y su cliente Orval no sustituyen la revalidación ni la instrucción actual de contratos manuales Zod. Se inspeccionaron código contable Application/Infrastructure/API/Web, configuración de pruebas, fábricas HTTP y los accesos SQL encontrados en todo `tests/`.

## Cobertura comprobada por código

| Área | Evidencia actual | Alcance comprobado y límite |
| --- | --- | --- |
| Servicio de asientos | `src/Application/DukeERP.Application/Modules/Accounting/AccountingCommandService.cs` | Rechaza lista vacía, suma no cuadrada, importe total no positivo y períodos NoExiste/Cerrado. No hay prueba automatizada contable dedicada localizada en el inventario actual. No demuestra validación individual de líneas ni paridad legacy. |
| Cierre fiscal | Mismo servicio; `FiscalCloseWriter.cs` | Verifica existencia del año y ausencia de cierre activo antes del escritor. No demuestra coordinación atómica con otros procesos. |
| API y permisos | `AccountingController.cs`, `ControllersContractTests.cs`, `AuthenticationTests.cs` | Rutas y permisos declarados; contrato general verifica que existan rutas, no sus resultados comerciales. Prueba de actor usa reflexión sobre filtro y comando, sin ejecutar SP. |
| Lecturas SQL | `AccountingQueries.cs` | Catálogo, tipos, períodos y diario; SQL estático parametrizado. Correspondencia de columnas, nulos, estados, alcance empresa y comportamiento efectivo pendientes del destino actual. |
| Escritura | `JournalEntryWriter.cs`, `FiscalCloseWriter.cs` | SP existente, XML y resultados leídos por Dapper. No ejecutado en esta tarea; no hay certificación de guardado/cierre. |
| Web | `src/Presentation/Web/src/Views/contabilidad/` | Esquemas/consultas/componentes existentes. No se localizaron archivos `*.test.*` específicos de contabilidad. No se abrió navegador ni se midieron tamaños en esta auditoría. |

## Aislamiento y ejecución segura

1. `OpeningReferenceLiveTests.cs` **escribe y confirma** un fixture real, y elimina sus datos al terminar. Se habilita con `DUKEERP_ENABLE_OPENING_REFERENCE_LIVE_TESTS=1`. Está fuera del alcance contable y está prohibido ejecutarlo bajo la instrucción actual. Antes de ejecutar `npm run test`, retirar esa variable del proceso de prueba y excluir explícitamente dicha clase. No modificar variables persistentes del usuario.
2. Las lecturas SQL opcionales de ajustes, devoluciones, prefactura y documentos operativos usan `DUKEERP_ENABLE_SQL_READONLY_TESTS` y comparación exacta con Development efectivo en `DevelopmentSqlReadOnlyTestSettings.cs`. No habilitarlas: esa configuración no se ha validado contra la instancia elegida para este trabajo. Retirar del proceso `DUKEERP_ENABLE_SQL_READONLY_TESTS`, `DUKEERP_SQL_READONLY_CONNECTION` y `DUKEERP_OPERATIONAL_READONLY_CONNECTION`, sin imprimir valores.
3. Las dos cancelaciones reales de ajustes/devoluciones llevan `Fact(Skip=...)` permanente. Mantenerlas omitidas. `CancellationApiTestFactory.cs` reemplaza autenticación por memoria y `ISqlConnectionFactory` por un adaptador que lanza al abrir conexión; es el patrón recomendado para pruebas contables HTTP nuevas.
4. `AuthenticationTests.SecurityFactory` sustituye autenticación y varios servicios por memoria, pero no sustituye globalmente `ISqlConnectionFactory`. Las rutas contables con acceso concedido necesitan su propia fábrica que prohíba SQL; las pruebas genéricas anónimas no acreditan esa salvaguarda.
5. `Program.cs` registra adaptadores SQL, pero no se observó apertura SQL de inicio, migración ni hosted service en su configuración actual. La apertura depende del servicio/ruta invocado. Revisar cualquier cambio posterior de arranque antes de pruebas HTTP.
6. Frontend usa Vitest y Axios MockAdapter en pruebas existentes. Las nuevas pruebas contables deben usar `onNoMatch: "throwException"` y datos sintéticos; el navegador debe conectar exclusivamente con una API sintética, sin proxy a SQL ni autenticación real.

## Resultado realmente ejecutado

Comando focal ejecutado el 2026-10-23:

```text
dotnet test tests/Presentation/Api/DukeERP.Api.IntegrationTests/DukeERP.Api.IntegrationTests.csproj --no-restore --filter "FullyQualifiedName~AuthenticationTests.ActorAndOperationalIdentityComeFromClaims" --verbosity minimal
```

Resultado: **falló la compilación, salida 1; cero pruebas ejecutadas**. Domain/Application/Infrastructure/API compilaron; el proyecto de pruebas falló en un archivo local preexistente.

| Incidencia | Severidad | Reproducción | Esperado | Actual / evidencia | Ruta de corrección |
| --- | --- | --- | --- | --- | --- |
| QA-ACC-001 | Alta: bloquea cualquier prueba backend | Ejecutar el comando focal anterior | Compilar y ejecutar exclusivamente la prueba pura de identidad | `OpeningReferenceLiveTests.cs(262,62)`: CS0246 `FactAttribute` no encontrado; línea25 CS0616 atributo inválido. El archivo no importa Xunit. | Coordinador/backend: corregir la importación del archivo existente sin habilitar la prueba real y repetir compilación/prueba focal. |

No se ejecutó SQL, navegador, suite completa, build global ni lint en esta auditoría inicial. La compilación parcial no equivale a un build global aprobado.

Actualización posterior: el coordinador autorizó la corrección mínima del archivo de pruebas preexistente. Además de importar Xunit, el primer intento de `npm run test` descubrió cuatro CS8602 y los analizadores CA1869/CA1861 en ese mismo archivo; no se ejecutó ningún test. Se añadieron comprobaciones explícitas de valor no nulo, anotación `DoesNotReturnIf(false)` de la guarda y caché estática de opciones JSON/arrays constantes. No se modificaron los gates ni la lógica de acceso a SQL y la prueba LIVE sigue deshabilitada. El comando focal anterior pasó después **1/1**. Backend reporta además **20/20** casos nuevos de `AccountingCommandServiceTests` en memoria; resultados globales y navegador se consolidarán en el informe final.

## Hallazgos que requieren oráculo antes de cambiar reglas

| Hallazgo confirmado en código | Riesgo / estado de regla | Prueba propuesta |
| --- | --- | --- |
| `ValidateBalance` compara sumas globales sin validar cada línea | Negativos, dos lados positivos, cuenta vacía y órdenes repetidos pueden superar este paso; la aceptación comercial de esas variantes está pendiente del legacy/SP. | Vectores independientes con cada variante; escritor nunca invocado si el contrato verificado la prohíbe. |
| XML formatea débitos/créditos y totales con `0.00` después del cuadre con decimales originales | Una suma original cuadrada puede dejar de cuadrar tras redondear cada línea. Precisión admitida y orden de redondeo pendientes de SQL/legacy. | Débitos 0.005 + 0.005 frente a crédito0.010, puntos medios y límites de escala; comparar validación, XML y contrato verificado, sin ejecutar SP. |
| Estados de período no enumerados caen al escritor | Un estado desconocido no está rechazado por el switch actual. Contrato de función pendiente de verificar. | Valores fuera de enum y nulo/error de función; no prometer aceptación/rechazo sin la definición verificada. |
| Escritores usan primera fila y no validan todos los resultados ni transacción externa | Riesgo de éxito aparente, error posterior o múltiples filas contradictorias; no se ha probado ejecución real. | ADO.NET fake: resultados vacíos, múltiples, Retorno junto con error, error tardío, transacción abortada; éxito sólo bajo contrato verificado. |
| Consulta de período y escritura se realizan por servicios independientes | La revisión puede quedar obsoleta durante cierre concurrente. Garantía SQL interna pendiente. | Orquestación en memoria y revisión de bloqueos/SP; la concurrencia real queda sin ejecutar por la restricción de lectura. |
| Diario agrupa únicamente por número y toma primera cabecera | Identidad global por número y coherencia de cabecera no verificadas en el destino actual. | Datos sintéticos con duplicados, cabeceras distintas y dos empresas/sucursales; no colapsar documentos sin identidad verificada. |
| Diario usa `BETWEEN @Desde AND @Hasta` | Inclusión del último día depende de hora/tipo y contrato UI; no inferir sólo desde nombre del campo. | Primer/último instante, fin de día, rango invertido y máximo admitido; esperado definido por evidencia. |
| Esquema web convierte cualquier cadena numérica mediante `Number` | Puede admitir NaN o infinito tras transformación; no es validación estricta de respuesta. | Cadenas vacías, texto, límites y números no finitos, enums desconocidos y nulos. |

## Matriz futura de aceptación

Todos los resultados están pendientes salvo donde se registre una ejecución posterior. Las funcionalidades exactas deben derivarse del mapa contable REA/SQL actual; el nombre de un menú o SP no es una regla verificada.

| ID | Flujo / casos | Resultado verificable |
| --- | --- | --- |
| ACC-01 | Inventario completo de menú/programas, reportes y procesos contables | Matriz legacy → evidencia → SQL → API → web → QA sin procesos omitidos silenciosamente; cada conclusión confirmada/inferida/pendiente. |
| ACC-02 | Catálogo y tipos: activos, anulados, jerarquía, naturaleza, cuentas de movimiento | Contrato documenta claves, estados y significado; listados conservan valores y validan respuesta. Modificación sólo con dobles si está especificada. |
| ACC-03 | Períodos: fechas límite, inexistente, cerrado, múltiples coincidencias, estado desconocido | Consulta y reglas del comando coinciden con función/procedimientos verificados; errores claros sin ejecutar escritor cuando corresponde. |
| ACC-04 | Diario: filtros, día final, vacío, paginación/volumen, nulos, anulado, identidad duplicada | Sin pérdidas/mezclas de documentos ni totales inventados; contrato limita rango/volumen según especificación. |
| ACC-05 | Detalle de asiento y referencias de origen | Orden y todas las líneas verificadas conservadas, sin unir sólo por cuenta cuando existan repeticiones. |
| ACC-06 | Alta/edición/anulación/copia/reversión, si las confirma el inventario | Reglas de transición y permisos definidos antes de implementar. Ejecutar comandos sólo en memoria; no certificar persistencia real. |
| ACC-07 | Cuadre, precisión, redondeo, importes máximos y XML | Casos esperados calculados de forma independiente y trazables al contrato legacy/SQL; actor del servidor, tipos/longitudes y escaping exactos. |
| ACC-08 | Cierre mensual/fiscal, reapertura y generación de resultados, si existen | Efectos y límites por período/empresa explícitos; pruebas sólo con adaptadores de memoria. Nunca ejecutar cierre real ni SP indirectamente mutante. |
| ACC-09 | Estados financieros, balanza, mayor, auxiliares y reportes configurables, si existen | Fórmulas, signos, jerarquía, rango, exclusión/inclusión de anulados y saldo anterior respaldados por definiciones/reportes. |
| ACC-10 | Cambio de cuentas y configuración de integración | Dependencias y efectos en asientos/orígenes identificados; ningún renombrado/actualización real durante investigación. |
| ACC-11 | Integraciones ventas/compras/bancos/CxC/CxP/nómina/inventario | Trazabilidad de origen y contabilización sin duplicación; no inferir equivalencia de dos procesos sólo por tablas comunes. |
| ACC-12 | Identidad, permisos por proceso/capacidad, CSRF y sesión revocada | 401/403 antes de abrir SQL; actor manipulado ignorado; lectura sin capacidad de escritura. Fábrica SQL que lanza y cuenta aperturas. |
| ACC-13 | Fallos, timeout, cancelación, respuesta perdida y doble envío | No éxito falso ni reintento automático de resultado desconocido; borrador conservado; garantías duraderas sólo si existen y se verifican. |
| ACC-14 | Móvil390×844, tableta768×1024, escritorio1440×900 y teclado | Registrar tamaños realmente ejecutados, foco, contraste, scroll, lectura de importes, selección SlimSelect, error/carga/vacío/confirmación. Datos de navegador exclusivamente sintéticos. |
| ACC-15 | Impresión/exportación | Campos, signos, acumulados, períodos y permisos coinciden con reporte verificado; no exponer datos privados en evidencia. |
| ACC-16 | Regresión global | `npm run test`, `npm run build`, `npm run lint:web` con gates SQL deshabilitados y archivo live excluido; registrar comandos/salidas reales y advertencias. |

## Puertas de avance y cierre

1. Confirmar herramientas y destino SQL por llamadas actuales. Si MCP apunta a otra instancia, sus metadatos son evidencia de esa otra instancia, no del destino elegido.
2. Inventario contable legacy completo y definiciones SQL verificadas. Resolver incertidumbres esenciales de cálculos/estados/persistencia antes de implementar el flujo afectado.
3. Publicar especificación compartida por alcance verificable, contratos API/errores y casos QA con valores esperados.
4. Backend → frontend; QA funcional con dobles, HTTP sin SQL y navegador sintético. Corregir defectos y repetir los casos afectados.
5. Ejecutar comandos globales seguros tras resolver QA-ACC-001. Conservar evidencia sanitizada; no registrar credenciales, cadenas ni filas comerciales privadas.
6. Cierre honesto: separar código implementado, pruebas con dobles, lectura SQL real, análisis estático y persistencia no ejecutada. Bajo la prohibición actual no se puede certificar guardado, auditoría, bloqueos ni cierres reales.

## Continuación con catálogo directo verificado en L

La raíz informó autorización para continuar las alternativas de conexión y comprobó mediante SELECT directo la identidad L/duke, versión 17.0.1145.4 y VIEW DEFINITION=1. QA inspeccionó sin ejecutar SQL el archivo [accounting-sql-catalog-2026-10-23.json](../evidence/accounting-sql-catalog-2026-10-23.json). Contiene metadatos y definiciones de las tres bases. Esta evidencia permite analizar contratos SQL de L; no prueba funcionamiento runtime de FoxPro ni persistencia de comandos. LocalDB con autenticación Windows no contiene las tres bases: no debe usarse como sustituto vacío.

El [informe del gate técnico](accounting-validation.md) conserva los resultados de la fase previa: 409 pruebas backend y 249 frontend aprobadas, siete SQL omitidas, build/lint correctos y nueve escenarios de navegador sintético. Esos resultados no se extienden automáticamente a las capacidades nuevas. No correr globales hasta recibir los contratos y el código de backend/frontend de la nueva fase.

### Contratos SQL observados y garantías mínimas

| Objeto / evidencia de L | Confirmado por definición y metadatos | Condición para habilitar capacidad web |
| --- | --- | --- |
| `pa_con_registros` | INSERTAR/MODIFICAR, parámetro XML y número OUTPUT, transacción interna. Si número está vacío fuerza INSERTAR. Inserta tipo NO DEFINIDO si no existe; incrementa secuencia. Sólo valida cabecera global, no la correspondencia de cada cuenta/línea ni período activo. | Antes de writer: comando explícito y actor de claims, tipo único/activo verificado, límites reales y escala; período único activo, cuentas/capacidades según regla compartida. Nunca convertir falta de número de edición en alta silenciosa. |
| Detalle de `pa_con_registros` | XML lee cuenta a nvarchar(25), importes numeric(18,2), orden int. Cabecera usa totales XML separados y no verifica sumas de líneas. | Calcular totales desde líneas en API; máximo numeric(18,2) por línea y total, precisión exacta sin redondeo; no confiar totales del navegador. Valor límite 9,999,999,999,999,999.99 y exceso de un centavo deben tener casos independientes. |
| Límites SP frente a tabla | Referencia SP varchar(20), tabla char(15). Concepto SP varchar(100), tabla nvarchar(70). Conceptos2/3 tabla nvarchar(100), SP varchar(100). Número10, tipo2, NCF19. | Validar el mínimo límite efectivo: referencia15 y concepto70. Detectar conversión de caracteres a varchar/code page antes de prometer conservación Unicode; no aceptar truncación silenciosa como éxito. Los caracteres XML y sus longitudes necesitan casos propios. |
| MODIFICAR | Borra detalle completo, actualiza cabecera y restablece nulo=0/cancelación vacía; consume además Codtip/Estreg/Notpag desde XML. | No ofrecer edición general hasta verificar estados, origen, efectos y conservación. Documento anulado/procesado o vinculado no debe reactivarse por omitir campos. Revisión/huella de cabecera y detalle completos y comprobación posterior son necesarias si se habilita edición. |
| Resultados / transacciones | Validación retorna Retorno vacío+cErrorMessage; CATCH retorna Retorno vacío y campos técnicos. Éxito sólo emite fila cuando XML Retorno=1. Cierre anidado usa Retorno=0 para omitir éxito del SP interior, pero sus errores sí pueden emitirse. | Consumir todos los conjuntos y errores tardíos; un Retorno no vacío de una primera fila no basta. OUTPUT, resultado y lectura posterior deben coincidir. Transacción abortada/rollback interno impide éxito. Error público sanitizado, sin SQL/datos técnicos. |
| `pa_con_genera_secuencia` | Actualiza ultsec y arma codtip+RIGHT ocho dígitos. No es una lectura ni una reserva inocua. | Nunca ejecutarlo en investigación/GET; numeración sólo dentro del comando autorizado y verificado. No prometer idempotencia duradera o ausencia de colisión por tener un número visual. |
| `fun_gen_obtener_estatus_periodo_contable` | Asigna estper para todas las filas cuyo rango incluye la fecha y devuelve -1 si no encuentra. No detecta períodos superpuestos. | La función por sí sola no acredita período único. Casos con dos períodos coincidentes, nulos/estados desconocidos y huecos no pueden resolverse eligiendo arbitrariamente la última fila. |
| Índices/relaciones actuales | Catálogo, registros y detalles muestran índices no únicos; período/tipo sin clave única listada; cierre tiene PK Idcierre, no una unicidad anual. No se encontraron FK/triggers bajo la visibilidad recogida. | Tratar identidad ambigua explícitamente; no seleccionar First ni agrupar cabeceras diferentes en un documento. La falta de FK no equivale a inexistencia de efectos/aplicaciones externas. Revisar garantías con transacción y postcondiciones sin añadir estructura. |
| Vistas de diario/detalle | INNER JOIN con cabecera, catálogo y tipos; no filtran nulo ni estreg. `view_con_detalle_registros2` sí limita nulo=0 y estreg=0. | Definir qué vista corresponde a cada reporte. Un detalle huérfano puede desaparecer en JOIN; no afirmar que una vista representa todas las líneas sin comprobar correspondencia. Nunca intercambiar vistas por semejanza de nombres. |
| `pa_con_cierre_periodo_fiscal` | Primeros once meses deben estar cerrados; usa cuenta configurada numero200. Acumula cuentas grucue>3 con nulo=0 y fecha<=EOMONTH final, **sin límite inferior de inicio**. Genera asiento CI, inserta cierre y tiene rollback interno. | No habilitar cierre, reapertura ni previsualización presentada como fórmula anual hasta acordar la acumulación real, configuración única, duplicación, estados y resultados completos. Probar sólo en memoria; nunca ejecutar para "ver qué retorna". |
| `pa_con_cambiocuentas` | Guarda auditoría/copia de detalle origen y cambia todas las coincidencias a destino; no limita por período ni estado y no valida existencia de cuenta destino. | Mantener pendiente mientras alcance, permisos, cuenta destino y protección de documentos cerrados no estén verificados. No tratarlo como mantenimiento del nombre de una cuenta. |

La tabla anterior distingue hechos de contrato y salvaguardas propuestas: éstas deben fijarse en especificación compartida antes de cambiar producción. La existencia de un SP no autoriza habilitarlo sin entender efectos y errores.

### Casos concretos para capacidades nuevas

| ID | Capacidad | Casos mínimos y criterio de aceptación |
| --- | --- | --- |
| ACC-N01 | Listado paginado de asientos | Cabeceras sin duplicar por cantidad de líneas; paginación estable y total consistente; buscar número/referencia/concepto sólo según contrato; filtros desde/hasta reales e inclusión de todo el día final si queda definido. Validar rangos antes de SQL. |
| ACC-N02 | Detalle por número | Ausente404; cabecera duplicada409; detalle completo preserva posición/cuenta/importes, incluyendo repetidos; cabecera sin detalle se identifica explícitamente; cuentas/tipos faltantes no desaparecen sin aviso. Campos de autor/estado/cancelación provienen del servidor. |
| ACC-N03 | Consulta de períodos | Agrupación año/mes no oculta filas duplicadas ni superposición; estados desconocidos no se etiquetan Activo; fechas datetime no se convierten en fechas civiles con desplazamiento de zona. Los estados de cierre se muestran sin ejecutar transición. |
| ACC-N04 | Catálogo de cuentas/tipos | Cuenta código máximo25, descripciones/controles/naturaleza/nivel/grupo conservados; tipo anulados/ocultos/numord/ultsec sólo con sentido especificado. Selecciones buscables SlimSelect y ninguna creación contextual sin contrato verificado. |
| ACC-N05 | Preparación de alta | Fecha válida, período único activo, tipo existente activo, referencia15/concepto70/NCF19, códigos25 y cantidad máxima de líneas definida; precisión exacta y máximo numeric(18,2) de línea/total; actor no manipulable; cuenta y orden ambiguos rechazados según regla acordada. |
| ACC-N06 | Writer de alta con ADO.NET fake | XML y diez parámetros exactos según metadata; un Encabezado, todos Detalles y escape correcto; OUTPUT consistente; ausencia/duplicidad/contradicción/error posterior causan fracaso; transacción y readback verifican conservación completa antes de commit externo. No usar `new SqlConnection` en estos tests. |
| ACC-N07 | Edición/anulación/reversión | No implementar por analogía con INSERTAR. Exigir contrato propio de identidad/estado/capacidad/huella/origen y efectos; prueba de falta de número nunca llama SP como INSERTAR. Si las reglas siguen incompletas, acción ausente con razón explícita en documentación. |
| ACC-N08 | Reporte diario | Permiso654 y capacidad Imprimir separados de consulta676; esquema agrupa por documento sin mezclar cabeceras; anulados visibles y totales excluidos sólo si lo define el reporte; comparar campos/grupos de conrepdiario001 sin inferir su dataset. |
| ACC-N09 | Impresión de catálogo | Consulta600 no concede impresión651. Jerarquía/niveles, C/A y DEB/CRE según reporte confirmado; ningún cálculo de saldo inventado. HTML/PDF sólo si contrato verificable y no dependiente de fórmulas ausentes. |
| ACC-N10 | Mayor/balanza/estados | Requieren definición del saldo anterior, acumulación, naturaleza, anulados y propagación al padre. conrepactividad003 difiere de001/002; no reutilizar automáticamente su fórmula. Resultado/Balance preparados externamente siguen pendientes mientras no se recupere su construcción. |
| ACC-N11 | Cierre/posteo | Casos de meses abiertos, períodos superpuestos, cuenta200 ausente/duplicada, cero diferencia, duplicación y error anidado; sólo simulación. Concurrencia y persistencia reales se documentan sin ejecutar bajo la regla de lectura. |
| ACC-N12 | HTTP y sesión | Por endpoint: anónimo401, capacidad ajena403, consultar no crea/imprime, CSRF, actor claims; fábricas con conexión que lanza y contador0 para rechazo y lógica en memoria. No login real. |
| ACC-N13 | Navegador y permisos | Tres tamaños reales 390×844/768×1024/1440×900, búsquedas/paginación/detalle, back/cancelación, error/vacío/loading/contrato inválido, scroll interno, foco y borrador tras error si hay formularios. Reset de sesión limpia datos pendientes, sin solicitudes antiguas que reaparezcan. |

Los casos ACC-N son un plan, no resultados. Backend comunica primero contratos/errores reales, frontend los consume y QA amplía fixtures por ese contrato. Se mantienen los gates LIVE/SQL deshabilitados y sólo se ejecutan globales al quedar lista la nueva implementación; todo resultado nuevo se registra aparte del gate técnico histórico.
