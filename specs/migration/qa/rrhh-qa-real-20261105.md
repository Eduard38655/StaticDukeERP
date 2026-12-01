# QA real de Recursos humanos contra la base local — 2026-11-05

Autorización directa del usuario (BD local `Server=.`; CLAUDE.md actualizado). Arnés `scratchpad/qa2-rrhh`; empleado QA temporal 56 (ingreso 2020-01-01, sueldo 23,830); foto previa de `balemp`/`fecsal`/`motsal` de los 55 empleados.

| Fase | Resultado |
| --- | --- |
| `lectura` / `lectura-sp` | OK (incluye `pa_nom_empleados_balance`, solo lectura) |
| `empleado` | OK: alta del empleado QA; derecho a vacaciones 18 días × 1,000.00 = 18,000.00 |
| `tablas` | 9/9 OK: solicitud/aprobación/registro de vacaciones, licencia, permiso, ausencia, capacitación y cambio de sueldo devuelven `Rrhh.TablaInexistente` **sin ejecutar el SP** (sus tablas destino no existen en duke/duke2/duke_comun); el sueldo no cambia |
| `cobro` | 5/5 OK: préstamo QA creado; cobro mayor que el balance rechazado sin llamar al SP; cobro de 100 → `Rrhh.CobroDefectoHeredado` (defecto `numpre`), el SP revierte: sin filas en `nomdbfcobros/nomdbfdetcobros`, `balpre`/`balemp` sin cambios |
| `salida` | 4/4 OK: salida anterior al ingreso rechazada; registro de `fecsal/motsal` con `nulo = 1`; aparece en el listado del período |

Nota de ejecución: la primera corrida de `cobro` se hizo después de `salida` y se rechazó correctamente ("El empleado está inactivo"); se reactivó al empleado QA y se repitió.

Ningún empleado real cambió (comparación contra la foto previa). Limpieza: préstamo M000000007 y empleado 56 eliminados, secuencia 50 restaurada a 6. **Estado final: sin restos de QA.**
