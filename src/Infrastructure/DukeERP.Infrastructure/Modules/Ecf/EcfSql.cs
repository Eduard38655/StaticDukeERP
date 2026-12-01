namespace DukeERP.Infrastructure.Modules.Ecf;

/// <summary>
/// SQL de solo lectura del módulo e-CF. La consulta de documentos replica las ramas de pa_ncf_Consulta_Estatus
/// (mismos filtros y columnas) con paginación y un código de origen; los datos maestros se califican a Duke_Comun.
/// </summary>
internal static class EcfSql
{
    /// <summary>Unión de pa_ncf_Consulta_Estatus. Parámetros: @Desde/@Hasta (nullable), @Documento (nullable), @Origen (nullable).</summary>
    public const string Documentos = """
        WITH Docs AS (
            SELECT 'ventas' AS Origen, RTRIM(ven.numfac) AS Documento, ven.fecfac AS Fecha, RTRIM(ven.ncffac) AS Ncf,
                CONVERT(VARCHAR(15), REPLACE(ven.rnccli, '-', '')) COLLATE DATABASE_DEFAULT AS Rnc, ven.nomcli COLLATE DATABASE_DEFAULT AS Nombre,
                mon.abrmon COLLATE DATABASE_DEFAULT AS Moneda,
                ven.totfac * CASE WHEN ISNULL(ven.tasa, 0) = 0 THEN 1 ELSE ven.tasa END AS Total,
                ISNULL(ven.encf_estatus, '') AS Estatus, ISNULL(ven.encf_trackid, '') AS TrackId,
                ISNULL(ven.encf_codigo_seguridad, '') AS CodigoSeguridad, ven.nulo AS Nulo
            FROM dbo.invdbfventas AS ven
                INNER JOIN dbo.view_invdbfmonedas AS mon ON ven.moneda = mon.codmon
            WHERE ven.ncffac LIKE 'E%' AND (@Origen IS NULL OR @Origen = 'ventas')
                AND (@Desde IS NULL OR ven.fecfac >= @Desde) AND (@Hasta IS NULL OR ven.fecfac < @Hasta)
                AND (@Documento IS NULL OR ven.numfac = @Documento)
            UNION ALL
            SELECT 'devoluciones', RTRIM(dev.numdev), dev.fecdev, RTRIM(dev.ncfdev),
                CONVERT(VARCHAR(15), REPLACE(dev.rnccli, '-', '')) COLLATE DATABASE_DEFAULT, dev.nomcli COLLATE DATABASE_DEFAULT,
                mon.abrmon COLLATE DATABASE_DEFAULT,
                dev.totdev * CASE WHEN ISNULL(dev.tasa, 0) = 0 THEN 1 ELSE dev.tasa END,
                ISNULL(dev.encf_estatus, ''), ISNULL(dev.encf_trackid, ''), ISNULL(dev.encf_codigo_seguridad, ''), dev.nulo
            FROM dbo.invdbfdevventas AS dev
                INNER JOIN dbo.view_invdbfmonedas AS mon ON dev.moneda = mon.codmon
            WHERE dev.ncfdev LIKE 'E%' AND (@Origen IS NULL OR @Origen = 'devoluciones')
                AND (@Desde IS NULL OR dev.fecdev >= @Desde) AND (@Hasta IS NULL OR dev.fecdev < @Hasta)
                AND (@Documento IS NULL OR dev.numdev = @Documento)
            UNION ALL
            SELECT 'facturas-cxc', RTRIM(reg.numreg), reg.fecreg, RTRIM(reg.ncfreg),
                CONVERT(VARCHAR(15), REPLACE(cli.rnccli, '-', '')) COLLATE DATABASE_DEFAULT, cli.nomcli COLLATE DATABASE_DEFAULT,
                mon.abrmon COLLATE DATABASE_DEFAULT,
                reg.totreg * CASE WHEN ISNULL(reg.tasa, 0) = 0 THEN 1 ELSE reg.tasa END,
                ISNULL(reg.encf_estatus, ''), ISNULL(reg.encf_trackid, ''), ISNULL(reg.encf_codigo_seguridad, ''), reg.nulo
            FROM dbo.cxcdbfregistros AS reg
                INNER JOIN dbo.view_invdbfmonedas AS mon ON reg.moneda = mon.codmon
                INNER JOIN dbo.view_cxcdbfclientes AS cli ON reg.codcli = cli.codcli
            WHERE reg.ncfreg LIKE 'E%' AND reg.tipreg = 1 AND (@Origen IS NULL OR @Origen = 'facturas-cxc')
                AND (@Desde IS NULL OR reg.fecreg >= @Desde) AND (@Hasta IS NULL OR reg.fecreg < @Hasta)
                AND (@Documento IS NULL OR reg.numreg = @Documento)
            UNION ALL
            SELECT 'compras', RTRIM(com.numfac), com.fecfac, RTRIM(com.ncffac),
                CONVERT(VARCHAR(15), REPLACE(sup.rncsup, '-', '')) COLLATE DATABASE_DEFAULT, sup.nomsup COLLATE DATABASE_DEFAULT,
                mon.abrmon COLLATE DATABASE_DEFAULT,
                com.totfac * CASE WHEN ISNULL(com.tasa, 0) = 0 THEN 1 ELSE com.tasa END,
                ISNULL(com.encf_estatus, ''), ISNULL(com.encf_trackid, ''), ISNULL(com.encf_codigo_seguridad, ''), com.nulo
            FROM dbo.invdbfcompras AS com
                INNER JOIN dbo.view_invdbfmonedas AS mon ON com.moneda = mon.codmon
                INNER JOIN dbo.cxpdbfsuplidor AS sup ON com.codsup = sup.codsup
            WHERE com.ncffac LIKE 'E41%' AND (@Origen IS NULL OR @Origen = 'compras')
                AND (@Desde IS NULL OR com.fecfac >= @Desde) AND (@Hasta IS NULL OR com.fecfac < @Hasta)
                AND (@Documento IS NULL OR com.numfac = @Documento)
            UNION ALL
            SELECT 'notas-debito', RTRIM(cre.numreg), cre.fecreg, RTRIM(cre.ncfreg),
                CONVERT(VARCHAR(15), REPLACE(cli.rnccli, '-', '')) COLLATE DATABASE_DEFAULT, cli.nomcli COLLATE DATABASE_DEFAULT,
                mon.abrmon COLLATE DATABASE_DEFAULT,
                cre.totreg * CASE WHEN ISNULL(cre.tasa, 0) = 0 THEN 1 ELSE cre.tasa END,
                ISNULL(cre.encf_estatus, ''), ISNULL(cre.encf_trackid, ''), ISNULL(cre.encf_codigo_seguridad, ''), cre.nulo
            FROM dbo.cxcdbfdebcre AS cre
                INNER JOIN dbo.view_invdbfmonedas AS mon ON cre.moneda = mon.codmon
                INNER JOIN dbo.view_cxcdbfclientes AS cli ON cre.codcli = cli.codcli
            WHERE cre.ncfreg LIKE 'E33%' AND cre.tipreg = 1 AND (@Origen IS NULL OR @Origen = 'notas-debito')
                AND (@Desde IS NULL OR cre.fecreg >= @Desde) AND (@Hasta IS NULL OR cre.fecreg < @Hasta)
                AND (@Documento IS NULL OR cre.numreg = @Documento)
            UNION ALL
            SELECT 'notas-credito', RTRIM(cre.numreg), cre.fecreg, RTRIM(cre.ncfreg),
                CONVERT(VARCHAR(15), REPLACE(cli.rnccli, '-', '')) COLLATE DATABASE_DEFAULT, cli.nomcli COLLATE DATABASE_DEFAULT,
                mon.abrmon COLLATE DATABASE_DEFAULT,
                cre.totreg * CASE WHEN ISNULL(cre.tasa, 0) = 0 THEN 1 ELSE cre.tasa END,
                ISNULL(cre.encf_estatus, ''), ISNULL(cre.encf_trackid, ''), ISNULL(cre.encf_codigo_seguridad, ''), cre.nulo
            FROM dbo.cxcdbfdebcre AS cre
                INNER JOIN dbo.view_invdbfmonedas AS mon ON cre.moneda = mon.codmon
                INNER JOIN dbo.view_cxcdbfclientes AS cli ON cre.codcli = cli.codcli
            WHERE cre.ncfreg LIKE 'E34%' AND cre.tipreg = 2 AND cre.tipcre = 1 AND (@Origen IS NULL OR @Origen = 'notas-credito')
                AND (@Desde IS NULL OR cre.fecreg >= @Desde) AND (@Hasta IS NULL OR cre.fecreg < @Hasta)
                AND (@Documento IS NULL OR cre.numreg = @Documento)
            UNION ALL
            SELECT 'gastos-menores', RTRIM(caj.numreg), caj.fecreg, RTRIM(caj.ncfreg),
                CONVERT(VARCHAR(15), REPLACE(sup.rncsup, '-', '')) COLLATE DATABASE_DEFAULT, sup.nomsup COLLATE DATABASE_DEFAULT,
                'RD$', caj.totreg,
                ISNULL(caj.encf_estatus, ''), ISNULL(caj.encf_trackid, ''), ISNULL(caj.encf_codigo_seguridad, ''), caj.nulo
            FROM dbo.cajdbfregistros AS caj
                INNER JOIN dbo.cxpdbfsuplidor AS sup ON caj.codsup = sup.codsup
            WHERE caj.ncfreg LIKE 'E43%' AND (@Origen IS NULL OR @Origen = 'gastos-menores')
                AND (@Desde IS NULL OR caj.fecreg >= @Desde) AND (@Hasta IS NULL OR caj.fecreg < @Hasta)
                AND (@Documento IS NULL OR caj.numreg = @Documento)
            UNION ALL
            SELECT 'facturas-cxp', RTRIM(reg.numreg), reg.fecreg, RTRIM(reg.ncfreg),
                CONVERT(VARCHAR(15), REPLACE(sup.rncsup, '-', '')) COLLATE DATABASE_DEFAULT, sup.nomsup COLLATE DATABASE_DEFAULT,
                mon.abrmon COLLATE DATABASE_DEFAULT,
                reg.totreg * CASE WHEN ISNULL(reg.tasa, 0) = 0 THEN 1 ELSE reg.tasa END,
                ISNULL(reg.encf_estatus, ''), ISNULL(reg.encf_trackid, ''), ISNULL(reg.encf_codigo_seguridad, ''), reg.nulo
            FROM dbo.cxpdbfregistros AS reg
                INNER JOIN dbo.view_invdbfmonedas AS mon ON reg.moneda = mon.codmon
                INNER JOIN dbo.cxpdbfsuplidor AS sup ON reg.codsup = sup.codsup
            WHERE reg.ncfreg LIKE 'E%' AND reg.tipreg = 0 AND (@Origen IS NULL OR @Origen = 'facturas-cxp')
                AND (@Desde IS NULL OR reg.fecreg >= @Desde) AND (@Hasta IS NULL OR reg.fecreg < @Hasta)
                AND (@Documento IS NULL OR reg.numreg = @Documento)
        )
        """;

    private const string NuevaLinea = "\r\n";

    public const string Filtro = """
        WHERE (@Ncf IS NULL OR Docs.Ncf = @Ncf)
            AND (@Tipo IS NULL OR Docs.Ncf LIKE 'E' + @Tipo + '%')
            AND (@Estatus IS NULL OR Docs.Estatus = CASE WHEN @Estatus = 'En blanco' THEN '' ELSE @Estatus END)
        """;

    public const string Pagina = Documentos + """

        SELECT Origen, Documento, Fecha, Ncf, ISNULL(Rnc, '') AS Rnc, ISNULL(Nombre, '') AS Nombre, ISNULL(Moneda, '') AS Moneda,
            Total, Estatus, TrackId, CodigoSeguridad, Nulo
        FROM Docs
        """ + NuevaLinea + Filtro + NuevaLinea + """

        ORDER BY Fecha, Ncf
        OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
        OPTION (RECOMPILE);
        """;

    public const string Conteo = Documentos + """

        SELECT COUNT(*) FROM Docs
        """ + NuevaLinea + Filtro + NuevaLinea + """

        OPTION (RECOMPILE);
        """;

    public const string Emisor = """
        SELECT TOP (1) RTRIM(e.rncemp) AS Rnc, RTRIM(COALESCE(NULLIF(RTRIM(e.razon_social), '') COLLATE DATABASE_DEFAULT, e.nomemp COLLATE DATABASE_DEFAULT)) AS RazonSocial,
            RTRIM(e.diremp) AS Direccion, RTRIM(e.telefono_emisor) AS Telefono1, RTRIM(e.telefono_emisor2) AS Telefono2,
            RTRIM(e.emaemp) AS Correo, RTRIM(r.desreg) AS Zona
        FROM Duke_Comun.dbo.invdbfempresas AS e
            LEFT JOIN Duke_Comun.dbo.cxcdbfregiones AS r ON r.codreg = e.codigo_region
        WHERE e.codemp = 1;
        """;

    public const string Ventas = """
        SELECT RTRIM(v.numfac) AS Documento, RTRIM(v.ncffac) AS Ncf, v.fecfac AS Fecha, v.Fec_Ven_Ncf AS VenceNcf,
            CAST(CASE WHEN v.tipfac = 1 THEN 1 ELSE 0 END AS bit) AS Credito, v.venfac AS FechaLimite, RTRIM(c.descon) AS Termino,
            CAST(v.codven AS varchar(10)) AS Vendedor, CAST(v.codcli AS varchar(10)) AS CodigoCliente, RTRIM(v.nomcli) AS Nombre,
            RTRIM(v.rnccli) AS Rnc, RTRIM(v.dircli) AS Direccion, RTRIM(cli.repcli) AS Contacto,
            v.totgra AS Gravado, v.totexe AS Exento, v.totitb AS Itbis, v.totfac AS Total,
            v.totefe AS Efectivo, v.totche AS Cheque, v.tottar AS Tarjeta,
            ISNULL(v.Totalitbisretenido, 0) AS ItbisRetenido, ISNULL(v.Totalisrretenido, 0) AS IsrRetenido,
            v.nulo AS Nulo, ISNULL(v.encf_estatus, '') AS Estatus, ISNULL(v.encf_trackid, '') AS TrackId, RTRIM(v.notPag) AS NotaPago
        FROM dbo.invdbfventas AS v
            LEFT JOIN Duke_Comun.dbo.cxcdbfcondiciones AS c ON c.CodCon = v.codcon
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes AS cli ON cli.codcli = v.codcli
        WHERE v.numfac = @Documento AND v.ncffac LIKE 'E%';

        SELECT ROW_NUMBER() OVER (ORDER BY d.numord, d.codpro) AS Linea, CAST(d.codpro AS varchar(20)) AS Codigo,
            RTRIM(COALESCE(NULLIF(RTRIM(d.despro), '') COLLATE DATABASE_DEFAULT, p.despro COLLATE DATABASE_DEFAULT)) AS Nombre, ISNULL(p.tippro, 1) AS TipoProducto,
            d.canven AS Cantidad, d.coduni AS Unidad, d.preven AS Precio, ISNULL(d.pordes, 0) AS PorcentajeDescuento,
            d.monimp AS Importe, d.monitb AS Itbis, ISNULL(d.tasitb, 0) AS Tasa,
            ISNULL(d.Montoitbisretenido, 0) AS ItbisRetenido, ISNULL(d.Montoisrretenido, 0) AS IsrRetenido
        FROM dbo.invdbfdetventas AS d
            LEFT JOIN Duke_Comun.dbo.invdbfproductos AS p ON p.codpro = d.codpro
        WHERE d.numfac = @Documento
        ORDER BY d.numord, d.codpro;
        """;

    public const string Devoluciones = """
        SELECT RTRIM(d.numdev) AS Documento, RTRIM(d.ncfdev) AS Ncf, d.fecdev AS Fecha, d.Fec_Ven_Ncf AS VenceNcf,
            CAST(CASE WHEN d.tipfac = 1 THEN 1 ELSE 0 END AS bit) AS Credito, orig.venfac AS FechaLimite, CAST(NULL AS varchar(20)) AS Termino,
            CAST(d.codven AS varchar(10)) AS Vendedor, CAST(d.codcli AS varchar(10)) AS CodigoCliente, RTRIM(d.nomcli) AS Nombre,
            RTRIM(d.rnccli) AS Rnc, RTRIM(cli.dircli) AS Direccion, RTRIM(cli.repcli) AS Contacto,
            d.totgra AS Gravado, d.totexe AS Exento, d.totitb AS Itbis, d.totdev AS Total,
            CAST(0 AS decimal(18, 2)) AS Efectivo, CAST(0 AS decimal(18, 2)) AS Cheque, CAST(0 AS decimal(18, 2)) AS Tarjeta,
            CAST(0 AS decimal(18, 2)) AS ItbisRetenido, CAST(0 AS decimal(18, 2)) AS IsrRetenido,
            d.nulo AS Nulo, ISNULL(d.encf_estatus, '') AS Estatus, ISNULL(d.encf_trackid, '') AS TrackId,
            RTRIM(d.ncfmod) AS NcfModificado, RTRIM(d.notdev) AS Razon, orig.fecfac AS FechaModificado, orig.totfac AS TotalModificado
        FROM dbo.invdbfdevventas AS d
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes AS cli ON cli.codcli = d.codcli
            OUTER APPLY (SELECT TOP (1) v.fecfac, v.venfac, v.totfac FROM dbo.invdbfventas AS v WHERE v.ncffac = d.ncfmod) AS orig
        WHERE d.numdev = @Documento AND d.ncfdev LIKE 'E%';

        SELECT ROW_NUMBER() OVER (ORDER BY d.numord, d.codpro) AS Linea, CAST(d.codpro AS varchar(20)) AS Codigo,
            RTRIM(COALESCE(NULLIF(RTRIM(p.despro), '') COLLATE DATABASE_DEFAULT, d.despro COLLATE DATABASE_DEFAULT)) AS Nombre, ISNULL(p.tippro, 1) AS TipoProducto,
            d.candev AS Cantidad, d.coduni AS Unidad, d.predev AS Precio, ISNULL(d.mondes, 0) AS PorcentajeDescuento,
            d.monimp AS Importe, d.monitb AS Itbis, ISNULL(d.Tasitb, 0) AS Tasa,
            CAST(0 AS decimal(18, 2)) AS ItbisRetenido, CAST(0 AS decimal(18, 2)) AS IsrRetenido
        FROM dbo.invdbfdetdevventas AS d
            LEFT JOIN Duke_Comun.dbo.invdbfproductos AS p ON p.codpro = d.codpro
        WHERE d.numdev = @Documento
        ORDER BY d.numord, d.codpro;
        """;

    /// <summary>Notas CxC (E33 débito tipreg 1 / E34 crédito tipreg 2): una sola línea con el concepto.</summary>
    public const string NotasCxc = """
        SELECT RTRIM(n.numreg) AS Documento, RTRIM(n.ncfreg) AS Ncf, n.fecreg AS Fecha, n.Fec_Ven_Ncf AS VenceNcf,
            CAST(1 AS bit) AS Credito, n.fecreg AS FechaLimite, CAST(NULL AS varchar(20)) AS Termino,
            CAST(n.codven AS varchar(10)) AS Vendedor, CAST(n.codcli AS varchar(10)) AS CodigoCliente, RTRIM(cli.nomcli) AS Nombre,
            RTRIM(COALESCE(NULLIF(RTRIM(n.Rnccli), '') COLLATE DATABASE_DEFAULT, cli.rnccli COLLATE DATABASE_DEFAULT)) AS Rnc, RTRIM(cli.dircli) AS Direccion, RTRIM(cli.repcli) AS Contacto,
            n.totgra AS Gravado, n.totexe AS Exento, n.totitb AS Itbis, n.totreg AS Total,
            CAST(0 AS decimal(18, 2)) AS Efectivo, CAST(0 AS decimal(18, 2)) AS Cheque, CAST(0 AS decimal(18, 2)) AS Tarjeta,
            CAST(0 AS decimal(18, 2)) AS ItbisRetenido, CAST(0 AS decimal(18, 2)) AS IsrRetenido,
            n.nulo AS Nulo, ISNULL(n.encf_estatus, '') AS Estatus, ISNULL(n.encf_trackid, '') AS TrackId,
            RTRIM(n.ncffac) AS NcfModificado, RTRIM(n.conreg) AS Razon,
            COALESCE(ov.fecfac, oc.fecreg) AS FechaModificado
        FROM dbo.cxcdbfdebcre AS n
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes AS cli ON cli.codcli = n.codcli
            OUTER APPLY (SELECT TOP (1) v.fecfac FROM dbo.invdbfventas AS v WHERE v.ncffac = n.ncffac) AS ov
            OUTER APPLY (SELECT TOP (1) r.fecreg FROM dbo.cxcdbfregistros AS r WHERE r.ncfreg = n.ncffac) AS oc
        WHERE n.numreg = @Documento AND n.TipReg = @TipReg AND n.ncfreg LIKE @Prefijo;
        """;

    public const string FacturasCxc = """
        SELECT RTRIM(r.numreg) AS Documento, RTRIM(r.ncfreg) AS Ncf, r.fecreg AS Fecha, r.Fec_Ven_Ncf AS VenceNcf,
            CAST(1 AS bit) AS Credito, r.fecven AS FechaLimite, RTRIM(c.descon) AS Termino,
            CAST(r.codven AS varchar(10)) AS Vendedor, CAST(r.codcli AS varchar(10)) AS CodigoCliente, RTRIM(cli.nomcli) AS Nombre,
            RTRIM(cli.rnccli) AS Rnc, RTRIM(cli.dircli) AS Direccion, RTRIM(cli.repcli) AS Contacto,
            ISNULL(r.totgra, 0) AS Gravado, CASE WHEN r.totreg - ISNULL(r.totgra, 0) - r.totitb > 0 THEN r.totreg - ISNULL(r.totgra, 0) - r.totitb ELSE 0 END AS Exento,
            r.totitb AS Itbis, r.totreg AS Total,
            CAST(0 AS decimal(18, 2)) AS Efectivo, CAST(0 AS decimal(18, 2)) AS Cheque, CAST(0 AS decimal(18, 2)) AS Tarjeta,
            ISNULL(r.Totalitbisretenido, 0) AS ItbisRetenido, ISNULL(r.Totalisrretenido, 0) AS IsrRetenido,
            r.nulo AS Nulo, ISNULL(r.encf_estatus, '') AS Estatus, ISNULL(r.encf_trackid, '') AS TrackId,
            RTRIM(r.notre1) AS Razon
        FROM dbo.cxcdbfregistros AS r
            LEFT JOIN Duke_Comun.dbo.cxcdbfcondiciones AS c ON c.CodCon = r.codcon
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes AS cli ON cli.codcli = r.codcli
        WHERE r.numreg = @Documento AND r.tipreg = 1 AND r.ncfreg LIKE 'E%';
        """;

    public const string Compras = """
        SELECT RTRIM(c.numfac) AS Documento, RTRIM(c.ncffac) AS Ncf, c.fecfac AS Fecha, c.Fec_Ven_Ncf AS VenceNcf,
            CAST(CASE WHEN c.tipfac = 1 THEN 1 ELSE 0 END AS bit) AS Credito, c.venfac AS FechaLimite, CAST(NULL AS varchar(20)) AS Termino,
            CAST(NULL AS varchar(10)) AS Vendedor, CAST(c.codsup AS varchar(10)) AS CodigoCliente, RTRIM(s.nomsup) AS Nombre,
            RTRIM(s.rncsup) AS Rnc, RTRIM(s.dirsup) AS Direccion, RTRIM(s.repsup) AS Contacto,
            ISNULL(c.totgra, 0) AS Gravado, ISNULL(c.totexe, 0) AS Exento, c.totitb AS Itbis, c.totfac AS Total,
            CAST(0 AS decimal(18, 2)) AS Efectivo, CAST(0 AS decimal(18, 2)) AS Cheque, CAST(0 AS decimal(18, 2)) AS Tarjeta,
            ISNULL(c.Totalitbisretenido, 0) AS ItbisRetenido, ISNULL(c.Totalisrretenido, 0) AS IsrRetenido,
            c.nulo AS Nulo, ISNULL(c.encf_estatus, '') AS Estatus, ISNULL(c.encf_trackid, '') AS TrackId
        FROM dbo.invdbfcompras AS c
            LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = c.codsup
        WHERE c.numfac = @Documento AND c.ncffac LIKE 'E%';

        SELECT ROW_NUMBER() OVER (ORDER BY d.numord, d.codpro) AS Linea, CAST(d.codpro AS varchar(20)) AS Codigo,
            RTRIM(p.despro) AS Nombre, ISNULL(p.tippro, 1) AS TipoProducto,
            d.cancom AS Cantidad, d.coduni AS Unidad, CASE WHEN d.cancom = 0 THEN 0 ELSE d.monimp / d.cancom END AS Precio,
            CAST(0 AS decimal(18, 2)) AS PorcentajeDescuento, d.monimp AS Importe, d.monitb AS Itbis, ISNULL(d.tasa_itbis, 0) AS Tasa,
            ISNULL(d.Montoitbisretenido, 0) AS ItbisRetenido, ISNULL(d.Montoisrretenido, 0) AS IsrRetenido
        FROM dbo.invdbfdetcompras AS d
            LEFT JOIN Duke_Comun.dbo.invdbfproductos AS p ON p.codpro = d.codpro
        WHERE d.numfac = @Documento
        ORDER BY d.numord, d.codpro;
        """;

    public const string GastosMenores = """
        SELECT RTRIM(g.numreg) AS Documento, RTRIM(g.ncfreg) AS Ncf, g.fecreg AS Fecha, g.Fec_Ven_Ncf AS VenceNcf,
            CAST(0 AS bit) AS Credito, CAST(NULL AS datetime) AS FechaLimite, CAST(NULL AS varchar(20)) AS Termino,
            CAST(NULL AS varchar(10)) AS Vendedor, CAST(g.codsup AS varchar(10)) AS CodigoCliente, RTRIM(s.nomsup) AS Nombre,
            RTRIM(s.rncsup) AS Rnc, RTRIM(s.dirsup) AS Direccion, CAST(NULL AS varchar(10)) AS Contacto,
            CAST(0 AS decimal(18, 2)) AS Gravado, g.totreg AS Exento, CAST(0 AS decimal(18, 2)) AS Itbis, g.totreg AS Total,
            g.totreg AS Efectivo, CAST(0 AS decimal(18, 2)) AS Cheque, CAST(0 AS decimal(18, 2)) AS Tarjeta,
            ISNULL(g.totretitb, 0) AS ItbisRetenido, ISNULL(g.totretisr, 0) AS IsrRetenido,
            g.nulo AS Nulo, ISNULL(g.encf_estatus, '') AS Estatus, ISNULL(g.encf_trackid, '') AS TrackId,
            RTRIM(g.notreg) AS Razon
        FROM dbo.cajdbfregistros AS g
            LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = g.codsup
        WHERE g.numreg = @Documento AND g.ncfreg LIKE 'E%';
        """;

    public const string FacturasCxp = """
        SELECT RTRIM(r.numreg) AS Documento, RTRIM(r.ncfreg) AS Ncf, r.fecreg AS Fecha, r.Fec_Ven_Ncf AS VenceNcf,
            CAST(1 AS bit) AS Credito, r.fecven AS FechaLimite, CAST(NULL AS varchar(20)) AS Termino,
            CAST(NULL AS varchar(10)) AS Vendedor, CAST(r.codsup AS varchar(10)) AS CodigoCliente, RTRIM(s.nomsup) AS Nombre,
            RTRIM(s.rncsup) AS Rnc, RTRIM(s.dirsup) AS Direccion, RTRIM(s.repsup) AS Contacto,
            CASE WHEN r.totreg - r.totitb - ISNULL(r.monexe, 0) > 0 AND r.totitb > 0 THEN r.totreg - r.totitb - ISNULL(r.monexe, 0) ELSE 0 END AS Gravado,
            CASE WHEN r.totitb > 0 THEN ISNULL(r.monexe, 0) ELSE r.totreg END AS Exento,
            r.totitb AS Itbis, r.totreg AS Total,
            CAST(0 AS decimal(18, 2)) AS Efectivo, CAST(0 AS decimal(18, 2)) AS Cheque, CAST(0 AS decimal(18, 2)) AS Tarjeta,
            ISNULL(r.totretitb, 0) AS ItbisRetenido, ISNULL(r.totretisr, 0) AS IsrRetenido,
            r.nulo AS Nulo, ISNULL(r.encf_estatus, '') AS Estatus, ISNULL(r.encf_trackid, '') AS TrackId,
            RTRIM(r.notre1) AS Razon
        FROM dbo.cxpdbfregistros AS r
            LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = r.codsup
        WHERE r.numreg = @Documento AND r.tipreg = 0 AND r.ncfreg LIKE 'E%';
        """;

    public const string Bitacora = """
        SELECT TOP (50) idregistro AS IdRegistro, fecha AS Fecha, fecha_ultima_actualizacion AS FechaUltimaActualizacion,
            Origen, estado AS Estado, ISNULL(trackid, '') AS TrackId, url AS Url, LEFT(mensaje, 1000) AS Mensaje,
            LEFT(error, 1000) AS Error, ISNULL(codigo_seguridad, '') AS CodigoSeguridad, fecha_firma AS FechaFirma,
            fecha_recepcion AS FechaRecepcion, secuencia_utilizada AS SecuenciaUtilizada,
            CAST(CASE WHEN xml IS NULL THEN 0 ELSE 1 END AS bit) AS TieneXml
        FROM dbo.gendbfencf_respuesta
        WHERE encf = @Ncf
        ORDER BY idregistro DESC;
        """;

    public const string XmlLegacy = """
        SELECT TOP (1) CAST(xml AS nvarchar(max))
        FROM dbo.gendbfencf_respuesta
        WHERE encf = @Ncf AND xml IS NOT NULL
        ORDER BY idregistro DESC;
        """;

    /// <summary>Solo valores no secretos (las claves 95033/95036 del certificado nunca se leen).</summary>
    public const string Configuracion = """
        SELECT CAST(numero AS int) AS Numero, CAST(valor1 AS int) AS Valor
        FROM dbo.invdbfconfiguracion
        WHERE numero IN (95039, 95100, 95101, 95309);
        """;
}
