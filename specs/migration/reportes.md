# Plan: reportes de cuentas por cobrar

> **Menú legacy:** «Ctas por Cobrar → Reportes» (18 opciones) · **Ruta web:** `/cuentas-x-cobrar/reportes` · **Actualizado:** 2026-10-30
> **Regla fija:** solo lectura. No se crea, modifica ni borra ningún objeto de la base de datos; se reutilizan las vistas, procedimientos y tablas existentes.

## Resumen

Son **5 fases**. Las fases 1 a 3 están terminadas. La fase 4 incorpora Clientes y Acuerdos (situación Todos); quedan dos reportes de seguimiento sujetos a aclaración de reglas y la fase 5.

| Fase | Contenido | Reportes | Estado |
| --- | --- | --- | --- |
| 1 | Saldos y documentos principales | 6 opciones del menú | ✅ Hecha |
| 2 | Notas, otros ingresos y cheques devueltos | 3 | ✅ Hecha |
| 3 | Anticipos, depósitos y cheques futuros | 3 | ✅ Hecha |
| 4 | Clientes y seguimiento de cobro | 4 | 🟡 Parcial: 2 implementados, 2 con reglas pendientes |
| 5 | ProFormas y comisiones | 2 | ⏳ Pendiente |

Cada fase sigue el flujo de `AGENTS.md`: investigación (capturas + FRX + SQL) → spec → backend/API → React → pruebas → QA visual → correcciones. Los reportes nuevos se agregan como pestañas de la misma página, al mismo controlador (`CxcReportsController`) y al mismo módulo web (`modules/cxcReports`).

Etiquetas: **[C]** confirmado, **[I]** inferido, **[P]** pendiente de verificar en la investigación de la fase.

---

## Fase 1 — Saldos y documentos principales ✅ Hecha

Detalle completo en [cxc-reports-spec.md](cxc-reports-spec.md).

| Opción del menú | Reporte web | Permiso | Fuente |
| --- | --- | --- | --- |
| Balance a una fecha | Balance a una fecha (detalle / antigüedad / resumido) | 56 | `pro_cxc_balance_Fecha` |
| Facturas pendientes | mismo reporte, fecha de hoy | 52 | `pro_cxc_balance_Fecha` |
| Estado de cuenta | Estado de cuenta | 55 | `pro_cxc_balance_Fecha` |
| Movimientos por clientes | Movimientos por cliente | 118 | tablas `cxcdbf*` |
| Registros de facturas | Registros de facturas | 51 | `cxcdbfregistros` |
| Recibos de ingresos | Cobros de facturas | 53 | `cxcdbfcobros` |

- [x] Investigación, spec, backend, frontend, pruebas automáticas (build, test y lint correctos).
- [x] Cuadre contra `pro_cxc_balance_Fecha` con datos reales.
- [ ] QA visual con usuario real en móvil, tableta y escritorio.
- [ ] Comparar con una impresión del legacy usando los mismos filtros.
- [ ] Confirmar las reglas inferidas: «No canceladas» = `nulo=0`, criterio de vencida, condición de balance por cliente.

---

## Fase 2 — Notas, otros ingresos y cheques devueltos ✅ Hecha

Detalle y reglas en [cxc-reports-spec.md](cxc-reports-spec.md#reglas-de-la-fase-2).

| Opción del menú | Reporte web | Permiso | Fuente |
| --- | --- | --- | --- |
| Notas de débito / crédito | Notas de débito / crédito | 54 | `cxcdbfdebcre` + factura afectada |
| Otros ingresos | Otros ingresos (listado / por tipo) | 57 | `cxcdbfingresos` + `cxcdbfingresos_tipos` |
| Cheques devueltos | Cheques devueltos | 63 o 49 | `cxcdbfregistros` con `tipreg=5` + bancos |

- [x] Investigación (capturas 6, 9 y 11, FRX `cxcrepdebcre001`, `cxcrepingresos001/002`, vistas y datos reales).
- [x] Backend, frontend, pruebas automáticas y cuadre contra SQL directo.
- [ ] QA visual con usuario real.
- [ ] Confirmar las reglas inferidas: «Créditos por devolución» = `tipcre=0`, opciones del combo «Días» y permiso 63/49 para cheques devueltos.

--- | --- | --- | --- | --- |
| Notas de débito / crédito | 6 | 54 [C] | `view_cxc_debcre`, `view_cxc_detalle_DebCre`, `cxcdbfdebcre`/`cxcdbfdetdebcre` | `cxcrepdebcre001` |
| Otros ingresos | 9 | 57 [C] | `view_cxc_ingresos`, `view_cxc_ingresos_otros`, `view_cxc_OtrosIngresos`, `cxcdbfingresos`, `cxcdbfingresos_tipos` | `cxcrepingresos001`, `cxcrepingresos002` (por tipo) |
| Cheques devueltos | 11 | 63 o 49 [P] | `view_cxc_cheques_Devueltos`, `cxcdbfregistros` con `tipreg=5` | [P] |

Filtros a cubrir (de las capturas): débito/crédito, «Créditos por devolución», días, NCF; tipo de ingreso; estatus y moneda.

- [ ] Leer definiciones de las vistas y FRX; confirmar permisos.
- [ ] Spec, backend, frontend, pruebas y QA.

---

## Fase 3 — Anticipos, depósitos y cheques futuros ✅ Hecha

Detalle y reglas en [cxc-reports-spec.md](cxc-reports-spec.md#reglas-de-la-fase-3).

| Opción del menú | Reporte web | Permiso | Fuente |
| --- | --- | --- | --- |
| Cobros por adelantado | Cobros por adelantado (con aplicaciones) | 108, 110 o 106 | `cxcdbfingresos` secuencia 37 + `cxcdbfcobros_depositos`/`cxcdbfcobrosadelantos` |
| Depósitos por cobros | Depósitos por cobros | 53 o 60 | `cxcdbfdepositos_cobros` |
| Cheques futuros | Cheques futuros | 107, 109 o 104 | `cxcdbfchequesfuturos` |

- [x] Investigación (capturas 12 y 21, FRX, procedimientos que escriben cada tabla y datos reales).
- [x] Backend, frontend y pruebas automáticas.
- [x] Corregido en la fase 2: Otros ingresos ya no incluye los cobros por adelantado.
- [ ] QA visual con usuario real.
- [ ] Probar Depósitos y Cheques futuros con datos reales: hoy no hay registros en `duke` ni en `duke2`.
- [ ] Pedir la captura de la pantalla de Cheques futuros (falta `10.png`) y confirmar sus filtros.
- [ ] Confirmar los permisos inferidos (108/107 como reporte; 53/60 para depósitos).

--- | --- | --- | --- | --- |
| Cobros por adelantado | 12 | 106, 108 o 110 [P] | `cxcdbfcobros_depositos`, `cxcdbfcobrosadelantos`, `cxcdbfdetpagosadelantado` | `cxcrepcobroadelantado001`, `cxcrepcobrosadelantado001` |
| Depósitos por cobros | 21 | [P] | `cxcdbfdepositos_cobros`, `cxcdbfdetdepositos_cobros` | `cxcrepcobrosdepositos001` |
| Cheques futuros | sin captura (falta `10.png`) | [P] | `view_cxc_chequesFuturos`, `view_cxc_detalle_chequesFuturos` | `cxcrepchequesfuturos002` |

- [ ] Pedir la captura de la pantalla de Cheques futuros.
- [ ] Confirmar el filtro «Solo con balance» (saldo del anticipo pendiente de aplicar) y la «Cuenta» de depósitos.
- [ ] Spec, backend, frontend, pruebas y QA.

---

## Fase 4 — Clientes y seguimiento de cobro 🟡 Parcial

| Opción del menú | Captura | Permiso | Fuentes identificadas | Formatos FRX |
| --- | --- | --- | --- | --- |
| Clientes ✅ | 2 | 50 [C] | `Duke_Comun.dbo.cxcdbfclientes` y catálogos con LEFT JOIN; vendedor directo del cliente | `cxcrepclientes001`–`010`; grupo/lista comercial pendientes, se ofrece nivel almacenado |
| Acuerdo de pagos ✅ (Todos) | 16 | 55 o 118 [I] | `Duke_Comun.dbo.cxcdbfnotas` [C]; no se calcula saldo desde `Numacu` | `cxcrepnotas002`, `cxcrepnotas003` |
| Dejados de factura | 15, 17 | [P] | `cxcdbfregistros.dejado` [I] | `cxcrepdejados001` |
| Histórico de pagos (días de pago) | 18 | [P] | cobros vs. fecha de factura [I] | [P] |

- [x] Tabla de acuerdos encontrada en la base común: `cxcdbfnotas`, con `estacu` nullable y sin filas reales.
- [x] Investigación de capturas, 217 FRX y metadatos/datos SQL; [reglas y contratos](cxc-reports-spec.md#reglas-de-la-fase-4).
- [x] Backend/API, React, CSV y pruebas de Clientes y Acuerdos (Todos), ampliando el módulo existente.
- [ ] Confirmar valores de `estacu` para «Abiertos/Cerrados»: API rechaza esos filtros mientras no se conozca el contrato.
- [ ] Confirmar «Dejados» = `dejado<>0` y «Histórico» = una fila por aplicación de cobro/días desde factura. No implementados: los FRX no definen la selección y las capturas no resuelven el cálculo. Se solicitó aclaración al usuario, conforme al gate de reglas esenciales de AGENTS.md.
- [ ] Comparar los cuatro reportes con impresiones legacy equivalentes y validar acuerdos/dejados con datos reales; no se crean datos para esta fase de solo lectura.

No se marca la fase completa mientras falten esas reglas esenciales. Evidencia: [SQL](evidence/cxc-phase4-sql.md), [legacy](evidence/cxc-phase4-legacy.md).

---

## Fase 5 — ProFormas y comisiones ⏳ Pendiente

Se dejan al final porque comisiones tiene reglas de cálculo propias que hay que verificar con más cuidado.

| Opción del menú | Captura | Permiso | Fuentes identificadas | Formatos FRX |
| --- | --- | --- | --- | --- |
| ProFormas | 19, 20 | [P] | `cxcdbfproforma`, `cxcdbfdetproforma` | [P] |
| Comisiones | 22 | [P] | cobros por vendedor; `cxcdbfcobros.totcom`, `cxcdbfregistros.totcom` [I] | `cxcrepcomisiones001`–`005` (comisión por cobros, cumplimiento por mes, cálculo de comisiones) |

- [ ] Verificar la fórmula de comisión de cada «Tipo comisión» contra los FRX y datos reales; no implementar sin regla confirmada.
- [ ] Confirmar el significado de «Estado» en ProFormas.
- [ ] Spec, backend, frontend, pruebas y QA.

---

## Cierre del módulo

- [ ] QA final de los 18 reportes con usuarios reales y permisos distintos.
- [ ] Actualizar `specs/08-clientes-cuentas-por-cobrar.md` y el índice `specs/migration/README.md`.
