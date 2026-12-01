# Contabilidad: cobertura backend y contrato existente

Fecha: 2026-10-23. Responsable: backend. Investigación de código, sin llamadas a API ni a SQL. Se leyeron `AGENTS.md`, `specs/03-contabilidad-general.md` y el índice de migración. No hay `AGENTS.md` anidados en Domain/Application/Infrastructure/API/tests. La instrucción específica del usuario para esta investigación exige **solo lectura** en SQL y prevalece sobre la autorización histórica de escrituras. No se cambiaron configuración, estructura SQL ni código de producción.

## Alcance de la evidencia

**Confirmado en código:** existe una vertical contable con modelos en Domain, puertos/servicio en Application, Dapper en Infrastructure y un controlador MVC. **Pendiente:** comprobar sus contratos contra el destino SQL expresamente suministrado y reconstruir cada proceso de FoxPro. La etiqueta histórica «Implementado» de SPEC 03 prueba su entrega acotada, no la cobertura de toda la contabilidad legacy. La mención a Orval en esa SPEC está superada por los contratos manuales Zod exigidos actualmente.

Esta auditoría no certifica paridad funcional, ejecución de procedimientos ni persistencia. Las comprobaciones SQL/REA actuales y sus fuentes deben enlazarse desde la especificación de continuación antes de modificar consultas o comandos.

## Superficie actual

Todos los endpoints siguientes pertenecen a `src/Presentation/Api/DukeERP.Api/Controllers/AccountingController.cs` y devuelven JSON. Las rutas están registradas por MVC y sus servicios se registran en `Program.cs`.

| Endpoint | Acceso declarado | Contrato actual y fuente |
| --- | --- | --- |
| `GET /api/accounting/accounts` | 600 Consultar | Lista completa de `Account(Codigo,Descripcion,Tipo,Naturaleza,Grupo,Nivel)`. `AccountingQueries.cs:18` consulta catálogo con `nulo=0`. |
| `GET /api/accounting/entry-types` | 601 Consultar | Lista completa de `JournalEntryType(Codigo,Descripcion)`. `AccountingQueries.cs:39` consulta tipos con `nulo=0`. |
| `GET /api/accounting/periods` | 602 Consultar | Lista de `AccountingPeriod(Anio,Mes,Descripcion,FechaInicio,FechaFin,Estado)`. `AccountingQueries.cs:56`. |
| `GET /api/accounting/journal-entries?desde=...&hasta=...` | 676 Consultar | Lista de `{entry,lines}`. `AccountingQueries.cs:76` usa diario, agrupa únicamente por número, conserva totales de cabecera y detalle. Sin paginación ni consulta por identidad dedicada. |
| `POST /api/accounting/journal-entries` | 626 Crear | Fecha, referencia, tipo, tres conceptos, NCF, usuario y líneas cuenta/débito/crédito/orden; devuelve `{numeroEntrada}`. `AccountingController.cs:35`, contratos bajo `Modules/Accounting/Contracts`. |
| `POST /api/accounting/fiscal-closes` | 631 Crear | Período, usuario y observaciones; devuelve `FiscalClose(Periodo,TotalDebitos,TotalCreditos,SaldoFinal,CuentaCierre,Observaciones)`. `AccountingController.cs:46`. |

No existen en esta vertical endpoints de alta/modificación/anulación de cuentas, tipos o períodos; modificación/anulación de entradas; consulta de cierre; cambios de cuentas; mayor/auxiliar; balance de comprobación; estados financieros y definición de estados. Las capacidades requeridas deben comprobarse contra el inventario legacy, no suponerse por sus nombres.

## Objetos referenciados en la implementación

Inventario **confirmado por fuente C#**, todavía sin verificar existencia/definición en el destino actual:

| Objeto | Uso actual |
| --- | --- |
| `dbo.condbfcatalogo` | Lectura de cuentas: `codcue`, `descue`, `tipcue`, `natcue`, `grucue`, `nivcue`, `nulo`. |
| `dbo.condbftipos` | Lectura de `codtip`, `destip`, `nulo`. |
| `dbo.condbfperiodos` | Lectura de `numper`, `Ordper`, `desper`, `fecini`, `fecfin`, `estper`; existencia por año. |
| `dbo.View_Con_Diario` | Número/fecha/referencia/totales/concepto/nulo/cuenta/débitos/créditos/orden. |
| `dbo.fun_gen_obtener_estatus_periodo_contable` | Estado para la fecha del asiento. |
| `dbo.condbfcierre_fiscal` | Comprobar cierre activo por año y recuperar cierre por `codtra`. |
| `dbo.pa_con_registros` | Comando INSERTAR desde `JournalEntryWriter`. No ejecutado en esta investigación. |
| `dbo.pa_con_cierre_periodo_fiscal` | Comando de cierre desde `FiscalCloseWriter`. No ejecutado en esta investigación. |

La SPEC histórica enumera otras tablas/vistas/SP que el backend actual no usa directamente. No convertir esa lista en contrato actual sin inspección MCP y, si falta definición, lectura directa.

## Reglas comprobables en el código

- **Confirmado:** `AccountingCommandService.cs:79` exige al menos una línea, igualdad exacta de sumas débito/crédito y suma positiva. La regla utiliza `decimal`.
- **Confirmado:** antes del escritor, `AccountingCommandService.cs:38` rechaza estado `NoExiste=-1` y `Cerrado=1`. El dominio define `Activo=0`.
- **Confirmado:** antes del cierre, `AccountingCommandService.cs:60` exige cualquier período del año y ausencia de cierre activo. Son lecturas separadas del escritor.
- **Confirmado:** `JournalEntryWriter.cs:68` construye XML mediante `XElement`; conserva orden recibido y convierte importes y totales a formato `0.00` con cultura invariante. No concatena SQL ni XML manualmente.
- **Confirmado:** el escritor de asientos envía diez parámetros a `pa_con_registros`, con proceso fijo `INSERTAR`; no ofrece edición por ese método. El de cierre envía `Numero_Periodo`, `Codusu`, `Observaciones`.
- **Pendiente:** los valores reales permitidos, escala, redondeo, clasificación de cuentas, fechas, estados, secuencia, auditoría y efectos de ambos procedimientos deben obtenerse de su definición y evidencia legacy. No se presentan las decisiones C# como reglas ya corroboradas del sistema original.

## Seguridad existente

**Confirmado:** `Program.cs:147` exige autenticación por política global. `RequireAccessAttribute` comprueba permiso Consultar además de la capacidad solicitada, y deniega capacidades desconocidas. Las escrituras declaran los permisos específicos de la tabla anterior.

**Confirmado:** aunque los contratos públicos reciben `CodigoUsuario`, `Program.cs:219` registra `AuthenticatedActorFilter`; el filtro sustituye dicho campo por `NameIdentifier` del usuario autenticado antes de ejecutar la acción. `AuthenticationTests.cs:315` contiene una prueba de ese mecanismo con el comando fiscal real. No se considera el campo del cuerpo una prueba de suplantación. La cadena completa de autorización/CSRF de cada endpoint contable requiere casos HTTP dedicados.

**Pendiente:** contrastar los códigos 600/601/602/626/631/676 con procesos/permisos del servidor objetivo. La matriz legacy histórica contiene esos seis códigos, pero procede de otra inspección y su enlace exacto de proceso/SQL se marcó pendiente.

## Hallazgos que requieren corrección o decisión respaldada

| ID | Severidad preliminar | Confirmado / inferido / pendiente | Reproducción y resultado esperado frente al actual |
| --- | --- | --- | --- |
| ACC-B01 | Alta | Confirmado estáticamente | Sumas exactas de 0.006+0.006 débito frente a 0.012 crédito superan validación; XML serializa líneas débito 0.01+0.01 y crédito 0.01. La cabecera se serializa 0.01/0.01. Se requiere rechazo por escala o política verificada antes de generar XML; hoy puede entregar detalle descuadrado al SP. No se ejecutó SQL. |
| ACC-B02 | Alta | Confirmado estáticamente | Un proveedor de estado devuelve `(PeriodLookupStatus)2`: el switch omite rechazo y llama al escritor. Se requiere rechazo de estado desconocido, no tratarlo implícitamente como abierto. La posibilidad de ese valor en SQL real permanece pendiente. |
| ACC-B03 | Alta | Confirmado estáticamente | Líneas con negativos compensados, débito y crédito simultáneos en una línea, cuentas vacías/desconocidas o orden duplicado pueden satisfacer suma global. No hay validación por línea ni catálogo/tipo en servicio. Deben fijarse reglas desde legacy/SQL antes de habilitar el flujo completo. |
| ACC-B04 | Alta | Confirmado estáticamente; efectos SQL pendientes | Ambos writers aceptan el primer `Retorno` no vacío de un solo conjunto leído mediante `QueryAsync`. No verifican todos los resultados ni contradicciones; además pueden propagar `CErrorMessage` crudo. Se requiere contrato de resultado completo y errores sanitizados. Un `Retorno` concreto no debe asumirse éxito sin definición verificada. |
| ACC-B05 | Alta | Confirmado estáticamente; atomicidad SQL pendiente | No hay transacción externa en los writers, revalidación de período bajo bloqueo ni postcondiciones. La existencia del cierre y los estados se consultan antes en conexiones separadas. No se garantiza atomicidad ni protección de doble envío/concurrencia en C#; el SP puede proveer parte y debe inspeccionarse. |
| ACC-B06 | Media | Confirmado estáticamente | Diario acepta fechas sin validación de orden/rango y usa BETWEEN inclusivo. `hasta=2026-10-23T00:00:00` excluye horas posteriores del día si existen. Se requiere definir fecha civil y límites junto a evidencia del tipo almacenado; no cambiar SQL sin esa comprobación. |
| ACC-B07 | Media | Confirmado estáticamente; colisiones pendientes | Diario agrupa por `Numreg` y toma `First()` como cabecera sin verificar coherencia, identidad única ni unión de la vista. Confirmar claves/duplicados/orígenes; ante ambigüedad no mezclar documentos. |
| ACC-B08 | Media | Confirmado por búsqueda de código | No se localizaron pruebas dedicadas del servicio, lectores ni escritores contables en `tests` actuales. Hay pruebas generales de existencia de rutas y una del filtro de actor, insuficientes para cálculos/XML/transacciones/cierre. La validación histórica de SPEC 03 no sustituye regresiones reproducibles actuales. |

Las severidades son preliminares porque esta fase inspeccionó código. No se afirma que datos reales ya hayan sufrido esos efectos.

## Pruebas necesarias para el siguiente gate

1. Dobles de Application: vacío/descuadre/cero; escala y límites verificados; estado ausente/cerrado/desconocido; período de cierre inexistente/ya cerrado; cancelación; escritor nunca invocado en rechazo.
2. Dobles de proveedor: XML exacto y parámetros; todos los conjuntos/resultados; errores posteriores; transacción abortada; conservación de cabecera/detalle y rollback cuando corresponda al contrato final.
3. HTTP aislado sin SQL: anonimato, Consultar/Crear/Modificar/Cancelar/Imprimir por proceso, CSRF, actor de claims, entradas inválidas, errores sanitizados y respuestas tipadas.
4. Lecturas reales únicamente después de inspección actual: identidad servidor/base, metadatos y `SELECT TOP(0)` de lectores; agregados sanitizados para estados, precisión e identidad. No ejecutar SP mutantes ni login/auditoría que escriba.
5. Regresión global `npm run test`, `npm run build`, `npm run lint:web` a cargo del coordinador/QA tras las correcciones. No se ejecutaron aún en esta auditoría documental.

## Recomendación y secuencia

Completar primero el inventario REA/MCP y separar procesos de mantenimiento, asientos, informes/estados y cierres. Publicar una continuación compartida de SPEC 03 con cada regla confirmada/inferida/pendiente y el contrato SQL realmente inspeccionado. Reutilizar las capas actuales; no crear un módulo paralelo.

La primera implementación segura es reforzar validación/contratos y completar consultas verificadas. Los comandos y sus pruebas pueden implementarse contra dobles según reglas verificadas sin escribir en SQL real; no se certificará persistencia mientras siga la instrucción de solo lectura. No reutilizar procedimientos cuyos resultados/efectos sean desconocidos ni añadir objetos para suplirlos. Investigación/backend/frontend/QA deben acordar explícitamente qué parte cuenta como completa y qué limitaciones pertenecen a evidencia no disponible.

## Corrección del gate técnico, 23 de octubre

Tras el handoff de [la especificación compartida](accounting-migration-spec.md), se corrigió exclusivamente `AccountingCommandService` y se agregó `AccountingCommandServiceTests`. No cambian SQL, escritores, parámetros, configuración ni reglas sobre negativos/cuentas.

- Un importe de débito o crédito que no sea matemáticamente exacto a dos decimales produce `Accounting.JournalEntryAmountPrecision` (validación, HTTP 400) antes de consultar período/escritor. `1.000` sigue siendo válido; no hay redondeo de entrada.
- Solo `PeriodLookupStatus.Activo` permite invocar el escritor. Los errores `PeriodNotFound`/`PeriodClosed` se conservan; valores desconocidos producen `Accounting.PeriodStatusUnknown` (validación, HTTP 400).
- Colección nula y vacía conservan `Accounting.JournalEntryEmpty`. El desbordamiento al acumular cualquier lado produce `Accounting.JournalEntryAmountOutOfRange` (validación, HTTP 400), sin llamadas a dependencias. Tras verificar igualdad se comprueba positividad de un solo lado, evitando sumar innecesariamente ambos totales.

ACC-B01 y ACC-B02 quedan corregidos en el servicio; los riesgos de contrato/persistencia ACC-B03–B07 permanecen abiertos. La colección de pruebas dedicada cubre veinte casos íntegramente en memoria: precisión por ambos lados, el contraejemplo de redondeo, centavos exactos/ceros de escala, períodos desconocidos/cerrado/ausente, null/vacío, descuadre/cero/negativo global, overflow de ambos lados y totales balanceados sin sumarlos entre sí. Ningún doble usa conexión SQL.

Validación focal ejecutada: `dotnet test tests/Presentation/Api/DukeERP.Api.IntegrationTests/DukeERP.Api.IntegrationTests.csproj --no-restore --filter FullyQualifiedName~AccountingCommandServiceTests` terminó correctamente: **20 aprobadas, 0 fallidas, 0 omitidas**. Se recompilaron Domain/Application/Infrastructure/API/tests sin errores ni advertencias. `git diff --check` correcto para los tres archivos propios. QA coordina además los tres comandos globales obligatorios después de integrar frontend.
