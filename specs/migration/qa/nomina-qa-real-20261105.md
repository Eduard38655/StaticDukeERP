# QA real de Nómina contra la base local — 2026-11-05

Autorización directa del usuario para escribir datos en la instancia local `Server=.` (CLAUDE.md actualizado). Arnés temporal fuera del repo (`scratchpad/qa-nomina`) sobre `Application/Infrastructure` del árbol integrado; las fases de escritura exigen `--confirmar-escritura`. Marca `QA-DUKEERP-20261105`; período de prueba 2030-01-01..2030-01-15 con un único empleado de prueba (la fase aborta si el cálculo incluye a otro empleado). Usuario de sesión simulado: 7.

## Resultados (66/66 verificaciones OK)

| Fase | Procesos | Resultado |
| --- | --- | --- |
| `catalogos` | 501, 502, 503, 504, 505, 529 | 29 OK: crear/modificar/anular un registro QA por catálogo, duplicados y cambio de función del tipo 3 rechazados; tabla ISR llenada con 2 tramos y restaurada (vacía) |
| `empleado` | 500 | 9 OK: alta del empleado QA (quincenal, 18,000), modificación a 20,000 y fijo INCENTIVO (tipo 9) de 100 |
| `prestamo` | 526 | 4 OK: préstamo M000000007 de 1,000 (cuota 250) vía `pa_nom_prestamos_empleados`, modificado a 1,200 |
| `registro` | 527 | 4 OK: horas extras 2×125 → 3×125 vía `pa_nom_registros` |
| `nomina` | 525 | 15 OK: sueldo 10,000 (20,000/2), AFP 287 (2.87 %), SFS 304 (3.04 %), fijo 100, horas extras 375, préstamo 250, ISR digitado 50 → **neto 9,584.00**; guardar (INSERTAR) y modificar ISR a 60 (MODIFICAR) vía `pa_nom_nomina` → total 9,574.00 |
| `cierre` | 528 | 5 OK: cierre con asiento sin cuentas rechazado sin escribir; cierre sin asiento vía `pa_nom_nomina_cierre` devuelve `Nomina.CierreParcial` por el defecto heredado de `nomdbfcobros.numpre` (esperado): la nómina queda cerrada (`estnom=1`), `balpre` rebajado a 950 y una fila en `nomdbfdetcobros` sin su `nomdbfcobros`. No se puede volver a cerrar ni modificar |

## Hallazgo nuevo (defecto heredado, no corregido en SQL)

`pa_nom_nomina_actualiza_balance_prestamos` pone `balemp = 0` a todos los empleados y luego resta el balance de sus préstamos, por lo que **invierte el signo** del balance de cualquier empleado con préstamo: el empleado 44 pasó de 10,000.00 a −10,000.00. El efecto alcanza a empleados ajenos a la nómina cerrada. Riesgo alto para producción: cualquier cierre de nómina reescribe `balemp` de toda la plantilla. Recomendación: no exponer el cierre en producción hasta que el propietario decida (corregir el SP fuera de este proyecto o aceptar el comportamiento).

## Limpieza

Transacción con verificación de filas: nómina 2 y sus detalles, préstamo M000000007 y su cobro, registro 4, fijo y empleado QA (56), los cinco registros de catálogo QA eliminados; secuencia 50 restaurada a 6; `balemp` del empleado 44 restaurado a 10,000.00. La fase `inventario-restos` posterior confirma: sin filas QA y ningún `balemp` distinto de la línea base. **Estado final: sin restos de QA.**
