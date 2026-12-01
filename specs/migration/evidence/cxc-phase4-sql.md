# Fase 4 CxC — evidencia SQL de solo lectura

Fecha: 2026-10-30. Herramientas: MCPConnectionSql (listar conexiones real), sqlcmd con autenticación integrada al endpoint local elegido explícitamente por el usuario. Servidor reportado `L`; bases `duke`, `duke2`, `duke_comun`. Se leyeron settings Development y User Secrets sin imprimir sus valores. No se ejecutó DML, DDL, autenticación real ni procedimientos de escritura.

MCP listar conexiones confirma Duke→L/duke, Duke2→L/duke2 y Duke_comun→L/duke_comun; describir vista no expone VIEW DEFINITION. Se inspeccionaron definiciones con OBJECT_DEFINITION/sys.sql_modules y metadatos con INFORMATION_SCHEMA.COLUMNS/sys.objects/sys.foreign_keys/sys.triggers. No se usa alias de otro servidor.

## Resultados antes de implementación

- `Duke_Comun.dbo.cxcdbfclientes`: 49 759 filas, 49 741 activos y 18 anulados. Límite crédito de activos 2 847 050,00; anulados 25 003,00. Rango códigos 1–5000: 4 995 activos y 5 anulados.
- `VIEW_Cxc_Reporte_Clientes`: 49 726 filas por sus INNER JOIN, 33 menos que el maestro. Se requiere LEFT JOIN al replicar campos.
- `tipncf`: 31→4 296; 32→45 404; 44→20; 45→32; 1→7. `noitbi`: 0→49 732; 1→27. `tippre`: 0→49 623; NULL→136. No duplicados codcli.
- `Duke_Comun.dbo.cxcdbfnotas`: 0 filas, PK numero, sin FK/triggers, sin procedimientos que mencionen la tabla en las bases operativas ni común. Metadatos: numero/codcli/tanda/codusu/nulo int no-null; nota varchar(150) no-null; fecreg datetime no-null; monto numeric(18,2) no-null; estacu int nullable.
- `duke.cxcdbfcobros.Numacu`: 10 396 ceros, 222 NULL; sólo aparece en INSERT de pa_cxc_cobros y pa_cxc_recibos_ingresos. No se ejecutaron esos procedimientos.
- `duke.cxcdbfregistros.dejado`: 18 394 activos cero (total 33 766 521,20; balance 1 376 290,50), 17 116 activos NULL (51 936 033,63; 136 822,05); 478 anulados cero y 412 anulados NULL. No hay dejados no-cero.
- `duke2.cxcdbfregistros.dejado`: 1 865 activos cero (total 23 172 373,00; balance 15 207 822,00), 20 anulados cero. No hay no-cero.
- `duke.cxcdbfcobros`: 10 618, fechas 2009-02-14 a 2026-07-25; octubre2026 no tiene cobros. Cliente 35 tiene 131 aplicaciones activas en 2026 hasta 30-oct, monto 188 557,50.
- `duke2.cxcdbfcobros`: 983, fechas 2009-03-09 a 2009-05-26.
- Tablas de registros/cobros/detcobros sin FK ni triggers; fechas de factura y cobro datetime, moncob numeric(18,2), moneda de cobro smallint, codcli int. Relación por numcob y numreg verificada en vistas y procedimiento balance previos y metadatos actuales.

## Reproducibilidad

Usar sqlcmd -S . -d duke (o duke2/duke_comun) -E para SELECT de metadatos y agregados. No guardar datos personales, credenciales ni cadenas de conexión. Los totales son agregados; esta evidencia no demuestra equivalencia de reglas no observables en las capturas/FRX.
