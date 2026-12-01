# QA real de Transferencias entre almacenes — 2026-11-05

Autorización directa del usuario (BD local `Server=.`; CLAUDE.md actualizado). Arnés `scratchpad/qa3-transferencias`; producto 27 (775 unidades en almacén 1), marca `QA-DUKEERP-20261105`.

- `crear --producto 27`: `pa_Inv_transferencias` → A000000001 (almacén 1 → 2, 1 unidad, 279.35); relectura OK; kárdex «Trasferencia» −1 en almacén 1 (acumulado 774). **Defecto heredado confirmado:** no hay entrada en el almacén destino (el SP solo registra la salida y no existe procedimiento de recepción).
- `anular`: `pa_Inv_transferencias_cancelacion` OK; kárdex «CANC. TRANSF.» +1 (acumulado 775); auditoría de cancelación registrada.
- Limpieza (transacción con verificación): transferencia y detalle, 2 filas de kárdex, auditoría 71 eliminadas; secuencia 70 restaurada a 0. `inventario-restos` posterior: 0 diferencias contra la línea base. **Estado final: sin restos de QA.**
