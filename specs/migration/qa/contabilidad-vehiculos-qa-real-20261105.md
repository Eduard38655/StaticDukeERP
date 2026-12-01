# QA real del Pase a contabilidad (633) — 2026-11-05

Autorización directa del usuario (BD local `Server=.`). Arnés `scratchpad/qa2-contabilidad-vehiculos`. Lecturas (`reglas`, `vista-previa`, `bloqueos`, `estados`, `vehiculos`) ejecutadas por el agente sin fallos.

Escritura: `postear --clase IG --fecha 2026-07-25` → vista previa desactualizada rechazada (`Accounting.PostingChanged`) sin escribir; asiento **IG00000774** «PASE DE COBROS DEL DIA:25/07/2026», 22,077.50, 2 renglones, 4/4 documentos enlazados (`codtra`), `ultsec` +1; segundo pase del mismo día bloqueado. `revertir` desenlazó los 4 documentos (respetando NULL/vacío original), eliminó el asiento y restauró `ultsec` a 773. `inventario-restos`: VE/CP/IG/DV sin diferencias contra la línea base. **Estado final: sin restos de QA.**
