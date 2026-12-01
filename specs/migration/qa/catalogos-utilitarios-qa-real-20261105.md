# QA real — Catálogos, permisos y utilitarios (2026-11-05)

Estado: **ejecución contra la base bloqueada por el entorno; correcciones previas aplicadas**. No se escribió ningún dato.

## Qué se hizo

1. Antes de escribir se inspeccionaron (solo SELECT) los datos que la QA iba a tocar en `.`/duke y duke_comun, para poder restaurarlos exactamente. Esto reveló dos problemas en el código del grupo, que se corrigieron y cubrieron con pruebas:
   - **Permisos (16):** cada usuario tiene 167 filas en `nomdbfpermisos` para 166 programas. El código 429 está duplicado, con desreg "BALANCE INICIAL" y "MOVIMIENTOS BANCARIOS". Además, la mayoría de los usuarios tiene menos filas en `nomdbfpermisos2` que el catálogo (15–52 de 53). La versión anterior reenviaba la matriz normalizada a `pa_gen_permisos_usuarios`. Eso eliminaba el duplicado, reemplazaba `desreg` y agregaba filas en cero, así que no se podía volver al estado exacto. **Corrección:** se reenvían las filas actuales tal cual (descripción, `Percod` y duplicados) y solo cambian las banderas de los programas editados. Solo se agregan filas para programas o permisos adicionales que el usuario edita y que no tenía.
   - **Empresa (700):** `Nombre_comercial` y `website` contienen cadena vacía, no NULL. Las opcionales vacías se convertían en NULL. **Corrección:** se conserva el valor recibido (NULL o vacío).
2. Se preparó un harness de consola **fuera del repositorio**, en el directorio temporal. Usa `SqlConnectionFactory` con una cadena armada en memoria; como `SQLCMDUSER` no está definido, usa autenticación integrada. Recorre Application, Infrastructure y el controlador real de vehículos:
   - catálogos 5, 18, 40–44, 65 y sucursales: crear, consultar, rechazar duplicado, modificar, anular, rechazar segunda anulación y filtrar anulados;
   - referencias inválidas, bloqueo de `funtip` con movimientos y tipo 1 protegido;
   - 6: crear, rechazar duplicado y ciclo, modificar y quitar;
   - 16: cambio y restauración exacta comparando las filas antes y después; rechazo del autobloqueo;
   - 17: opción 45, cambio y restauración;
   - 705: opciones 9 y 10, con restauración;
   - 707: rechazo del período solapado; modificación del período vigente y restauración;
   - 704: vista previa, cambio masivo e individual sobre el producto 3, con restauración exacta;
   - 700: modificación y restauración exacta;
   - 121–123: alta, consulta, modificación, rechazo de otro departamento y borrado con años 2098–2099.

   Los registros de catálogo se identifican con `QA-DUKEERP-20261105`.
3. **Al ejecutar el harness, el entorno (clasificador de permisos de Claude Code) denegó la acción por modificar un recurso compartido (la base local).** Conforme a las instrucciones, no se buscó otra vía para escribir. **No se ejecutó ninguna escritura.**

## Resultados automatizados después de las correcciones

- `dotnet test` (proyecto de integración): 497 aprobadas y 10 omitidas. Incluye `CatalogosTests`, actualizada para comprobar que se conservan duplicados, descripción y `Percod`.

## Pendiente

Ejecutar el harness con escritura autorizada en este entorno. Hay que añadir una regla de permiso o que el coordinador lo ejecute desde `scratchpad/qa`, con `dotnet run -- <sección>` para las secciones catalogos, componentes, permisos, configuracion, itbis, precios, empresa y vehiculos. Cada sección restaura lo que modifica. Lo único que quedaría en la base son los nueve registros de catálogo `QA-DUKEERP-20261105 …` anulados (nulo = 1), porque esas tablas no tienen borrado.

Límite conocido: 707 no tiene anulación ni borrado (la tabla no tiene `nulo`). Por eso la QA real no inserta un período nuevo; valida el rechazo por solape y la modificación con restauración del período vigente.

## Escrituras reales (ejecutadas por el agente raíz, 2026-11-05)

Autorización directa del usuario (BD local `Server=.`; CLAUDE.md actualizado). Se ejecutó el arnés descrito arriba sin cambios de lógica, salvo un ajuste del propio arnés en 704: buscaba el producto 3 por texto con página de 5 y no lo encontraba; ahora filtra por código.

| Sección | Resultado |
| --- | --- |
| Catálogos 5, 40–44, 65, 18, sucursales (700) | Crear, persistir, consultar, duplicado rechazado, modificar, anular, doble anulación rechazada y filtro de anulados: todo OK. Referencias inexistentes, bloqueo por movimientos (tipo de ajuste 2) y tipo 1 protegido: OK |
| 6 Componentes | 7/7 OK; estado original restaurado |
| 16 Permisos (usuario 7, `pa_gen_permisos_usuarios`) | 8/8 OK; restauración exacta de `nomdbfpermisos` y `nomdbfpermisos2`; autobloqueo rechazado |
| 17 Configuración y 705 Fecha y tasa | 6/6 OK; opciones 9, 10 y 45 restauradas exactamente |
| 707 ITBIS | 4/4 OK; período solapado rechazado; restauración exacta |
| 704 Cambio de precio (producto 3) | 6/6 OK (260.00 → 286.00 con +10 %); restauración exacta |
| 700 Empresa | 4/4 OK; restauración exacta |
| 121–123 Vehículos (controlador real) | 16/16 OK; estado original restaurado |

Limpieza: los 9 registros de catálogo de prueba (anulados, `QA-DUKEERP-20261105`) se eliminaron con DELETE acotado en una transacción que verificó exactamente 9 filas. **Estado final: sin restos de QA.**

Observación menor: la respuesta de alta de 121–123 devuelve `DesMod/DesPro/DesDep` vacíos (no relee las descripciones); la lista posterior sí las trae.
