namespace DukeERP.Infrastructure.Modules.NCF;

/// <summary>
/// SELECT de generación del detalle 606/607/608 por período (@Desde/@Hasta inclusive). El cliente FoxPro calculaba
/// este detalle (no hay fuente); estas consultas lo reconstruyen desde los documentos de origen. Cada columna lleva
/// su etiqueta [C] confirmado / [I] inferido / [P] pendiente. Ver specs/migration/contabilidad-fiscal-spec.md.
/// </summary>
internal static class FiscalGenerationSql
{
    internal const string Sql607 = """"
        /* =====================================================================================
           DukeERP - Generacion de detalle 606 / 607 / 608 (solo SELECT, base duke; duke2 = mismo esquema)
           Etiquetas:  [C] confirmado (definicion de SP / datos)   [I] inferido   [P] pendiente
           Parametros: @Desde / @Hasta = primer y ultimo dia del mes (inclusive). Compat level 100:
                       no se usa TRY_CONVERT / IIF.
           Montos en moneda local: monto * CASE WHEN ISNULL(Tasa,0)=0 THEN 1 ELSE Tasa END, igual que
           pa_ncf_Resumen_operaciones [C patron]; hoy todas las tasas son 0/1 [C datos].
           Encabezado (para el XML de pa_ncf_60x):
             Rncemp / Nomemp = Duke_Comun.dbo.invdbfempresas (codemp=1, nulo=0) rncemp / nomemp  [C tabla; I eleccion]
             Perenv = 'YYYYMM'; Canreg = COUNT(*); Totreg = SUM(monfac); Totitb = SUM(monitb);
             606: Totretitb = SUM(itbret), Totretisr = SUM(isrret)                                [I]
           Separar cada bloque con GO.
           ===================================================================================== */

        /* ===================================== 607 ========================================= */
        DECLARE @HastaExcl datetime = DATEADD(day, 1, @Hasta);

        WITH fuentes AS (
            /* A. Facturas de venta con NCF, no anuladas (las anuladas van al 608)                [C] */
            SELECT  1                                         AS tiptra,      -- [I] 1 = factura de venta
                    v.numfac                                  AS numref,      -- [C]
                    v.fecfac                                  AS fecfac,      -- [C]
                    LTRIM(RTRIM(v.ncffac))                    AS ncfreg,      -- [C] asignado por pa_inv_factura
                    CAST('' AS varchar(19))                   AS ncfmod,
                    REPLACE(REPLACE(LTRIM(RTRIM(ISNULL(v.rnccli, ''))), '-', ''), ' ', '') AS rnc,  -- [C] snapshot en la factura
                    LEFT(LTRIM(RTRIM(ISNULL(v.nomcli, ''))), 80) AS nomcli,   -- [C]
                    t.tasa,
                    v.totfac - v.totitb                       AS base,        -- [C] totfac = subtot - totdes + totitb (cuadra 100% jun-2026)
                    v.totitb                                  AS itbis,
                    ISNULL(v.Totalitbisretenido, 0)           AS itbis_ret,   -- [I] hoy 0
                    ISNULL(v.Totalisrretenido, 0)             AS isr_ret,     -- [I] hoy 0
                    ISNULL(v.Porley, 0)                       AS propina,     -- [I] Porley = propina legal 10 %; hoy 0
                    v.tipfac                                  AS tipfac,      -- [C] 0 = contado, 1 = credito (pa_inv_factura)
                    v.totfac                                  AS total,
                    ISNULL(v.tottar, 0) + ISNULL(v.Tardebito, 0) AS pag_tarjeta,  -- [I]
                    ISNULL(v.totche, 0) + ISNULL(v.tottra, 0)    AS pag_cheque,   -- [I] cheque/transferencia/deposito
                    ISNULL(v.totvou, 0)                          AS pag_bonos,    -- [I] voucher = bonos/certificados
                    ISNULL(v.Totcar, 0)                          AS pag_otras     -- [P] significado de Totcar; hoy 0
            FROM    dbo.invdbfventas AS v
            CROSS APPLY (SELECT CASE WHEN ISNULL(v.Tasa, 0) = 0 THEN 1 ELSE v.Tasa END AS tasa) AS t
            WHERE   v.nulo = 0
              AND   LTRIM(RTRIM(ISNULL(v.ncffac, ''))) <> ''
              AND   v.fecfac >= @Desde AND v.fecfac < @HastaExcl

            UNION ALL
            /* B. Registros CxC manuales con NCF (tipreg = 1). tipreg = 2 es el espejo de la factura
                  a credito creado por pa_inv_factura -> se excluye para no duplicar               [C] */
            SELECT  2, r.numreg, r.fecreg, LTRIM(RTRIM(r.ncfreg)), '',
                    REPLACE(REPLACE(LTRIM(RTRIM(ISNULL(c.rnccli, ''))), '-', ''), ' ', ''),
                    LEFT(LTRIM(RTRIM(ISNULL(c.nomcli, ''))), 80),
                    t.tasa, r.totreg - r.totitb, r.totitb,
                    ISNULL(r.Totalitbisretenido, 0), ISNULL(r.Totalisrretenido, 0), 0,
                    1,                                                            -- [I] registro CxC = venta a credito
                    r.totreg, 0, 0, 0, 0
            FROM    dbo.cxcdbfregistros AS r
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes AS c ON c.codcli = r.codcli
            CROSS APPLY (SELECT CASE WHEN ISNULL(r.tasa, 0) = 0 THEN 1 ELSE r.tasa END AS tasa) AS t
            WHERE   r.nulo = 0 AND r.tipreg = 1
              AND   LTRIM(RTRIM(ISNULL(r.ncfreg, ''))) <> ''
              AND   r.fecreg >= @Desde AND r.fecreg < @HastaExcl

            UNION ALL
            /* C. Notas de credito (B04/E34) = definicion de dbo.View_ncf_Creditos (proceso 851) copiada en
                  linea porque la vista NO existe en duke2 [C]: devoluciones de venta (tipcre 1) + notas
                  CxC tipcre = 1. Las notas cxcdbfdebcre tipcre = 0 son el espejo de la devolucion
                  (mismo NCF, 18/18) y se excluyen                                                   [C] */
            SELECT  CASE WHEN nc.tipcre = 1 THEN 3 ELSE 4 END,               -- [I] 3 = devolucion, 4 = N/C CxC
                    nc.numreg, nc.fecreg, LTRIM(RTRIM(nc.ncfreg)), LTRIM(RTRIM(nc.ncffac)),   -- [C] ncfmod = NCF de la factura
                    REPLACE(REPLACE(LTRIM(RTRIM(ISNULL(nc.rnccli, ''))), '-', ''), ' ', ''),
                    LEFT(LTRIM(RTRIM(ISNULL(nc.nomcli, ''))), 80),
                    t.tasa, nc.totimp, nc.totitb, 0, 0, 0,
                    -1,                                                           -- sin forma de pago [P]
                    nc.totreg, 0, 0, 0, 0
            FROM   (SELECT dev.numdev AS numreg, dev.fecdev AS fecreg, dev.nomcli, dev.ncfdev AS ncfreg,
                           dev.ncfmod AS ncffac, dev.totimp, dev.totitb, dev.totdev AS totreg, dev.rnccli,
                           1 AS tipcre, dev.Tasa AS tasa
                    FROM   dbo.invdbfdevventas AS dev
                    INNER JOIN Duke_Comun.dbo.cxcdbfclientes AS cli ON cli.codcli = dev.codcli
                    WHERE  dev.nulo = 0 AND dev.ncfdev <> ''
                      AND  dev.fecdev >= @Desde AND dev.fecdev < @HastaExcl
                    UNION ALL
                    SELECT deb.numreg, deb.fecreg, cli2.nomcli, deb.ncfreg, deb.ncffac,
                           deb.totreg - deb.totitb, deb.totitb, deb.totreg, deb.Rnccli, 2, deb.Tasa
                    FROM   dbo.cxcdbfdebcre AS deb
                    INNER JOIN Duke_Comun.dbo.cxcdbfclientes AS cli2 ON cli2.codcli = deb.codcli
                    WHERE  deb.nulo = 0 AND deb.tipcre = 1 AND deb.ncfreg <> ''
                      AND  deb.fecreg >= @Desde AND deb.fecreg < @HastaExcl) AS nc
            CROSS APPLY (SELECT CASE WHEN ISNULL(nc.tasa, 0) = 0 THEN 1 ELSE nc.tasa END AS tasa) AS t
        ),
        det607 AS (
            SELECT  rnccli               = LEFT(f.rnc, 15),                                         -- [C]
                    tipreg               = CASE LEN(f.rnc) WHEN 9 THEN 1 WHEN 11 THEN 2 ELSE 0 END, -- [I] tipo id DGII; 0 = consumidor final sin id
                    fecfac               = f.fecfac,                                                -- [C]
                    ncfreg               = LEFT(f.ncfreg, 19),                                      -- [C]
                    ncfmod               = LEFT(f.ncfmod, 19),                                      -- [C] solo N/C
                    monitb               = ROUND(f.itbis * f.tasa, 2),                              -- [C]
                    monfac               = ROUND(f.base * f.tasa, 2),                               -- [I] DGII "Monto facturado" = sin ITBIS
                    ordreg               = ROW_NUMBER() OVER (ORDER BY f.fecfac, f.ncfreg),         -- [I]
                    numref               = LEFT(f.numref, 10),                                      -- [C]
                    tiptra               = f.tiptra,                                                -- [I] semantica legacy desconocida
                    nomcli               = f.nomcli,                                                -- [C]
                    tipo_ingreso         = '01',                                                    -- [I] ingresos por operaciones
                    fecha_retencion      = CASE WHEN f.itbis_ret + f.isr_ret > 0 THEN f.fecfac END, -- [I]
                    itbis_retenido       = ROUND(f.itbis_ret * f.tasa, 2),
                    itbis_percibido      = CAST(0 AS numeric(18,2)),
                    retencion_renta      = ROUND(f.isr_ret * f.tasa, 2),
                    isr_percibido        = CAST(0 AS numeric(18,2)),
                    selectivo_consumo    = CAST(0 AS numeric(18,2)),
                    otros_impuestos_tasa = CAST(0 AS numeric(18,2)),
                    propina_ley          = ROUND(f.propina * f.tasa, 2),
                    /* Formas de pago: contado = desglose de la factura; el efectivo se calcula como el
                       residuo, para absorber la devuelta (totefe - devuelta cuadra 2354/2355 en jun-2026) [I] */
                    venta_efectivo       = ROUND(CASE WHEN f.tipfac = 0 AND f.total - (f.pag_tarjeta + f.pag_cheque + f.pag_bonos + f.pag_otras) > 0
                                                      THEN f.total - (f.pag_tarjeta + f.pag_cheque + f.pag_bonos + f.pag_otras) ELSE 0 END * f.tasa, 2),
                    venta_cheque         = ROUND(CASE WHEN f.tipfac = 0 THEN f.pag_cheque  ELSE 0 END * f.tasa, 2),
                    venta_tarjeta        = ROUND(CASE WHEN f.tipfac = 0 THEN f.pag_tarjeta ELSE 0 END * f.tasa, 2),
                    venta_credito        = ROUND(CASE WHEN f.tipfac = 1 THEN f.total       ELSE 0 END * f.tasa, 2),
                    venta_bonos          = ROUND(CASE WHEN f.tipfac = 0 THEN f.pag_bonos   ELSE 0 END * f.tasa, 2),
                    venta_permuta        = CAST(0 AS numeric(18,2)),
                    venta_otras_formas   = ROUND(CASE WHEN f.tipfac = 0 THEN f.pag_otras   ELSE 0 END * f.tasa, 2)
            FROM    fuentes AS f
        )
        SELECT * FROM det607 ORDER BY ordreg;
        """";

    internal const string Sql606 = """"
        /* ===================================== 606 ========================================= */
        DECLARE @HastaExcl datetime = DATEADD(day, 1, @Hasta);

        WITH pagos AS (
            /* Pagos a suplidor (cxpdbfdetpagos -> cxpdbfpagos), vigentes hasta el cierre del periodo   [C tablas; I uso] */
            SELECT  dp.numreg,
                    MAX(p.fecpag)                                                     AS fecpag,
                    MAX(CASE WHEN p.totefe > 0 THEN 1 ELSE 0 END)                     AS f_efe,
                    MAX(CASE WHEN p.totche > 0 OR p.tottra > 0 THEN 1 ELSE 0 END)     AS f_che,
                    MAX(CASE WHEN p.tottar > 0 THEN 1 ELSE 0 END)                     AS f_tar
            FROM    dbo.cxpdbfdetpagos AS dp
            INNER JOIN dbo.cxpdbfpagos AS p ON p.numpag = dp.numpag AND p.nulo = 0
            WHERE   p.fecpag < @HastaExcl
            GROUP BY dp.numreg
        ),
        fuentes AS (
            /* A. Facturas de suplidor en CxP con NCF. tipreg 1 = compras de inventario (espejo creado
                  por pa_Inv_compras, numreg = numfac; todas las compras 2026 son a credito y estan
                  espejadas, 0 sin espejo), tipreg 2 = factura CxP (pa_cxp_registros_facturas)     [C]
                  Incluye NCF de proveedor informal B11/E41 autogenerados (ncfinf = 1).            [C] */
            SELECT  r.tipreg                                  AS tipreg,      -- [I] origen: 1 compras, 2 CxP
                    CASE WHEN r.tipreg = 1 THEN 'COMPRAS' ELSE 'CXP' END AS tipo,
                    r.numreg                                  AS numdoc,
                    r.refreg                                  AS reffac,
                    r.fecreg                                  AS fecfac,
                    LTRIM(RTRIM(r.ncfreg))                    AS ncfreg,
                    CAST('' AS varchar(19))                   AS commod,
                    r.codgas                                  AS tipobs,      -- [C] = cxpdbfgastos.codgas (1-11)
                    r.codsup,
                    t.tasa,
                    /* Montos: totreg = servicios + bienes + ISC + otros + propina + ITBIS             [C datos 2025-26].
                       tipreg 1 guarda bienes_gravado = Totfac (con ITBIS), por eso se usa totreg - totitb   [C] */
                    CASE WHEN r.tipreg = 1 OR x.desglose = 0 THEN 0
                         ELSE r.servicio_gravado + r.servicio_exento END                     AS montoser,
                    CASE WHEN r.tipreg = 1 OR x.desglose = 0 THEN r.totreg - r.totitb
                         ELSE r.bienes_gravado + r.bienes_exento END                         AS montobie,
                    CASE WHEN r.tipreg = 1 THEN 0 ELSE r.servicio_isc + r.bienes_isc END         AS isc,
                    CASE WHEN r.tipreg = 1 THEN 0 ELSE r.servicio_otros + r.bienes_otros END     AS otros,
                    CASE WHEN r.tipreg = 1 THEN 0 ELSE r.servicio_propina + r.bienes_propina END AS propina,
                    r.totitb                                  AS itbis,
                    ISNULL(r.totretitb, 0)                    AS itbret,      -- [C]
                    ISNULL(r.totretisr, 0)                    AS isrret,      -- [C]
                    ISNULL(r.codtipret, 0)                    AS codtipret,   -- [C] ncfdbftiposretencion
                    ISNULL(r.itbiscosto, 0)                   AS f_costo,     -- [C] flag; [I] uso
                    ISNULL(r.itbis_proporcionalidad, 0)       AS f_prop,      -- [C] flag; [I] uso
                    CAST(NULL AS int)                         AS forpag_fijo
            FROM    dbo.cxpdbfregistros AS r
            CROSS APPLY (SELECT CASE WHEN ISNULL(r.tasa, 0) = 0 THEN 1 ELSE r.tasa END AS tasa,
                                CASE WHEN r.servicio_gravado + r.servicio_exento + r.bienes_gravado + r.bienes_exento
                                        + r.servicio_isc + r.bienes_isc + r.servicio_otros + r.bienes_otros
                                        + r.servicio_propina + r.bienes_propina = 0 THEN 0 ELSE 1 END AS desglose) AS x
            CROSS APPLY (SELECT x.tasa) AS t
            WHERE   r.nulo = 0
              AND   LTRIM(RTRIM(ISNULL(r.ncfreg, ''))) <> ''
              AND   r.fecreg >= @Desde AND r.fecreg < @HastaExcl

            UNION ALL
            /* B. Notas de credito de suplidor con NCF (E34/B04) -> commod = NCF de la factura afectada  [C tablas; I inclusion] */
            SELECT  3, 'NOTA CREDITO SUPLIDOR', d.numreg, d.refreg, d.fecreg, LTRIM(RTRIM(d.ncf)),
                    ISNULL(fa.ncfreg, ''),
                    ISNULL(fa.codgas, s.codgas),                                  -- [I] gasto de la factura afectada / del suplidor
                    d.codsup, t.tasa,
                    0, d.totimp, 0, 0, 0,                                         -- [I] todo como bienes; totimp = totreg - totitb (72/72)
                    d.totitb, 0, 0, 0, 0, 0,
                    6                                                             -- [P] forma de pago 06 = nota de credito
            FROM    dbo.cxpdbfdebcre AS d
            LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = d.codsup
            OUTER APPLY (SELECT TOP 1 LTRIM(RTRIM(r.ncfreg)) AS ncfreg, r.codgas
                         FROM dbo.cxpdbfdetdebcre AS dd
                         INNER JOIN dbo.cxpdbfregistros AS r ON r.numreg = dd.numfac
                         WHERE dd.numreg = d.numreg
                         ORDER BY dd.numfac) AS fa
            CROSS APPLY (SELECT CASE WHEN ISNULL(d.tasa, 0) = 0 THEN 1 ELSE d.tasa END AS tasa) AS t
            WHERE   d.nulo = 0
              AND   LTRIM(RTRIM(ISNULL(d.ncf, ''))) <> ''
              AND   d.fecreg >= @Desde AND d.fecreg < @HastaExcl

            UNION ALL
            /* C. Caja chica con NCF (0 filas desde 2026; se incluye por completitud)               [I] */
            SELECT  4, 'CAJA CHICA', k.numreg, k.refreg, k.fecreg, LTRIM(RTRIM(k.ncfreg)), '',
                    k.codgas, k.codsup, 1,
                    k.servicio_gravado + k.servicio_exento,
                    CASE WHEN k.servicio_gravado + k.servicio_exento + k.bienes_gravado + k.bienes_exento = 0
                         THEN k.monimp ELSE k.bienes_gravado + k.bienes_exento END,
                    k.servicio_isc + k.bienes_isc, k.servicio_otros + k.bienes_otros, k.servicio_propina + k.bienes_propina,
                    k.totitb, ISNULL(k.totretitb, 0), ISNULL(k.totretisr, 0), ISNULL(k.tipo_retencion, 0),
                    0, ISNULL(k.itbis_proporcionalidad, 0),
                    1                                                             -- [I] caja chica = efectivo
            FROM    dbo.cajdbfregistros AS k
            WHERE   k.nulo = 0
              AND   LTRIM(RTRIM(ISNULL(k.ncfreg, ''))) <> ''
              AND   k.fecreg >= @Desde AND k.fecreg < @HastaExcl
        ),
        det606 AS (
            SELECT  rncsup      = LEFT(rnc.v, 11),                                                   -- [C] cxpdbfsuplidor (por empresa, no esta en Duke_Comun)
                    tipfac      = CASE LEN(rnc.v) WHEN 9 THEN 1 WHEN 11 THEN 2 ELSE 0 END,           -- [I] tipo id DGII
                    fecfac      = f.fecfac,
                    monfac      = ROUND((f.montoser + f.montobie) * f.tasa, 2),                      -- [I] DGII total facturado = servicios + bienes
                    monitb      = ROUND(f.itbis * f.tasa, 2),                                        -- [C]
                    ordreg      = ROW_NUMBER() OVER (ORDER BY f.fecfac, f.ncfreg),
                    tipobs      = f.tipobs,                                                          -- [C]
                    ncfreg      = LEFT(f.ncfreg, 19),
                    fecpag      = ISNULL(pg.fecpag, CAST('19000101' AS datetime)),                   -- [I] 1900-01-01 = vacio (columna NOT NULL)
                    itbret      = ROUND(f.itbret * f.tasa, 2),
                    commod      = LEFT(f.commod, 19),
                    numdoc      = LEFT(f.numdoc, 10),
                    reffac      = LEFT(LTRIM(RTRIM(f.reffac)), 15),
                    tipreg      = f.tipreg,                                                          -- [I]
                    nomsup      = LEFT(LTRIM(RTRIM(ISNULL(s.nomsup, ''))), 70),
                    isrret      = ROUND(f.isrret * f.tasa, 2),
                    totret      = ROUND((f.itbret + f.isrret) * f.tasa, 2),
                    tipo        = f.tipo,                                                            -- [I]
                    forpag      = COALESCE(f.forpag_fijo,
                                           CASE WHEN pg.numreg IS NULL THEN 4                        -- 04 compra a credito
                                                WHEN pg.f_efe + pg.f_che + pg.f_tar > 1 THEN 7       -- 07 mixto
                                                WHEN pg.f_efe = 1 THEN 1
                                                WHEN pg.f_che = 1 THEN 2
                                                WHEN pg.f_tar = 1 THEN 3
                                                ELSE 4 END),                                         -- [I]
                    monpro      = ROUND(f.propina * f.tasa, 2),
                    monotros    = ROUND(f.otros * f.tasa, 2),
                    monimpsel   = ROUND(f.isc * f.tasa, 2),
                    monisrper   = CAST(0 AS numeric(12,2)),
                    codtipret   = f.codtipret,
                    monitbcom   = CAST(0 AS numeric(12,2)),                                          -- [I] ITBIS percibido
                    monitbade   = ROUND((f.itbis - CASE WHEN f.f_costo = 1 OR f.f_prop = 1 THEN f.itbis ELSE 0 END) * f.tasa, 2), -- [I]
                    monitbcos   = ROUND(CASE WHEN f.f_costo = 1 THEN f.itbis ELSE 0 END * f.tasa, 2),
                    monitbpro   = ROUND(CASE WHEN f.f_costo = 0 AND f.f_prop = 1 THEN f.itbis ELSE 0 END * f.tasa, 2),
                    montobie    = ROUND(f.montobie * f.tasa, 2),
                    montoser    = ROUND(f.montoser * f.tasa, 2),
                    itbis_proporcionalidad = f.f_prop
            FROM    fuentes AS f
            LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = f.codsup
            LEFT JOIN pagos AS pg ON pg.numreg = f.numdoc AND f.tipreg IN (1, 2)
            CROSS APPLY (SELECT REPLACE(REPLACE(LTRIM(RTRIM(ISNULL(s.rncsup, ''))), '-', ''), ' ', '') AS v) AS rnc
        )
        SELECT * FROM det606 ORDER BY ordreg;
        """";

    internal const string Sql608 = """"
        /* ===================================== 608 ========================================= */
        /* Regla: comprobantes anulados cuya fecha de anulacion (feccan) cae en el periodo        [I DGII]
           gendbfncf_saltos (ncf, usado) no tiene fecha -> no se puede ubicar en un periodo; excluido [C] */
        DECLARE @HastaExcl datetime = DATEADD(day, 1, @Hasta);

        WITH fuentes AS (
            /* A. Facturas de venta anuladas: pa_inv_factura_cancelacion pone nulo = 1, feccan, notcan,
                  usucan, codanu                                                                 [C] */
            SELECT  v.fecfac, LTRIM(RTRIM(v.ncffac)) AS ncfreg, v.numfac, ISNULL(v.codanu, 0) AS codtip,
                    ISNULL(v.notcan, '') AS notcan, v.feccan
            FROM    dbo.invdbfventas AS v
            WHERE   v.nulo = 1 AND LTRIM(RTRIM(ISNULL(v.ncffac, ''))) <> ''
              AND   v.feccan >= @Desde AND v.feccan < @HastaExcl
            UNION ALL
            /* B. Devoluciones de venta anuladas con NCF (no tienen codigo de anulacion)            [C cols; I codigo] */
            SELECT  d.fecdev, LTRIM(RTRIM(d.ncfdev)), d.numdev, 0, ISNULL(d.notcan, ''), d.feccan
            FROM    dbo.invdbfdevventas AS d
            WHERE   d.nulo = 1 AND LTRIM(RTRIM(ISNULL(d.ncfdev, ''))) <> ''
              AND   d.feccan >= @Desde AND d.feccan < @HastaExcl
            UNION ALL
            /* C. Notas CxC anuladas con NCF propio (tipcre = 1; tipcre 0 = espejo de devolucion)  [C] */
            SELECT  n.fecreg, LTRIM(RTRIM(n.ncfreg)), n.numreg, 0, ISNULL(n.notcan, ''), n.feccan
            FROM    dbo.cxcdbfdebcre AS n
            WHERE   n.nulo = 1 AND n.tipcre = 1 AND LTRIM(RTRIM(ISNULL(n.ncfreg, ''))) <> ''
              AND   n.feccan >= @Desde AND n.feccan < @HastaExcl
            UNION ALL
            /* D. Registros CxC manuales anulados (tipreg = 1; tipreg 2 = espejo de factura)       [C] */
            SELECT  r.fecreg, LTRIM(RTRIM(r.ncfreg)), r.numreg, ISNULL(r.codanu, 0), ISNULL(r.notcan, ''), r.feccan
            FROM    dbo.cxcdbfregistros AS r
            WHERE   r.nulo = 1 AND r.tipreg = 1 AND LTRIM(RTRIM(ISNULL(r.ncfreg, ''))) <> ''
              AND   r.feccan >= @Desde AND r.feccan < @HastaExcl
            UNION ALL
            /* E. Comprobantes emitidos por la empresa en CxP (informal 11/41, exterior 17/47) anulados [I] */
            SELECT  p.fecreg, LTRIM(RTRIM(p.ncfreg)), p.numreg, 0, ISNULL(p.notcan, ''), p.feccan
            FROM    dbo.cxpdbfregistros AS p
            WHERE   p.nulo = 1 AND LTRIM(RTRIM(ISNULL(p.ncfreg, ''))) <> ''
              AND   (p.ncfinf = 1 OR SUBSTRING(LTRIM(p.ncfreg), 2, 2) IN ('11', '17', '41', '47'))
              AND   p.feccan >= @Desde AND p.feccan < @HastaExcl
        ),
        det608 AS (
            SELECT  fecfac = f.fecfac,                                                               -- [C] fecha del comprobante
                    ncfreg = LEFT(f.ncfreg, 19),
                    ordreg = ROW_NUMBER() OVER (ORDER BY f.fecfac, f.ncfreg),
                    numfac = LEFT(f.numfac, 10),
                    CodTip = f.codtip,                     -- [C] Duke_Comun.dbo.invdbfanulacion (1-11); hay codanu fuera de catalogo (21,22,33,74) [C datos]
                    nomncf = LEFT(ISNULL(te.descripcion, ISNULL(tb.descripcion, '')), 50),           -- [I] descripcion del tipo de NCF
                    notcan = LEFT(f.notcan, 200),
                    Feccan = f.feccan
            FROM    fuentes AS f
            OUTER APPLY (SELECT TOP 1 e.descripcion FROM dbo.ncfdbfencf_tipos AS e
                         WHERE LEFT(f.ncfreg, 1) = 'E' AND e.tipo_NCF = SUBSTRING(f.ncfreg, 2, 2)) AS te
            OUTER APPLY (SELECT TOP 1 g.descripcion FROM dbo.gendbfncf AS g
                         WHERE LEFT(f.ncfreg, 1) <> 'E' AND g.tipo_ncf = SUBSTRING(f.ncfreg, 2, 2)) AS tb
        )
        SELECT * FROM det608 ORDER BY ordreg;
        """";
}
