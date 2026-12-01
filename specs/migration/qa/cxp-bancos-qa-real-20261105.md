# QA real de CxP y Bancos contra la base local — 2026-11-05

Autorización directa del usuario para escribir datos en la instancia local `Server=.` (CLAUDE.md actualizado). Arnés temporal fuera del repo (`scratchpad/qa-cxpban`) sobre `Application/Infrastructure` del árbol integrado; las fases de escritura exigen `--confirmar QA-DUKEERP-20261105`. Suplidor 4 (sin saldo previo), cuenta bancaria 1, usuario 15.

## Resultados

| Fase | Procesos | Resultado |
| --- | --- | --- |
| `registro` | 68 | **Error corregido.** `pa_cxp_registros_facturas` valida `(Numreg = '') OR (Numreg IS NULL) AND (Proceso = 'MODIFICAR')` sin paréntesis, por lo que rechazaba todo INSERTAR con `Numreg` vacío ("El número de registro a modificar no es válido"). La API envía ahora `0` como valor provisional en INSERTAR (el SP lo sobrescribe con la secuencia 40). Tras la corrección: R1 H000001080 (118.00, asiento FT00000162) y R2 H000001081 (59.00 → 70.80) OK. Cancelar falla por el defecto heredado D1 ("El periodo contable no existe") |
| `pago` | 69, 80 | OK: pago I000002202 de 50.00 con cheque 1001505 (banco 3832, asiento CK00002694), detalle, anulación del pago y del cheque |
| `nota` | 70 | OK: ND J000000072 de 10.00 sobre R1 y anulación |
| `egreso` | 71 | OK: L000000005 crear 25.00 → modificar 30.00 → anular |
| `banco` | 425 | OK: cargo 3831 de 1.00 → 1.50 → anular (`pa_ban_registros`) |
| `solicitud` / `cheque` | 426, 427 | OK: solicitudes M000000002 (CxP) y M000000003 (egreso), cheque 1001506 desde la solicitud con conceptos, anulaciones |
| `conciliacion` | 428 | Solo vista previa (3,428 movimientos reales pendientes; no se puede acotar a datos QA). Vista previa OK |
| `cajachica` | 72 | OK: gasto C000000001 de 3.00 y anulación (`pa_caj_gastos_menores`) |
| `reportes` | 119, 73–76, 82, 429, 451, 452 | 18/18 OK. **Error corregido por el agente de CxP** (`edb9cee`, integrado): el estado de cuenta de suplidor (74) usaba un CTE en dos sentencias ("Invalid object name 'mov'"); ahora usa tabla temporal. Con el suplidor 30: 8 movimientos, débito 199,202.17, crédito 201,714.09 |

## Limpieza

Transacción con verificación de filas: registros, pago y su detalle, nota y su detalle, egreso, movimientos bancarios 3831–3833 y sus conceptos, solicitudes, gasto de caja chica, asientos FT00000162/CK00002694 y auditorías QA eliminados; secuencias 40/41/42/44/60/120, contadores FT/CK, `balsup` del suplidor 4 (0.00) y `ultche` de la cuenta 1 (1001504) restaurados. La fase `inventario-restos` posterior confirma 0 filas por encima de la línea base. **Estado final: sin restos de QA.**

Se conservan (anulados) los documentos de la QA de CxC del mismo día (banco 3830 y auditorías 58–63), como cualquier anulación normal.
