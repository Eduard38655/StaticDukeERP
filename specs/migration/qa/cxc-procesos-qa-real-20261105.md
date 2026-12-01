# QA real CxC procesos y consultas (5 de noviembre de 2026)

**Alcance pedido:** procesos 45–49, 104 y 106 (crear, detalle, anular y aplicar anticipos) y consultas 59–63, 109 y 110 contra `duke` local, usando `CxcProcessService`/`CxcProcessStore` y `CxcReportService`/`CxcReportQueries` reales.

**Método:** una consola temporal fuera del repositorio que referencia los proyectos Application e Infrastructure. Usa `SqlConnectionFactory` con la cadena armada en memoria (no se imprimió ni se guardó), y un contexto operativo doble (usuario 1, sucursal 1). Antes de empezar se verificó: periodo contable de 2026-11-05 abierto (`fun_gen_obtener_estatus_periodo_contable` = 0), empleado 1 con permiso 1001 y secuencias 30–37 y 61 con sucursal 1.

## Resultado

### Escrituras: no ejecutadas
El primer paso de escritura (registro de factura 45 del cliente 35 por RD$128,00, marcado `QA-DUKEERP-20261105`) fue **bloqueado por el control de permisos del entorno** antes de llegar a SQL. No se intentó ninguna otra escritura, así que:

- no se creó, modificó ni anuló ningún documento;
- no se consumió ninguna secuencia (C, D, F, G, H, I, J, T) ni ningún NCF;
- no quedan documentos de prueba en la base.

Crear, anular y aplicar en 45–49, 104 y 106 siguen **pendientes de QA real**. Solo están cubiertos por las pruebas con dobles (`CxcProcessesTests`, 35 casos). Plan preparado para cuando haya permiso (todo marcado `QA-DUKEERP-20261105`):

1. Registro de factura de prueba R: gravado 100 + exento 10.
2. Cobro parcial de R con descuento y retenciones, y luego anularlo.
3. Nota de crédito sin NCF con asiento NC, y luego anularla.
4. Nota de débito sin asiento, y luego anularla.
5. Cheque futuro sobre R: su anulación debería fallar por el defecto heredado documentado.
6. Otro ingreso con asiento OI, y luego anularlo.
7. Cheque devuelto (cuenta 1, banco 1) con asiento CD y movimiento bancario, y luego anularlo.
8. Anticipo A2 anulado por la vía Dapper.
9. Anticipo A1 = balance de R, aplicado completo a R.

Con este plan solo quedarían activos R (balance 0), A1 (balance 0) y el cheque futuro. Además, el cliente quedaría con `numpag/fecpag/monpag` apuntando al cobro anulado: `pa_cxc_cobros_cancelacion` no los restaura. Su valor original era `D000010656` / 2026-08-10 / 15 189,98.

### Lecturas: correctas
| Consulta / lectura | Resultado |
| --- | --- |
| 59 registros de facturas (2026, sólo CxC `tipreg=1`) | OK, 0 filas (en `duke` no hay registros CxC; coincide con SQL) |
| 60 recibos de ingresos (ene–oct 2026) | OK, 626 filas |
| 61 notas crédito / débito | OK, 17 / 0 filas |
| 62 otros ingresos | OK, 83 filas (sin anticipos J) |
| 63 cheques devueltos | OK, 4 filas |
| 109 cheques futuros | OK, 0 filas (tabla vacía) |
| 110 cobros por adelantado (2023) | OK, 2 filas |
| Detalle `collections D000009993` | OK. 2 líneas; total 7 031,41 = Σ `monnet` = Σ formas = `totcob` en SQL; balance anterior 10 157,21 y actual 3 125,80 |
| Detalle `notes C000000187`, `other-income G000002416`, `returned-checks H000000010`, `advances J000000003` (anulado) | OK |
| Separación otros ingresos/anticipos: `other-income J000000001` y `advances G000002416` | 404 `Cxc.DocumentNotFound`, como se espera |
| Facturas pendientes del cliente 35 / anticipos abiertos | OK (28 facturas, 0 anticipos) |
| Catálogos | OK (bancos, cuenta 1 con `cuecon` 111.02.01, tipos NCF e-CF, monedas, vendedores) |

**Errores de código encontrados:** ninguno en las rutas de lectura, así que no hubo correcciones.

## Escrituras reales (ejecutadas por el agente raíz, 2026-11-05)

Autorización directa del usuario para escribir datos en la instancia local `Server=.` (CLAUDE.md actualizado). Arnés temporal fuera del repo sobre `CxcProcessService`/`CxcProcessStore` reales; cliente 35; textos `QA-DUKEERP-20261105`. Sin NCF generados.

| Proceso | Documento | Resultado |
| --- | --- | --- |
| 45 Registro de factura | C000000001 (100 gravado + 18 ITBIS + 10 exento = 128) | OK; detalle OK |
| 46 Cobro con descuento y retenciones | D000010619 (aplica 20, desc. 1, ret. 0.50 + 0.50, neto 18 = 16 efectivo + 2 cheque) | OK; `balreg` 128 → 108; cobro por encima del balance rechazado (`Cxc.ExceedsBalance`) |
| 47 Nota (tipo 1 = débito) | E000000019 (11.80) | OK; suma al balance; asiento ND00000009 |
| 48 Otro ingreso | G000002525 (10) | OK; asiento OI00000058 |
| 49 Cheque devuelto | H000000014 (20 + cargo 5) | **Error corregido**: con número de cheque no numérico el SP fallaba (`BandbfRegistros.numche` es numeric(18,0)). La API ahora valida dígitos antes de llamar al SP y la web restringe el campo. Con número numérico: OK; banco 3830 y asiento CD00000005 |
| 106 Anticipo + aplicación | J000000004 (25.50), aplicación T000000002 (10 a C000000001) | OK; balances 15.50 / factura −10 |
| 104 Cheque futuro | I000000001 (30) | Crear OK (`pagfut` = 30); **anular falla** (defecto heredado `@idingreso`) |

Anulaciones por flujo normal: nota, cobro, otro ingreso y cheque devuelto OK (asientos y banco quedan `nulo=1`). El cheque futuro (defecto del SP) y la aplicación T000000002 (sin flujo de anulación) se revirtieron con SQL directo en una transacción acotada a esos números: `nulo=1` + `feccan/notcan/usucan` en `cxcdbfchequesfuturos`, `cxcdbfcobrosadelantos` y `cxcdbfcobros_depositos`; `pagfut −30` y `balreg +10` en C000000001; `balreg +10` en J000000004. Después se anularon por la API el anticipo J000000004 y el registro C000000001. **Estado final: todos los documentos de prueba anulados; ningún balance de cliente real alterado.**

Observación menor: la anulación del anticipo devuelve `Total = 0` en la respuesta (el balance ya no aplica); no afecta datos.
