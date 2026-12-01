# QA de cancelaciones mediante procedimientos existentes

Actualización 2026-10-18: este documento conserva el plan inicial. Las dos cancelaciones ya se implementaron y se ejecutaron pruebas con dobles y navegador sintético; consultar [resultados actuales](cancellation-workflows-validation.md). Las limitaciones iniciales de navegador de los workers no impidieron la revisión posterior del coordinador. No se ejecutaron cancelaciones ni autenticaciones contra una base real.

Fecha: 2026-10-17. Estado: aceptación de implementación y casos con dobles; aún no ejecutados para los nuevos comandos. Instrucciones vigentes y especificación de consultas leídas. La continuación exige flujos operativos usando los SP existentes, conservando la prohibición absoluta de ejecutar escrituras, cancelaciones o autenticación de negocio contra bases reales durante investigación/QA. Este documento no autoriza modificar ningún objeto SQL.

Alcance coordinado: raíz implementa cancelación de cuadre; backend investiga/implementa cancelación de órdenes según su handoff. Inventario inicial y nuevo cierre se documentan al final como investigación necesaria. Prefactura queda intacta. Browser MCP/CUA tienen bloqueos comprobados; no se repetirán intentos idénticos ni se declarará retest visual de esta continuación sin ejecución real.

## Evidencia de código y contexto

- `OperationalContextAccessor` obtiene `Usuario` del claim, pero `Sucursal` y `Terminal` proceden de cabeceras del cliente. Devuelve `Validado:false`. La SPA envía sucursal `1`; eso no convierte el valor en un contexto confiable del servidor.
- `AuthenticationAccount`/`SessionResponse` no contienen actualmente sucursal ni almacén. No inferir una asignación de sucursal del usuario a partir de esos contratos.
- `AuthenticatedActorFilter` sólo sustituye propiedades `int` de primer nivel llamadas `Codusu` o `CodigoUsuario`. No protege `Codemp`, `UserId`, `Sucursal`, parámetros internos de SP ni XML arbitrario. El actor debe resolverse explícitamente desde claims al construir el comando interno/XML.
- `RequireAccessAttribute` exige `Consult=true` además de la capacidad solicitada. `AccessMiddleware` rechaza sesión inválida, cambio de clave pendiente y falta de permiso antes de ejecutar el controlador; valida antiforgery en métodos mutantes.
- Convenciones existentes: Ajustes valida contexto/catálogos, usa transacción serializable, bloqueos de cabecera/secuencia/stock y verifica persistencia antes de confirmar. Su `finally` contempla que un rollback interno legacy invalide la transacción externa. `SqlApplicationLock` ofrece locks por transacción y sesión; el de sesión requiere liberación explícita en `finally`. Un applock web no coordina por sí solo clientes legacy que no lo adquieren.

## Cancelación de cuadre: comportamiento confirmado

Fuente estática: `pa_inv_cuadre_caja_cancelacion` en [definiciones](../evidence/remaining-screens-definitions.json), cuyo destino corresponde al Development efectivo verificado por el coordinador. No se ejecutó el procedimiento.

Parámetros: `@Numero_cuadre int`, `@Fecha_cancelacion date`, `@Codigo_usuario int`, `@Nota_cancelacion varchar(100)`. El SP marca la cabecera `nulo=1`, fecha/motivo/actor; después restablece `faccer=0` en ventas e ingresos de **Duke y Duke2** para todos los registros con `faccer=@Numero_cuadre`. No filtra por sucursal ni detalle, no comprueba `nulo=0` antes de modificar y no impide repetir la cancelación. Devuelve número positivo al confirmar, `-1` en validación y `0` con información de error en su CATCH.

Contrato coordinado propuesto: `POST /api/cash-reconciliations/{number}/cancel`, permiso `101/Cancelar`, fecha, motivo y `expectedVersion`; el controlador resuelve actor desde claims. La ruta/forma de GET que proporciona la versión a la UI debe publicarse antes del frontend: el DTO histórico de consulta no contiene actualmente la huella de cancelación.

### Riesgos que debe resolver el contrato

1. **Liberación cruzada:** el footprint incluye las cuatro tablas afectadas, con identidad de base/tabla y clave física o compuesta verificada. No colapsar por `numfac`, que puede repetirse. Antes del SP deben detectarse asociaciones ambiguas y marcadores de otra sucursal/NULL; su tratamiento debe quedar aprobado explícitamente. Recomendación QA: conflicto sin ejecutar ante referencias fuera del ámbito del cuadre.
2. **Versión insuficiente:** un hash sólo de cabecera no detecta cambios en `faccer`. La versión debe incluir cabecera relevante y footprint completo. Cambios entre GET y POST dan conflicto; un hash no reemplaza bloqueos al confirmar.
3. **Carrera con legacy:** revalidar estado/huella bajo bloqueos que cubran cabecera, registros afectados y posibles nuevos marcadores antes del SP y hasta completar la verificación. Orden de locks documentado. Un fake comprueba llamadas/serialización del servicio, pero no demuestra interoperabilidad SQL real.
4. **Resultado desconocido:** ante desconexión después de confirmar puede existir una cancelación válida sin respuesta al cliente. No reintentar ciegamente; consultar estado. Idempotencia en memoria no es duradera ni garantiza múltiples instancias. La respuesta a repetición debe publicarse, manteniendo el invariante de no ejecutar otra cancelación.
5. **Estado y alcance:** rechazar cabecera anulada, inexistente, duplicada, sucursal NULL y cambios concurrentes según contrato. No inventar asignación de sucursal a partir de una cabecera HTTP.

## Matriz de pruebas con memoria/fakes

Cada prueba usa `IAuthenticationRepository` y boundary SQL en memoria; ninguna cadena de conexión real. La fábrica fake debe fallar ante consultas/procedimientos no previstos. No habilitar las pruebas SQL opt-in para estos casos.

| Caso | Reproducción sintética | Esperado |
| --- | --- | --- |
| CW-01 | POST anónimo. | 401; cero llamadas al servicio/SP. |
| CW-02 | Consultar sin Cancelar, Cancelar sin Consultar y permiso de otro proceso. | 403 antes del SP; respetar lógica actual de capacidades. |
| CW-03 | Sesión con cambio de clave pendiente o revocada. | Rechazo del middleware; cero ejecución comercial. |
| CW-04 | Permiso correcto, antiforgery ausente/inválido. | 400; cero llamadas al comando. |
| CW-05 | Payload/cabecera intenta sustituir actor; claim de actor distinto. | El parámetro `Codigo_usuario` procede exclusivamente del claim. No confiar en el filtro de propiedades ni en el cuerpo. |
| CW-06 | Número, fecha, motivo o versión inválidos. | 400/validación según contrato antes del SP. Precisión/longitud efectivas; ningún valor sensible en error. |
| CW-07 | Cabecera inexistente, duplicada o sucursal NULL. | 404/409 según contrato; no escoger primer registro ni ejecutar SP. |
| CW-08 | Cabecera ya anulada; repetir solicitud tras éxito. | No volver a ejecutar SP. Respuesta de repetición definida por contrato; no reescribir actor/motivo de una cancelación anterior. |
| CW-09 | Versión de cabecera antigua, aunque footprint no cambie. | 409 y cero SP. |
| CW-10 | Mismo encabezado, pero cambia una fila `faccer`, estado, sucursal o identidad en cualquiera de las cuatro tablas. | 409 y cero SP; la versión cubre todas las fuentes. |
| CW-11 | `numfac` repetido en distintas bases/tablas/filas. | Footprint conserva identidades independientes y no mezcla/elimina asociaciones. |
| CW-12 | Marcador de otra sucursal, sucursal NULL o asociación de identidad no verificable. | Tratamiento aprobado por especificación; recomendación fail-closed sin SP. No atribuir propiedad a un número coincidente. |
| CW-13 | Dos POST simultáneos con la misma versión. | Una sola ejecución del SP; el segundo detecta cancelado/cambio al adquirir el bloqueo. |
| CW-14 | Repetición con mismo identificador y payload distinto, si existe clave de idempotencia. | Conflicto; nunca reutilizar un éxito de otro comando/actor/documento. No añadir una garantía no soportada por el contrato. |
| CW-15 | Cancelación válida con referencias en Duke y Duke2. | SP específico, parámetros exactos, actor confiable; verificar cabecera cancelada y marcas restablecidas conforme al footprint antes de confirmar. |
| CW-16 | SP retorna `-1`, `0`, número distinto, resultado vacío o error tras un resultset aparentemente correcto. | No declarar éxito; consumir resultados relevantes y mapear error estable/sanitizado. |
| CW-17 | SP hace rollback interno y el proveedor produce SQL 266/transacción invalidada. | No intentar commit ni ocultar fallo; rollback/liberación segura según estado del boundary. |
| CW-18 | Resultado numérico correcto pero cabecera o marcas no coinciden en la verificación posterior. | Fallo y rollback de la transacción externa cuando siga activa; no éxito parcial. La comprobación es exclusivamente fake. |
| CW-19 | Timeout, cancelación del request o excepción al leer/verificar. | Liberar locks/sesión en `finally`; no intentar registrar auditoría real ni compensar mediante SQL ad hoc. |
| CW-20 | Error SQL con datos técnicos en mensaje. | ProblemDetails mantiene código/mensaje público estable; no expone conexión, contraseña, SQL interno ni datos ajenos. |
| CW-21 | UI recibe conflicto o error después de confirmar el diálogo. | Conservar fecha/motivo; evitar doble envío; permitir recargar estado y explicar conflicto/resultado desconocido. |
| CW-22 | Éxito sintético. | Actualizar documento/historial desde respuesta/consulta guardada; mostrar fecha/motivo/estado sin alterar otro documento. |

Los casos de órdenes deben reutilizar las mismas comprobaciones de sesión, permiso, actor, identidad, versión, repetición y fallo del procedimiento, ajustados al contrato backend y sus efectos verificados. No asumir que cancelar una compra libera correctamente una orden: el backend ya identificó predicados distintos entre búsqueda y actualización del SP correspondiente.

## Inventario inicial: alcance implementable sin fórmulas inventadas

`pa_Inv_inventario_inicial` salva cabecera/detalles en Duke_comun mediante `INSERTAR` o `MODIFICAR`; no registra por sí mismo movimientos de inventario ni un cierre. Genera número con MAX+1. Lee Canpro/Canant/Conpro/Conant como numeric(18,4), Costo como numeric(18,6) y Refreg como nvarchar(50); copia esos valores, no calcula conversiones ni costo.

Es implementable un flujo de captura/edición usando ese SP **cuando se documenten las fuentes verificadas de cantidades/factores anteriores y actuales y el alcance de sucursal/almacén**. No confundir «guardado» con inventario procesado. MODIFICAR borra detalle y resetea `Procesado` y `Codtra` sin validar estado, por lo que el API debe impedir modificar documentos cancelados/procesados o con efecto contable, salvo flujo distinto explícitamente investigado. El SP usa `''` en Procesado; la representación efectiva vacía/sentinel debe formar parte del contrato de estados.

Casos mínimos: actor `Codemp` desde claims; catálogo de almacén único/activo y unidades verificadas; sucursal no confiada a headers; precisión 4/6 y referencia 50; XML por posición; número concurrente; edición cancela/procesado/contabilidad rechazada antes del SP; no fabricar total monetario; fallo/reintento conserva borrador; SP correcto y cabecera/detalle verificados con fake. Cierre/procesamiento exige identificar su objeto/proceso específico antes de implementarlo.

## Nuevo cuadre: alcance y límites de las fórmulas

`pa_inv_cuadre_caja` calcula totales de sistema desde Duke/Duke2 y diferencia `Totcua-Totven`, pero copia del XML el total declarado y componentes/denominaciones. Turno no filtra documentos e IdCaja se guarda fijo en 1. Sus predicados de totales, detalle y marcas difieren: totales excluyen anulados y ventas a crédito; detalle no excluye anulados y un origen de ingresos no filtra codcli; actualizaciones pueden marcar más registros que los sumados.

No derivar de nombres una fórmula de efectivo declarado, conversión USD o total global que el SP no contiene. Antes de habilitar nuevo cierre deben estar aprobados esos cálculos o su captura declarada explícita, junto al conjunto de registros realmente afectado. La investigación del formulario sigue pendiente según coordinación; cancelar un cuadre guardado es un contrato distinto y más acotado.

## Validación pendiente

Publicar contrato final → implementar → ejecutar esta matriz con dobles y los tests existentes → corregir/revalidar → test/build/lint consolidados por coordinación. Ningún caso marcado aquí está aprobado por mera lectura. El último pase global previo y sus límites constan en los informes anteriores; no se presenta como validación de nuevos comandos aún no ejecutados.
