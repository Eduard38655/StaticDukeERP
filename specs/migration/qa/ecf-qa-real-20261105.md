# QA real: facturación electrónica e-CF (2026-11-05)

Spec: [ecf-spec.md](../ecf-spec.md). Base local `.`/duke, solo SELECT. Arnés temporal fuera del repo (`scratchpad/qa2-ecf`, consola .NET 10 que usa `EcfDocumentStore`, `EcfService`, `EcfXmlValidator` y `XmlDsigEcfSigner` reales del worktree; cadena en memoria, no impresa). **No tiene fases de envío ni de escritura: nada salió hacia la DGII ni hacia ningún servicio.** La firma usa un certificado autofirmado efímero generado en memoria.

## Resultados

| Fase | Resultado |
| --- | --- |
| `baseline` | 24 contadores: `gendbfencf_respuesta` 7 938 (máx. 8931), `gendbfencf_log` 7 916, `gendbfencf_token` 905, secuencias e-NCF por tipo, estados por origen |
| `lectura` | OK: julio 2026 = 2 330 documentos; ventas 2 323 y devoluciones 7 iguales al conteo SQL; filtros por tipo/estado («Rechazado» 2, «En blanco» 61); **ningún JWT** en lista ni bitácora; configuración legacy etapa 3 / tipo 2 |
| `generar 2000` | 3 496 documentos con XML legacy; 3 495 válidos; **3 377 idénticos** al XML legacy (sin firma, FechaHoraFirma ni código). Diferencias restantes: 107 E31 + 1 E34 por el descuento real (legacy enviaba el porcentaje), 7 notas de crédito CxC por el precio dividido dos veces en el legacy, 3 RFCE/E31 con exentos que el legacy calculó de forma incoherente. El único inválido es un E31 cuyo cliente tiene RNC «6679» (dato de origen) |
| `firmar 300` | 105/105 firmas XMLDSig verificadas (ECF y RFCE) y 105/105 XML firmados válidos |
| `validar-legacy 3000` | 4 496 XML legacy firmados: 1 con error (el RNC «6679»); advertencias exactamente en los 107 E31 con descuento y los 7 E34 CxC, lo que confirma los defectos |
| `inventario-restos` | 0 diferencias contra el baseline: no se creó ni modificó nada |

Correcciones hechas a partir de la QA (antes de cerrar): concatenación del filtro SQL, intercalación en `COALESCE` entre bases, nombre de producto y porcentaje de descuento en devoluciones, `CodigoModificacion` 1/3 por devolución total/parcial, `FechaLimitePago` = vencimiento de la factura original, E44 con `MontoExento` = total, transferencias de `notPag` como FormaPago 2 y corte del texto antes de depurarlo.

## Pendiente

Envío, consulta y aprobación comercial reales solo podrán probarse en `testecf`/`certecf` con autorización expresa y `Ecf:Habilitado=true`; no forman parte de este arnés.
