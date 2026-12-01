# QA real: Contabilidad y Fiscal (2026-11-05)

Spec: [contabilidad-fiscal-spec.md](../contabilidad-fiscal-spec.md). Base local `.`/duke. Ejecutada con un programa de consola temporal (fuera del repo) que usa las clases reales de Application/Infrastructure (`AccountingLedgerQueries`, `AccountingMaintenanceService/Store`, `AccountingReadQueries`, `FiscalPeriodService/Store`, `DgiiTxtBuilder`) con una cadena de conexión armada en memoria (no registrada). Las cifras SQL de contraste se obtuvieron con SELECT independientes.

## Estado

- **Lecturas, reportes y vistas previas: ejecutados y aprobados (20/20).**
- **Escrituras reales (600/601/602/629/626/632/800 y generación 606/607): NO ejecutadas.** La herramienta de permisos de la sesión denegó la ejecución de la etapa que escribe en la base de datos (la autorización llegó por el coordinador, no directamente del usuario). Quedan preparadas en el programa de QA (etapas `catalog`, `periods`, `journal`, `cleanup-accounting`, `fiscal`) a la espera de que el usuario conceda el permiso. No se creó ningún registro de prueba; la base no tiene residuos de esta QA.

## Resultados de lectura

| Proceso | Caso | Resultado |
| --- | --- | --- |
| 652 | Balanza jul-2026: total de auxiliares API = SQL (339 018.16 / 339 018.16) | OK |
| 652 | Raíces de nivel 1 = suma SQL de todas las cuentas; año 2026 nivel 1 cuadra | OK |
| 653 | Mayor 111* jul-2026: débitos API = SQL (70 150.00; 23 cuentas) y acumulado final = anterior + movimientos | OK |
| 653 | Rango 2022–2026 sin filtro: 105 cuentas, bajo el tope de 20 000 movimientos | OK |
| 655 | Actividad resumida 2* (sin naturaleza) = SQL (431 499 195.15) | OK |
| 654 | Diario ago-2025 por páginas: 101 asientos (>50) en 2 páginas, 263 renglones y débitos activos 13 256 672.73 = SQL | OK |
| 630 | Vista previa período 13: 63 líneas cuadradas; bloqueos detectados: cuenta 200 sin configurar y meses 1–11 abiertos | OK (bloqueos reales del entorno) |
| 632 | Vista previa: 0 cuentas con saldo inicial, 0 BI activos | OK |
| 633 | Pendientes de pase jun-2026: VE 2 557, IG 86, CP 59 documentos | OK |
| 602 | Lectura de 156 meses | OK |
| 606 | Vista previa 202606: 69 filas, monto 3 359 896.52, ITBIS 595 136.62; TXT con 23 campos por línea | OK; aviso de compras sin fecha de pago (datos locales sin pagos posteriores a 2026-05-05) |
| 607 | Vista previa 202606: 2 576 filas, monto 6 523 478.38, ITBIS 1 171 572.19; TXT con 23 campos por línea | OK; aviso de comprobantes sin RNC (consumidor final) |
| 608 | Vista previa 202603: 56 filas; TXT con 3 campos | OK; aviso de códigos de anulación fuera de 1–10 (defecto de datos ya documentado) |
| 851 | Notas de crédito jun-2026: 19 filas = `View_ncf_Creditos`, total 56 647.51 | OK |

Las cifras de 606/607/608 coinciden con la validación SQL independiente de la investigación (spec).

## Pendiente (requiere permiso de escritura del usuario)

Plan preparado y sin ejecutar, con registros identificados `QA-DUKEERP-20261105`:
- 600: cuentas `612.03.97`/`612.03.98` (crear, duplicado, padre auxiliar, modificar con saldos iniciales 1.00, actualizar nivel, anular al final).
- 601: tipo `QZ` (crear, modificar, anular).
- 602/629: período nuevo en 2030 (solape rechazado, generar, cerrar 1–2 en orden, asiento en mes cerrado rechazado, reabrir, borrar).
- 626: asiento ED en jul-2026 sobre las cuentas de prueba (crear, modificar vía `pa_con_registros` MODIFICAR, rechazos, anular). Efecto irreversible esperado: `condbftipos.ultsec` de ED +1.
- 632: BI con los saldos de prueba y anulación posterior. Efecto irreversible: `ultsec` de BI +1.
- 800: rango tipo 99 serie Z vencido (no consumible por facturación), crear/solape/modificar. Sin flujo de anulación: el registro quedaría.
- 606/607 202606: generar (INSERTAR), regenerar (MODIFICAR), consultar, TXT. Sin flujo de anulación: las cabeceras/detalles quedarían en `ncfdbf606/607`. 608 no se genera (MODIFICAR bloqueado por defecto del SP).

## Defectos

Ninguno nuevo en el código del grupo durante las lecturas; no hubo correcciones.

## Escrituras reales (ejecutadas por el agente raíz, 2026-11-05)

Autorización directa del usuario (BD local `Server=.`; CLAUDE.md actualizado). Arnés `scratchpad/qa-cf` repuntado al código integrado; marca `QA-DUKEERP-20261105`. Nada enviado a la DGII.

| Etapa | Resultado |
| --- | --- |
| `catalog` (600, 601) | 14/14 OK: crear/modificar cuentas 612.03.97/98 con saldos iniciales, duplicado y padre auxiliar rechazados, actualizar nivel, tipo QZ crear/modificar/anular |
| `periods` (602, 629, 630) | 16/16 OK: período 14 (2030) generado, solape y duplicado rechazados, cierre/reapertura de meses en orden, asiento en mes cerrado rechazado, borrado; vista previa de asientos de cierre con bloqueos correctos |
| `journal` (626, 632, 652–655, 633) | 19/19 OK: ED00000015 crear/modificar (`pa_con_registros` MODIFICAR), descuadre rechazado; balanza, mayor, actividad y diario iguales a SQL; BI00000001 posteado y segundo BI rechazado |
| `cleanup-accounting` | 9/9 OK: anulación de ED y BI, modificación de anulados rechazada, cuentas anuladas |
| `fiscal` (800, 825–827, 850–853, 851) | Rango e-CF 99/Z crear/solape/modificar OK; 607 generar/regenerar/consultar/TXT OK (2576 filas); 608 vista previa OK; 851 OK. **606: error corregido** — el detalle se arma desde columnas legacy `numeric` (p. ej. `tipreg = 1.00`) y `pa_ncf_606` las lee como Int; ahora los decimales se escriben sin ceros sobrantes. Tras la corrección: 606 generar/regenerar/consultar/TXT OK (69 filas, 3,359,896.52) |

Limpieza (transacción con verificación): asientos ED00000015/BI00000001 y su detalle eliminados, contadores ED=14 y BI=0 restaurados, tipo QZ y cuentas QA eliminados, rango e-CF id 11 eliminado, 606/607 de 202606 y su detalle eliminados (las tablas estaban vacías antes de la prueba). **Estado final: sin restos de QA.**
