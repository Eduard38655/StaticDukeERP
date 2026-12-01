# Contabilidad FoxPro: reportes inspeccionados y alcance real

Fecha: 2026-10-23. Fuente: diez pares FRX/FRT de C:\Sistema_SPS\Reports\Contabilidad, leídos mediante [parser reproducible](../inspect_accounting_reports.py). [Expresiones, campos y hashes](accounting-reports-2026-10-23.json). No se ejecutó FoxPro, reportes ni SQL.

## Identidad y herramientas

REA 6.5.0 abrió duke4.exe como PE x86, SHA-256 ca2a15859c8673517ad3acc12706ce9f2e61a2df3c95c38dca7cd6ec997a5763. Inspección PE resource ev_69de3ea29649132a6122ceed741977a7ce56e232aa052ba26e74c608f3ff707c. No hay proveedor profundo disponible: Ghidra/IDA no configurados; Hopper no compatible Windows. Se consultaron las [instrucciones oficiales REA](https://github.com/morluto/rea) y la skill local reverse-engineer-anything.

El reconocimiento de recursos PE no recuperó los formularios de negocio ni sus fórmulas. La búsqueda de SCX/SCT/VCX/VCT/PJX/PJT/MPR/MNX bajo C:\Sistema_SPS encontró cero archivos; no es una búsqueda global del equipo. Los PRG auxiliares presentes no acreditan código contable. No se repitió el intento FoxLift fallido del 18 de octubre porque ejecutable/hash no cambió.

El parser propio lee DBF con límites de cabecera/registro, memos FRT con tamaño y puntero acotados, cp1252 según marca3. Exporta únicamente labels/campos/grupos/variables no borrados, campos permitidos EXPR/NAME/SUPEXPR/PICTURE y códigos numéricos sin interpretar. No accede a configuración/entorno de impresora ni ejecuta expresiones.

Comprobación adicional acotada de metadatos tipo25: los campos NAME/EXPR contienen la marca DataEnvironment y entre68–119 caracteres en EXPR, sin coincidencias para SELECT/condbf/pa_con_/SQLCONNECT/SQLSTRINGCONNECT/BeforeOpenTables/PROCEDURE. Se exportan solo longitud/hash/tokens permitidos; no se exporta contenido de entorno. No demuestra ausencia de consultas dinámicas, otros campos o reglas alojadas en formularios externos.

## Hallazgos confirmados en artefactos

| Artefacto | Hallazgo estático confirmado | Límite para implementar |
| --- | --- | --- |
| conrepcatalogo.FRX | Imprime cuenta/descripción/control/nivel/grupo; IIf(TipCue=1,"C","A"); IIf(NatCue=1,'DEB','CRE'); indentación por NIVCUE y agrupación primer carácter de codcue. | Etiquetas C/A y DEB/CRE confirmadas en reporte; elegibilidad de captura, control padre y clasificación completa no demostradas. |
| conrepbalanza001/002 | Saldo anterior mostrado como iif(natcue=1,debant-Creant,Creant-debant). Presenta debmes, cremes y balance ya preparados. Campos de subtotal IIF(tipcue=2,debmes,0) y crédito equivalente. | No establece cómo se pueblan debant/creant/debmes/cremes/balance, filtros, anulados, cierres ni propagación jerárquica. |
| CONREPACTIVIDAD001 / conrepactividad002 | Agrupa codcue, presenta BalAnt; variable Balanceo con iif(NatCue=1,MonDeb-MonCre,MonCre-MonDeb), importes/totales/registro/fecha/concepto/referencia/NCF. | Acumulación y reset conservados como TOTALTYPE/RESETTOTAL sin asumir semántica. Origen de BalAnt y consulta efectiva pendientes. |
| conrepactividad003 | Actividad resumida por primer carácter y cuenta. Variable Balanceo usa MonDeb-MonCre sin condición de naturaleza. Presenta balant/tmondeb/tmoncre/balanceo. | Variante distinta de 001/002; no unificar fórmula por nombre ni por intuición. |
| conrepdiario001 | Agrupa NumReg; imprime tipo/número/fecha/referencia/concepto/cuenta/descripción/débito/crédito. Campos de totales IIf(Nulo=0,MonDeb,0) y crédito equivalente. | Esto excluye anulados de esos campos de total, no prueba que el dataset excluya o incluya documentos anulados. |
| conrepregistros01 | Entrada individual, tipo/número/fecha/referencia/conceptos 1/2/3, cuenta/descripción/débitos/créditos y nomusu bajo "Realizado por". | No demuestra de qué usuario procede nomusu ni qué formato se selecciona en runtime. |
| conrepestados001 | Contiene campos/cabecera de balanza; su FRT coincide en hash con balanza001, pero el archivo FRX tiene hash distinto. | El nombre "estados" no prueba que sea un balance general diferente; tampoco se afirma identidad binaria de ambos formatos. |
| conrepestados002 | Presenta descue, Resultado, titulo1 y período mfecini/mfecfin; texto "Valores en RD$". | Resultado viene calculado fuera del reporte; fórmula por renglón, moneda efectiva y armado de estados no recuperados. |

## Qué utiliza y secuencia comercial por confirmar

El menú configurado de L corroborado por MCP contiene 15 entradas contables: catálogo/tipos/períodos, registro/consulta de diario, cierre mensual, asientos de cierre, cierre anual, posteo inicial, pase a contabilidad y cinco reportes. La secuencia propuesta a investigar es configuración → períodos → documentos/asientos → consulta/reportes → cierres/posteo, pero es una inferencia funcional y no un flujo runtime observado.

Se requiere verificar cómo las tablas condbfcatalogo, condbftipos, condbfperiodos, condbfregistros y condbfdetregistros alimentan el diario, cómo condbfcierre_fiscal registra cierre, cómo condbfestados/detestados/resultados construyen estados y cómo invdbfcuentas/configuracioncuentas seleccionan cuentas de documentos comerciales. Los nombres y columnas son evidencia de estructura; las correspondencias exactas de SP/formulario se mantienen pendientes.

Duke y Duke2 del MCP tienen esas tablas y tres vistas contables de detalle/cabecera; View_Con_Diario sólo apareció en Duke. Duke_comun no muestra tablas de la familia contable bajo el login actual, pero pueden existir dependencias a maestros comunes. Las definiciones no son visibles por MCP y no se ejecuta ningún GRANT para obtenerlas. L no está demostrado como equivalente de SERVER1\VILLA_LUBRI_NEW.

## Pendientes esenciales

1. Acceso e identidad del servidor elegido; luego definiciones completas mediante SELECT directo autorizado.
2. Código o evidencia equivalente de formularios contables: controles padre/auxiliar, signos, filtros, selección y redondeo, estados y secuencia.
3. Contrato real de pa_con_registros/cierre, numeración, cambios/anulaciones, transacciones y efectos cruzados.
4. Construcción de BalAnt/balance/Resultado, reportes de mayor y estados financieros.
5. Distinción runtime de cierre de mes/asientos de cierre/cierre anual/posteo inicial que comparten nombres de programa.

Ningún resultado de este documento certifica migración completa, ejecución legacy, persistencia real ni cierre contable.
