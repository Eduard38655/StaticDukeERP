# Contabilidad y Fiscal (NCF/DGII): migración de procesos pendientes

Fecha: 2026-11-05. Estado: implementado en API y web con pruebas de dobles; **sin QA real** (las escrituras no se ejecutaron contra SQL ni se envió nada a la DGII). Antecedentes: [contratos SQL contables](accounting-sql-contracts.md), [lectura](accounting-read-spec.md), [archivos](accounting-files-spec.md), [SPEC 13](../13-cumplimiento-fiscal-ncf-encf.md).

Etiquetas: **[C]** confirmado (definición SQL o datos), **[I]** inferido, **[P]** pendiente.

## Restricciones y decisiones

- Investigación solo con SELECT/OBJECT_DEFINITION en `.`/duke (duke2 donde se indica). Sin DDL, sin EXEC de SP, sin escrituras.
- SP con defectos documentados se llaman **tal cual** (decisión del usuario); el defecto se documenta abajo y en un comentario del código.
- Donde existe SP se usa (`pa_con_registros`, `pa_con_cierre_periodo_fiscal`, `pa_ncf_606/607/608`, `pa_ncf_encf_registro_secuencia`). Sin SP: Dapper en transacción con `sp_getapplock` y relectura del estado antes de la guarda de Application.
- Configuración de cuentas (código 18) queda fuera (otro agente).

## Contabilidad

### 600 Catálogo de cuentas

No hay SP `pa_con_catalogo*` [C]. Reglas verificadas en los 167 registros de duke:
- `cuecon` vacío ⇔ raíz; nivel = nivel(padre)+1, 0 discrepancias [C datos/I regla]. «Actualizar nivel» recalcula `nivcue` recorriendo `cuecon` (CTE recursiva; cuentas inalcanzables no se tocan y se informan).
- `grucue` = primer dígito del código, 0 discrepancias [C]; la API lo calcula.
- El padre siempre es `tipcue=1` (control) y las auxiliares (`tipcue=2`) nunca tienen hijos [C]. Se exige padre activo de control y que el código empiece por el del padre [I; existe un único caso legacy `11.04.07`/`111.04` que no cumple].
- Código: dígitos y puntos, máximo 25; descripción ≤70; tipo 1/2; naturaleza 1 deudora / 2 acreedora; `debini/creini` ≥0 con 2 decimales (se postean en 632).
- Modificar no cambia el código (renombrar afectaría historial); no permite pasar a auxiliar si tiene subcuentas ni elegir como padre a una descendiente.
- Anular = `nulo=1` [I, existen 2 cuentas anuladas]; se rechaza si tiene subcuentas activas.

### 601 Tipos de transacción

`ver` = casilla «Poder modificar y cancelar registro» [I débil: único bit; 39/41 tipos en 1]. `numord` = orden. `ultsec` nunca se edita (la incrementa `pa_con_genera_secuencia`). Alta con `ultsec=0`, anulación `nulo=1`.

### 602 Períodos y 629 Cierre de mes

- «Procesar» genera 12 meses consecutivos desde el mes de la fecha inicial: `Ordper` 1..12 = posición, `desper` = mes en español capitalizado, `fecfin` = último día 00:00, `estper=0` [C formato/I regla]. Se ofrece vista previa.
- Diferencia deliberada: se rechazan números existentes y rangos solapados (el legacy tiene períodos 9/10/11 idénticos y la función de estado elige una fila arbitraria).
- Borrar: solo si no hay meses cerrados, cierre fiscal activo, ni asientos que queden sin ningún período [I].
- 629 cerrar mes = `estper=1` en (numper, Ordper), en orden [I: el cierre anual exige meses 1..11 cerrados]. Reabrir: último mes cerrado, sin cierre fiscal activo [I; reapertura legacy P].

### 626 Entrada de diario: modificar y anular

- Modificar llama `pa_con_registros 'MODIFICAR'` tal cual. **Defecto heredado [C]:** borra y reinserta el detalle, restablece `nulo=0`/cancelación y toma `Codtip/Estreg/Notpag` del XML. Mitigación: el XML reenvía los valores guardados, número y tipo no cambian, y se rechazan asientos anulados.
- Guardas bajo bloqueo de sesión (`DukeERP:condbfregistros:write`): identidad única, no anulado, tipo con `ver=1`, períodos activos de la fecha guardada y de la nueva. Líneas: un solo lado positivo por renglón, centavos exactos, orden único, cuadre y total positivo (cierra ACC-B03 para modificar). Postcondición: totales y cantidad de líneas releídos.
- Anular: no hay SP; `UPDATE nulo=1, feccan=hoy, notcan=motivo (≤70), usucan=actor` con bloqueo; conserva cabecera y renglones, igual que los 5 anulados legacy [C datos].
- 11 renglones legacy tienen débito y crédito a la vez [C]; para modificarlos hay que separarlos.

### 630 Asientos de cierre / 631 Cierre fin de año

- 630 es una vista previa de solo lectura que reproduce el cálculo de `pa_con_cierre_periodo_fiscal` y lista los bloqueos (cuenta 200 sin configurar —hoy vacía en duke—, meses 1..11 abiertos, cierre existente, diferencia cero).
- 631: el POST existente sigue llamando el SP tal cual; ahora se serializa con bloqueo de sesión y vuelve a comprobar cierre activo antes de llamarlo (el SP no lo controla).
- **Defectos heredados del SP [C]:** sin fecha inicial ni filtro `estreg` (acumulado histórico), cuenta TOP1 de `invdbfcuentas.numero=200`, diferencia 0 se toma como «ya cerrado», no actualiza `condbfperiodos`.

### 632 Posteo de balance inicial

Asiento tipo `BI` («BALANCE INICIAL», existe con `ultsec 0`) con `debini/creini` de cuentas activas vía `pa_con_registros INSERTAR` [I: nunca usado; 0 saldos y 0 registros BI]. Requiere cuadre, período activo y que no exista otro BI activo [I]. Vista previa disponible.

### 633 Pase a contabilidad

El pase legacy crea un asiento por día y clase («PASE DE VENTAS DEL DIA: …») y lo arma FoxPro; ningún objeto SQL lo contiene [C]. Las cuentas usadas por ventas no se pueden reconstruir desde los datos [P]. **Implementado solo la consulta** de documentos activos con `codtra` vacío por día y clase (ventas, compras, cobros, devoluciones). **Posteo automático: pendiente.** *Actualización ola 2: reglas reconstruidas y posteo implementados en [contabilidad-vehiculos-spec.md](contabilidad-vehiculos-spec.md).*

### Reportes 652/653/654/655

Fuente de movimientos: detalle con cabecera `nulo=0 AND estreg=0` (filtro de `view_con_detalle_registros2`) [C].
- 652 Balanza (`conrepbalanza001/002`): Bal. anterior `iif(natcue=1, debant-creant, creant-debant)` [C FRX]; balance = anterior ± movimientos según naturaleza [I]; controles acumulan descendientes por `cuecon`; totales solo `tipcue=2` [C FRX]. Filtros: fechas, rango de cuentas, nivel, incluir ceros. Validado en duke: nivel 1 cuadra débitos = créditos.
- 653 Mayor general y 655 Actividad (`conrepactividad001/002/003`): cabecera por cuenta con Balance anterior, detalle fecha/número/concepto/NCF/referencia/débito/crédito/acumulado = BalAnt + Σ por naturaleza [C FRX]; 655 resumida (003) sin naturaleza [C FRX]. Máximo 20 000 movimientos en detalle (400 `Accounting.ReportTooLarge`). No existe FRX propio del mayor [C]; se usa la maqueta de actividad [I].
- 654 sin tope: nuevo endpoint paginado (100 por página, lectura por conjuntos) con totales globales `IIf(Nulo=0,…)` [C FRX]; la web recorre todas las páginas y aborta si cambian total/sumas. El endpoint antiguo con tope de 50 se conserva.
- Estados financieros: `condbfdetestados` solo tiene una línea vacía; semántica de `tipo/valor` **pendiente**. No implementado. *Ola 2: estados por grupos del catálogo en [contabilidad-vehiculos-spec.md](contabilidad-vehiculos-spec.md).*

## Fiscal

### 800 Secuencia NCF (e-CF)

- Alta por `pa_ncf_encf_registro_secuencia` tal cual (XML `Encabezado`: Fecha_solicitud, Numero_solicitud, Numero_autorizacion, Tipo_ncf, Serie, Ncf_aprobados = fin−inicio+1, Inicio, Fin, Fecven_ncf, Usuario). **Defectos [C]:** `id = MAX+1` sin bloqueo, sin control de solapes, lee solicitud/autorización como `varchar(10)` (tabla 15). Mitigación: bloqueo de sesión, guarda de solape por tipo/serie y límite de 10 caracteres.
- Edición (sin SP): solicitud, autorización (≤15), final (≥ último usado `secuencia`) y vencimiento; recalcula `ncf_aprobados`.
- Corrige el defecto anterior del alta directa que exigía `inicio ≤ secuencia` (en legacy `secuencia = inicio−1`).

### 825/826/827 Generación 606/607/608

- Los SP solo guardan cabecera+detalle calculados por FoxPro; no hay fuente ni FRX del cálculo [C]. DukeERP reconstruye el detalle con tres SELECT (`FiscalGenerationSql.cs`, cada columna etiquetada C/I/P) validados en duke enero–julio 2026:
  - 607: facturas `invdbfventas` con NCF no anuladas (monto = totfac−totitb; formas de pago desde el desglose, efectivo como residuo), registros CxC manuales `tipreg=1`, devoluciones y notas de crédito CxC (`tipcre=1`) con `ncfmod`.
  - 606: `cxpdbfregistros` con NCF (copias de compras y facturas CxP), notas de crédito de suplidor, caja chica; fecha/forma de pago desde pagos CxP.
  - 608: documentos anulados por fecha de anulación (facturas, devoluciones, notas, CxP propias); `gendbfncf_saltos` excluido (sin fecha).
- Empresa: `Duke_Comun.dbo.invdbfempresas` codemp 1 (RNC/nombre) [I]. duke2 usa la misma fila [P].
- Guardado con `pa_ncf_60x` (XML con elementos `Mayúscula+minúsculas`, p. ej. `Tipo_ingreso`, `Codtip`), bajo bloqueo de sesión. Si el período ya existe se envía `MODIFICAR` con su `numreg` (607/608 no tienen control por período: crearían duplicados). **Defecto [C] `pa_ncf_608 MODIFICAR` borra `ncfdbfdet607`:** regenerar un 608 existente se bloquea (409 `Fiscal.Regenerate608Blocked`) para no destruir el 607. Períodos con más de una cabecera: 409.
- Advertencias: códigos de anulación fuera de 1–10 (hay 21/22/33/74 en datos), compras sin fecha de pago, comprobantes sin RNC.

### 875/876/877 consulta, 850/852/853 reporte y TXT

- Consulta/impresión de lo guardado (`ncfdbfdet60x` por `RTRIM(perenv)`). Período AAAAMM (también acepta AAAA-MM); se corrigió la exigencia previa de 7 caracteres para 607/608 en `/api/tax/reports/*`.
- TXT DGII (Norma 07-2018) [I: el legacy no conserva plantilla]: encabezado `60X|RNC|AAAAMM|cantidad`, campos separados por `|`, fechas AAAAMMDD, importes `0.00`; opcionales en cero y fechas vacías/1900 en blanco. 606: 23 campos; 607: 23; 608: NCF|fecha|tipo anulación.

### 851 Notas de crédito [04]

`View_ncf_Creditos` (devoluciones `tipcre=1` y notas CxC `tipcre=2`, solo en duke) por rango de fechas, con importe/ITBIS/total por tasa y totales.

## Contratos API

| Método y ruta | Permiso |
| --- | --- |
| `PUT /api/accounting/journal-entries/{number}` · `POST …/{number}/cancel` | 626 Modificar · 626 Cancelar |
| `POST /api/accounting/accounts` · `PUT …/accounts/{code}` · `POST …/accounts/{code}/cancel` · `POST …/accounts/update-levels` | 600 Crear/Modificar/Cancelar/Modificar |
| `POST /api/accounting/entry-types` · `PUT …/{code}` · `POST …/{code}/cancel` | 601 |
| `GET /api/accounting/period-months` · `POST …/periods/preview` · `POST …/periods` · `DELETE …/periods/{n}` | 602 Consultar/Crear/Crear/Cancelar |
| `POST …/periods/{n}/months/{o}/close` · `…/reopen` | 629 Crear · 629 Cancelar |
| `GET /api/accounting/closing-preview?period=` | 630 Consultar |
| `GET` / `POST /api/accounting/opening-balance` | 632 Consultar / Crear |
| `GET /api/accounting/pending-postings?from&to` | 633 Consultar |
| `GET /api/accounting/reports/trial-balance` · `general-ledger` · `journal-pages` · `account-activity` | 652 · 653 · 654 · 655 Imprimir |
| `POST /api/tax/sequences` (nuevo cuerpo) · `PUT /api/tax/sequences/{id}` | 800 Crear · 800 Modificar |
| `GET /api/fiscal/{606|607|608}/preview` · `POST …/generate` | 825/826/827 Consultar · Crear |
| `GET /api/fiscal/{f}/stored` | 875/876/877 Consultar |
| `GET /api/fiscal/{f}/report` · `…/txt` | 850/852/853 Imprimir |
| `GET /api/fiscal/credit-notes?from&to` | 851 Imprimir |

Los demás endpoints de `NcfController` pasaron de `-1` (403 para todos) a 800 (catálogos NCF/e-CF) [I] y 875/876/877 (reportes paginados). El actor siempre sale de los claims. Errores ProblemDetails con códigos `Accounting.*` / `Fiscal.*`.

## Pantallas web

- `/contabilidad`: mantenimiento dentro de Catálogo, Tipos y Períodos (solo se monta con permisos de escritura); nuevas secciones Asientos de cierre (630), Posteo de balance inicial (632), Pase a contabilidad (633); Reportes añade balanza/mayor/actividad y diario completo. El detalle de una entrada ofrece Modificar/Anular (626).
- Impresión: `/contabilidad/reportes/{balanza|mayor|actividad|diario-completo}/imprimir`.
- `/NCF` (ahora accesible con cualquier código fiscal): Formatos 606·607·608 (vista previa, generar, consultar, imprimir, TXT), Secuencias NCF (alta/edición), Notas de crédito; impresión en `/NCF/reportes/{606|607|608|notas-credito}/imprimir`.
- Estados de carga/vacío/error, confirmaciones, prevención de doble envío y conservación de datos tras error; selects relacionales con `SearchableSelect`.

## QA

- Backend `ContabilidadFiscalTests` (41 casos con dobles, sin SQL): guardas de 626, XML de MODIFICAR, parseo de resultados legacy, períodos, nivel/grupo, reglas de cuenta, cierre/reapertura de meses, borrado, balance inicial, acumulados de mayor/actividad, solapes de secuencias, decisión de regeneración, TXT DGII, XML fiscal y permisos HTTP por código/capacidad de los 18 endpoints nuevos.
- Web `contabilidadFiscal.test.ts`: validaciones, totales en centavos, agrupación de períodos, filtros de reportes, diario paginado completo y detección de cambios, permisos de rutas.
- SELECT de lectura nuevos compilados y ejecutados en duke (solo lectura). **Pendiente QA real** de escrituras (626, 600/601/602/629, 632, 631, 800, 825–827) en Development y validación de los TXT en la herramienta DGII.

## Pendientes honestos

- 633 posteo automático (reglas de cuentas del pase no reconstruibles) [P].
- Estados financieros (diseño y cálculo) [P].
- Semántica de `det606.tipfac/tipreg/tipo` y `det607.tipreg/tiptra`, forma de pago de notas de crédito, ITBIS/ISR percibido, inclusión de e-CF E32 <250k en 607/608 [P, consultar DGII].
- RNC de la segunda empresa (duke2) [P]; `View_ncf_Creditos` no existe en duke2.
- Datos locales sin pagos CxP posteriores a 2026-05-05: la forma de pago del 606 de esos meses no pudo contrastarse.
