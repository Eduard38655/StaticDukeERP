# Pantallas restantes del menú de procesos

Fecha: 2026-10-17. Investigación y coordinación: raíz; backend, frontend y QA especializados. Estado: **consulta implementada y validada con dobles; continuación de investigación y aislamiento de pruebas**. Registro, modificación, recepción y cierre permanecen pendientes; las dos anulaciones posteriores se detallan abajo. No declarar migración comercial completa.

Actualización 2026-10-18: se implementaron revisión y anulación protegida de órdenes y cuadres, según [contrato OC](procurement-workflows-spec.md) y [contrato de caja](cash-cancellation-spec.md); [validación final con dobles](qa/cancellation-workflows-validation.md). Estas dos acciones amplían el alcance histórico de solo consulta descrito abajo. Registro/edición/recepción/cierre y anulaciones de compras/devoluciones continúan fuera del alcance listo. El endpoint explícito `.` con credenciales SQL Development ya permite acceso y devuelve servidor L para las tres bases; sustituye el bloqueo de acceso LocalDB durante esta investigación sin cambiar la configuración del API.

## Objetivo y alcance

Continuación posterior del 18 de octubre: también se implementó [editar la referencia de inventario inicial pendiente](opening-reference-spec.md), conservando fecha/ámbito/renglones y usando el SP existente con guardas y postcondiciones. [QA actual](qa/opening-reference-validation.md). No habilita altas, conteos, modificación de cantidades ni cierre; la mención general a edición pendiente conserva esta excepción acotada.

Hacer accesibles las pantallas existentes de Facturación, Devoluciones de Ventas y Ajustes, y añadir consultas reales de Orden de Compras, Compras, Devoluciones de Compras, Inventario Inicial y Cuadre de Caja. **Prefactura no se modifica**. Facturas, pedidos y cotizaciones conservan sus contratos y reglas.

Flujo: abrir menú autorizado → consultar historial → buscar/filtrar → paginar → abrir detalle → volver conservando filtros. Mostrar carga, vacío, error recuperable, documento inexistente y conflicto de identidad. No ofrecer guardado ni cierre que simulen estar implementados.

## Investigación y certeza

- **Confirmado, código actual:** existen rutas, servicios y pruebas para Devoluciones de Ventas y Ajustes. El menú restringe su lista de procesos a Prefactura/Pedidos/Cotizaciones y oculta pantallas ya implementadas. Ver informes [backend](backend-remaining-coverage.md) y [frontend](frontend-remaining-coverage.md).
- **Confirmado, MCP actual:** alias Duke/duke, Duke2/duke2 y Duke_comun/duke_comun disponibles en L, SQL 17.0.1145.4. MCP describe tablas pero falla al describir procedimientos. Las listas vacías de procedimientos no prueban ausencia.
- **Confirmado, catálogo SQL directo L:** nueve procedimientos y seis vistas no cifrados, obtenidos por SELECT tras consultar MCP. La [evidencia original](evidence/remaining-screens-definitions.json) se revalidó desde la conexión Development efectiva autorizada. No se ejecutaron módulos ni exportaron filas comerciales.
- **Preferencia permanente aclarada por el propietario:** usar Development efectivo, incluido User Secrets del proyecto, autorizado con «ok» el 17 de octubre y registrado en AGENTS. El [recopilador](verify_configured_sql_metadata.ps1) resuelve JSON Development y su secreto, sin base/Production ni conexiones arbitrarias. La [comprobación actual](evidence/remaining-effective-development-target.json) confirma servidor real L/base duke, coincidente con MCP, 269 columnas y quince módulos. Se conserva el [fallo histórico literal](evidence/remaining-development-target.json). No se cambió configuración, contraseña, permisos ni bases. Estos catálogos no prueban reglas del formulario ni persistencia.
- **Confirmado, configuración legacy previa:** procesos 12 Orden de Compras, 13 Compras, 14 Devoluciones de Compras, 15 Inventario Inicial, 101 Cuadre de Caja. Evidencia [diccionario](evidence/legacy-configured-processes.json). La asociación del menú con formularios y su ejecución sigue **pendiente**; algunos programas configurados se repiten.
- **Antecedente resuelto de política REA:** inicialmente `open_binary` y `binary_session` fueron rechazados antes de ejecutarse. Tras el cambio de permisos del usuario, ambos responden. La [revalidación actual](evidence/rea-access-recheck-2026-10-17.json) confirma REA6.5.0/skill42 y `duke4.exe` PE x86, SHA-256 `ca2a15859c8673517ad3acc12706ce9f2e61a2df3c95c38dca7cd6ec997a5763`. El inventario sólo presenta el nodo PE raíz, sin formularios extraídos. `binary_overview` devuelve `provider_unavailable`: Ghidra/IDA no configurados; Hopper incompatible con Windows. `observe_native_ui` es exclusivo de macOS. El plugin Windows Computer Use se probó mediante el import oficial `@oai/sky` dos veces y el proceso Node terminó inesperadamente en ambas; no se lanzó el legacy ni se operó autenticación. Se cerró la sesión REA sin guardar ni modificar el ejecutable. No se instaló motor, cambió configuración ni verificó runtime comercial.
- **Configuración de Development:** la [auditoría](evidence/development-configuration-audit.md) registra la precedencia y decisión del propietario. La comprobación corresponde al recopilador; no acredita un proceso API no observado.
- **Pendiente:** fuentes SCX/SCT/PJX, interacción legacy, reglas de cálculo/recepción/cierre, variantes entre instalaciones y comportamiento persistido de nuevas mutaciones. Fuentes solicitadas al usuario.
- **REA adicional, confirmado estático:** [inspección PE portable](evidence/rea-pe-resources-2026-10-17.json), sin motor ni ejecución, enumera cuatro recursos (icono, cadenas, grupo de iconos y manifiesto). No decodifica p-code FoxPro ni demuestra ausencia de formularios en otras regiones. No resuelve las fórmulas pendientes.

## Fuentes de datos verificadas y límites

| Pantalla | Origen y relación verificada | Permiso de consulta |
| --- | --- | --- |
| Orden de Compras | `duke.dbo.invdbfordenes`/`invdbfdetordenes`, relación `numord`; vistas `view_inv_ordenes`, `view_inv_detalle_ordenes` | 12 |
| Compras | `duke.dbo.invdbfcompras`/`invdbfdetcompras`, relación `numfac`; vistas `view_inv_compras`, `view_inv_detalle_compras` | 13 |
| Devoluciones de Compras | `duke.dbo.invdbfdevcompras`/`invdbfdetdevcompras`, relación `numdev`; vistas `view_inv_dev_Compras`, `view_inv_detalle_dev_compras` | 14 |
| Inventario Inicial | **`duke_comun`** `Invdbfinventarioinicial`/`Invdbfdetinventarioinicial`, relación `Numero`; PK detalle Numero/Codpro/Orden | 15 |
| Cuadre de Caja | `duke.dbo.invdbfcuadrecaja`/`invdbfcuadrecaja_detalle`, relación numcua/idcuadre | 101 |

Inventario inicial: el procedimiento vigente usa Duke_comun; las tablas homónimas de Duke tienen otro contrato histórico y no deben mezclarse. Cabecera Numero/Fecha/Hora/Codemp/Procesado/Codalm/Nulo/Sucursal/Refreg; detalle Canpro/Canant/Conpro/Conant/Costo/Orden. Cantidades a cuatro decimales y costo a seis, sin redondear ni reinterpretar las conversiones.

Cuadre: consultar exclusivamente cierres guardados, sus denominaciones, montos declarados, montos de sistema, diferencia guardada y documentos asociados. `pa_inv_cuadre_caja` cruza Duke/Duke2, cambia marcas `faccer`, usa MAX+1 y contiene filtros distintos entre totales, detalle y actualizaciones. No ejecutarlo ni ofrecer un cierre nuevo sobre esta evidencia.

Preferir vistas existentes verificadas cuando no pierdan encabezados ni multipliquen detalles. Si contienen INNER JOIN que excluye documentos o una relación ambigua, usar tablas verificadas con LEFT JOIN y documentar motivo. No inventar claves compuestas: si la clave legacy no identifica un único encabezado, rechazar el detalle con 409 para evitar unir líneas de documentos diferentes.

## Reglas y contrato de consulta

- Solo GET, sin auditoría de escritura, secuencias, cambios de estados ni llamadas a SP comerciales. Reutilizar fábrica SQL y autorización existentes.
- Filtro por texto acotado, fechas inclusivas por día (fin exclusivo en SQL), estado sin cambiar valores guardados; paginación acotada y orden estable. Validar rango de fechas y parámetros antes de abrir conexión.
- Mostrar importes guardados; no recalcular ni corregir totales de órdenes/compras/devoluciones. Conservar moneda, tasa y nulabilidad cuando existan. No agregar montos de monedas diferentes.
- Conservar estado legacy numérico; no llamar «activo» a todo valor distinto de anulado sin evidencia. Nunca excluir anulados silenciosamente.
- Encabezado, detalle y contadores coherentes; no devolver datos de otro permiso o de otra entidad ante un error o una respuesta tardía.
- API con nombres ingleses/Controller, Clean Architecture y DTO/Zod manuales; 400 parámetros inválidos, 401 sin sesión, 403 sin permiso, 404 no existe, 409 identidad ambigua, ProblemDetails sin datos técnicos sensibles.
- Rutas/DTO exactos se incorporarán al contrato de backend antes de implementar frontend. Cada tipo tiene autorización propia; el cliente no decide permisos de API.

## Interfaz y diferencias deliberadas

Pantallas adaptadas a teléfono/tableta/escritorio con lista, filtros, paginación y detalle legible. SlimSelect en estados/opciones buscables. Botones de detalle accesibles por teclado/táctil; conservar filtros al regresar y ante error. Importe, impuesto, descuento y flete etiquetados según campos verificados. Mostrar un aviso breve de alcance de consulta y operaciones de registro pendientes, sin exponer implementación SQL al usuario.

Esta fase ofrece consulta histórica: no incluye creación, recepción, devoluciones nuevas, edición, cancelación ni cierre. No reutilizar CRUD directo de Cxp como sustituto de la lógica comercial. No crear/alterar objetos SQL ni ejecutar scripts de cancelación de Ajustes.

## Aceptación y QA

1. Los ocho accesos del alcance aparecen solo con su permiso de consulta; Prefactura permanece intacta.
2. Las cinco pantallas cargan historial y detalle con datos del API; vacío, carga, errores/reintento y 404/409 son comprensibles.
3. Filtros y paginación no mezclan respuestas atrasadas; el detalle conserva estado, identidad, moneda y precisión relevante.
4. El API aplica 12/13/14/15/101 independientemente y valida límites sin consultar SQL innecesariamente. No hay endpoints de escritura nuevos.
5. Inventario inicial usa Duke_comun; cuadre reproduce valores guardados sin recalcular operaciones abiertas. Identidades duplicadas no mezclan líneas.
6. Pruebas HTTP/UI con mocks/fakes, sin autenticación ni negocio contra BD real. Las verificaciones SQL en vivo son exclusivamente SELECT y no exportan datos personales.
7. Ejecutar `npm run test`, `npm run build`, `npm run lint:web`; QA registra resultados reales y tamaños reales de pantalla, corrige y revalida defectos. Persistencia/comportamiento legacy sin ejecutar se declaran pendientes.

Seguimiento en [plan QA](qa/remaining-screens-plan.md). La finalización de esta fase no satisface por sí sola el objetivo global de migrar registro/cierre del legacy.

## Revalidación y aislamiento de las pruebas SQL

La continuación del 17 de octubre confirmó un defecto en el entorno de prueba: los atributos SQL optativos aceptaban conexiones arbitrarias desde variables de entorno; además dos casos llamados de solo lectura invocaban `CancelAsync` contra una conexión real esperando rechazo anticipado. Una regresión podía alcanzar una operación mutante. Esto incumple la restricción vigente aunque la expectativa del test sea que no escriba.

Corrección técnica: se exige un opt-in separado y se compara la conexión solicitada con Development efectivo autorizado antes de admitir las pruebas SQL. Se omiten siempre los dos casos de cancelación real y se conservan las pruebas con dobles existentes. No cambian funcionalidad comercial, SQL de aplicación ni archivos de Prefactura. Las pruebas ordinarias no se habilitan por el mero hecho de existir variables antiguas. Los errores de validación de configuración usan mensajes fijos sin valores secretos. Ver [auditoría QA](qa/test-isolation-audit.md) y [revalidación](qa/continuation-test-isolation-validation.md).

Aceptación: conexiones distintas o malformadas se rechazan antes de abrir SQL; conexión equivalente a Development solo es elegible con opt-in explícito; ningún caso SQL real puede llamar a guardar/anular; suites ordinarias, build y lint se revalidan con ambas variables antiguas vacías. El acceso fallido Development no se sustituye por otro perfil sin instrucción del propietario.

## Decisión de arquitectura de esta fase

`OperationalDocuments` implementa exclusivamente proyecciones de lectura en Application/Infrastructure. Tres controladores mantienen rutas y permisos explícitos por proceso. React compone esas consultas en `modules/documentHistory` para compartir filtros, estados y presentación adaptada sin duplicar cinco interfaces. No se trasladan cálculos a esa composición ni se acoplan futuros comandos de Compras, Inventario o Caja al lector. Esta separación permite entregar consultas verificables y conservar los módulos transaccionales existentes sin modificar sus reglas.

## Contrato backend definitivo de la fase de consulta

Rutas GET de historial y detalle `/{number}`: `/api/purchasing/orders` (permiso 12), `/api/purchasing/receipts` (13), `/api/purchasing/returns` (14), `/api/inventory/opening-balances` (15), `/api/cash-reconciliations` (101). Cada acción exige Consultar; no hay nuevas acciones mutantes ni impresión independiente.

Filtros: `search` opcional hasta 100 caracteres, `from`/`to` opcionales `YYYY-MM-DD` inclusivos desde 1753-01-01 (tipo datetime legacy), `rawStatus` entero opcional exacto, `page` entre 1 y 1000000, `pageSize` entre 1 y 100 (por defecto 20). Se rechazan rango invertido y fecha final 9999-12-31 para evitar desbordamiento del fin exclusivo. La búsqueda trata comodines como caracteres literales. Parámetros inválidos devuelven 400 antes de abrir conexión.

Listado: `{items,page,pageSize,totalItems,totalPages}`. Cada summary: `{number:string,date:ISO,reference:string|null,partyName:string|null,total:number|null,rawStatus:int,branchId:int|null,warehouseId:int|null,currencyId:int|null}`. No convertir el estado a boolean ni sumar importes entre monedas. Inventario inicial no tiene total monetario guardado y devuelve null. CurrencyId conserva el código de moneda comercial; inicial y cuadre devuelven null, sin presumir RD$.

Detalle: `{header:summary,fields:[{key:string,label:string,value:string|null}],lines:[{position:int,productId:int|null,description:string,unitName:string|null,quantity:number|null,unitPrice:number|null,discount:number|null,tax:number|null,amount:number|null,previousQuantity:number|null,reference:string|null,conversionFactor:number|null,previousConversionFactor:number|null,date:ISO|null,rawStatus:int|null}],readOnlyReason:string}`. Los fields conservan valores guardados como texto invariante (fechas `YYYY-MM-DD HH:mm:ss`), sin redondeo. Keys de importes comerciales: `subtotal`, `discount`, `tax`, `freight`, `currency`, `exchangeRate` cuando existen; también comentario, referencias y `supplierId` comercial / `userId` en los cinco tipos para conservar identidad aunque falte maestro. Una key ausente indica campo no existente para ese tipo; value null conserva SQL NULL.

Inventario inicial: quantity=Canpro, previousQuantity=Canant, unitPrice=Costo, conversionFactor=Conpro, previousConversionFactor=Conant; importe y total null, sin multiplicar cantidad por costo. Cuadre: summary.total=totcua; líneas reference=numfac, description=nomcli, unitName=tipo (etiquetar «Tipo»), amount=totfac, date=fecfac y rawStatus=nulo convertido bit a int; los demás tipos devuelven date/rawStatus de línea null. Fields incluyen denominaciones `count2000` hasta `count1`, `openingCash`, `declaredCash`, `declaredChecks`, `declaredCards`, `deposits`, `declaredOther`, `dollars`, `dollarRate`, `dollarTotal`, `systemCash`, `systemChecks`, `systemCards`, `systemTransfers`, `systemCredits`, `systemOther`, `sales` y `difference`; nunca recalcular.

Errores tipados: `OperationalDocuments.InvalidFilter`/`InvalidNumber` 400; `NotFound` 404; `AmbiguousNumber` 409 cuando el número corresponde a más de un encabezado; `ChangedDuringRead` 409 si desaparece, se duplica o cambia la cabecera durante la consulta. Los errores de autorización y conexión conservan middleware común. No se inventan claves compuestas para desambiguar. La consulta rechaza antes de leer líneas si la cabecera ya es ambigua.

Lecturas con timeout 15 segundos y aislamiento READ COMMITTED existente. Listado y contador se obtienen en una sentencia (incluida página vacía); detalle vuelve a comprobar identidad y campos del encabezado al terminar. No se toman applocks, bloqueos de rango serializables ni se cambia configuración de aislamiento. Límite pendiente: un escritor legacy puede cambiar solamente líneas sin cambiar encabezado entre las lecturas; no se afirma snapshot transaccional ni equivalencia runtime. Se evita imponer bloqueos largos a escritores legacy. Las etiquetas de maestros sin clave visible se agrupan por código y quedan null si hay más de un registro, evitando multiplicar documentos; producto conserva PK verificada. Las vistas INNER JOIN no se reutilizan cuando ocultarían huérfanos o multiplicarían documentos.
