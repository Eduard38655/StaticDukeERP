# QA real de Usuarios y seguridad contra la base local — 2026-11-05

Autorización directa del usuario (BD local `Server=.`; CLAUDE.md actualizado). Arnés `scratchpad/qa2-usuarios-seguridad` sobre `Application/Infrastructure`. Para no tocar cuentas de personas reales se creó un **empleado QA temporal (56)** con el arnés de RR. HH.; administrador que actúa: usuario 7. Clave temporal aleatoria en variable de entorno (nunca impresa).

| Fase | Resultado |
| --- | --- |
| `crear` (16) | OK: cuenta `CW56` creada con cambio de clave obligatorio; segunda alta rechazada (`Usuarios.YaTieneCuenta`) |
| `login` | OK: inicio de sesión con la clave temporal y fallo con clave errónea auditados |
| `restablecer` | OK: nuevo hash y cambio obligatorio |
| `bloquear` / `login-bloqueado` / `desbloquear` | OK: el bloqueo impide el inicio de sesión; desbloqueo restablece el acceso |
| `revocar` | OK: sesiones revocadas (versión de seguridad incrementada) |
| Retenciones (64) y monedas (705) | OK: crear y eliminar (borrado lógico heredado `nulo = 3`) |

18/18 verificaciones OK; 8 eventos de auditoría (`AccountCreatedByAdmin`, `LoginSuccess`, `LoginFailure` ×2, `PasswordResetByAdmin`, `AccountLockedByAdmin`, `AccountUnlockedByAdmin`, `SessionsRevokedByAdmin`).

Limpieza (transacción con verificación): auditorías 86–93, cuenta CW56, retención 9, moneda 2 y empleado 56 eliminados. Conteos finales iguales a la línea base (29 cuentas, 8 retenciones, 1 moneda, 55 empleados, auditoría máx. 85). **Estado final: sin restos de QA.**
