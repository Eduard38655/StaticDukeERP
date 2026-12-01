using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Cxp;
using DukeERP.Domain.Entities;
using Microsoft.Data.SqlClient;

namespace DukeERP.Infrastructure.Modules.Cxp;

public sealed class CxpQueries : ICxpQueries
{


    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public CxpQueries(ISqlConnectionFactory sqlConnectionFactory)
    {
        _sqlConnectionFactory = sqlConnectionFactory;

    }

    /*Modul de CXP Registors*/

    #region Modulo CXP Registros

    public async Task<PagedResult<CxpUnionRegister>> GetAllCxpAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var parameters = new
        {
            Search = normalizedSearch,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        const string sql = """
            SELECT
                r.numreg AS Numreg,
                r.fecreg AS Fecreg,
                r.refreg AS Refreg,
                r.codsup AS Codsup,
                r.totreg AS Totreg,
                r.balreg AS Balreg,
                r.ncfreg AS Ncfreg,
                r.codgas AS Codgas,
                r.totitb AS Totitb,
                r.codcon AS Codcon,
                r.nulo AS Nulo,
                g.desgas AS Desgas,
                c.descon AS Descon,
                m.desmon AS Desmon,
                m.abrmon AS Abrmon,
                e.nomemp AS Nomemp,
                s.nomsup AS Nomsup,
                u.dessuc AS Dessuc,
                CAST(ISNULL(s.balsup, 0) AS decimal(18, 2)) AS SuplidoresSaldo,
                CAST(CASE WHEN r.fecven >= CAST(GETDATE() AS date) THEN r.balreg ELSE 0 END AS decimal(18, 2)) AS Vencer,
                CAST(CASE WHEN r.fecven < CAST(GETDATE() AS date) THEN r.balreg ELSE 0 END AS decimal(18, 2)) AS Vencido,
                CAST(r.balreg AS decimal(18, 2)) AS TotalPagar
            FROM dbo.cxpdbfregistros AS r
            LEFT JOIN dbo.cxpdbfgastos AS g ON r.codgas = g.codgas
            LEFT JOIN dbo.cxpdbfconceptos AS c ON r.codcon = c.codcon
            LEFT JOIN dbo.invdbfmonedas AS m ON r.moneda = m.codmon
            LEFT JOIN dbo.nomdbfempleados AS e ON r.codusu = e.CodEmp
            LEFT JOIN dbo.cxpdbfsuplidor AS s ON r.codsup = s.codsup
            LEFT JOIN dbo.invdbfsucursal AS u ON r.sucursal = u.codsuc
            WHERE r.nulo <> 3
                AND (
                    @Search IS NULL
                    OR r.numreg LIKE '%' + @Search + '%'
                    OR r.ncfreg LIKE '%' + @Search + '%'
                    OR s.nomsup LIKE '%' + @Search + '%'
                )
            ORDER BY r.numreg
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        const string countSql = """
            SELECT COUNT(*)
            FROM dbo.cxpdbfregistros AS r
            LEFT JOIN dbo.cxpdbfsuplidor AS s ON r.codsup = s.codsup
            WHERE r.nulo <> 3
                AND (
                    @Search IS NULL
                    OR r.numreg LIKE '%' + @Search + '%'
                    OR r.ncfreg LIKE '%' + @Search + '%'
                    OR s.nomsup LIKE '%' + @Search + '%'
                );
            """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var items = (await connection.QueryAsync<
            CxpdbfregistrosDto,
            CxpDatosResponse,
            CxpCalculosDto,
            CxpUnionRegister>(
                new CommandDefinition(sql, parameters, cancellationToken: cancellationToken),
                (registro, datos, calculo) => new CxpUnionRegister(
                    registro,
                    datos ?? new CxpDatosResponse(),
                    calculo),
                splitOn: "Desgas,SuplidoresSaldo")).AsList();
        var totalItems = await connection.QuerySingleAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: cancellationToken));
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);

        return new PagedResult<CxpUnionRegister>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<CxpUnionRegister?> GetCxpByIdAsync(
        string numreg,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                r.numreg AS Numreg,
                r.fecreg AS Fecreg,
                r.refreg AS Refreg,
                r.codsup AS Codsup,
                r.totreg AS Totreg,
                r.balreg AS Balreg,
                r.ncfreg AS Ncfreg,
                r.codgas AS Codgas,
                r.codtra AS Codtra,
                r.totitb AS Totitb,
                r.horreg AS Horreg,
                r.fecven AS Fecven,
                r.codcon AS Codcon,
                r.notre1 AS Notre1,
                r.notre2 AS Notre2,
                r.notre3 AS Notre3,
                r.nulo AS Nulo,
                r.ncfinf AS Ncfinf,
                r.feccan AS Feccan,
                r.usucan AS Usucan,
                r.notcan AS Notcan,
                r.codusu AS Codusu,
                r.tipreg AS Tipreg,
                r.monexe AS Monexe,
                r.codisr AS Codisr,
                r.coditb AS Coditb,
                r.totretisr AS Totretisr,
                r.totretitb AS Totretitb,
                r.sucursal AS Sucursal,
                r.moneda AS Moneda,
                r.tasa AS Tasa,
                r.codtipret AS Codtipret,
                r.servicio_gravado AS ServicioGravado,
                r.servicio_exento AS ServicioExento,
                r.servicio_isc AS ServicioIsc,
                r.servicio_otros AS ServicioOtros,
                r.servicio_propina AS ServicioPropina,
                r.servicio_itbis AS ServicioItbis,
                r.bienes_gravado AS BienesGravado,
                r.bienes_exento AS BienesExento,
                r.bienes_isc AS BienesIsc,
                r.bienes_otros AS BienesOtros,
                r.bienes_propina AS BienesPropina,
                r.bienes_itbis AS BienesItbis,
                r.itbiscosto AS Itbiscosto,
                r.fecha_registro AS FechaRegistro,
                r.itbis_proporcionalidad AS ItbisProporcionalidad,
                r.balsup AS Balsup,
                r.encf_estatus AS EncfEstatus,
                r.encf_codigo_seguridad AS EncfCodigoSeguridad,
                r.encf_trackid AS EncfTrackid,
                r.encf_fecha_firma AS EncfFechaFirma,
                r.Fec_Ven_Ncf AS FecVenNcf,
                g.desgas AS Desgas,
                c.descon AS Descon,
                m.desmon AS Desmon,
                m.abrmon AS Abrmon,
                e.nomemp AS Nomemp,
                s.nomsup AS Nomsup,
                u.dessuc AS Dessuc,
                CAST(ISNULL(s.balsup, 0) AS decimal(18, 2)) AS SuplidoresSaldo,
                CAST(CASE WHEN r.fecven >= CAST(GETDATE() AS date) THEN ISNULL(r.balreg, 0) ELSE 0 END AS decimal(18, 2)) AS Vencer,
                CAST(CASE WHEN r.fecven < CAST(GETDATE() AS date) THEN ISNULL(r.balreg, 0) ELSE 0 END AS decimal(18, 2)) AS Vencido,
                CAST(ISNULL(r.balreg, 0) AS decimal(18, 2)) AS TotalPagar
            FROM dbo.cxpdbfregistros AS r
            LEFT JOIN dbo.cxpdbfgastos AS g ON r.codgas = g.codgas
            LEFT JOIN dbo.cxpdbfconceptos AS c ON r.codcon = c.codcon
            LEFT JOIN dbo.invdbfmonedas AS m ON r.moneda = m.codmon
            LEFT JOIN dbo.nomdbfempleados AS e ON r.codusu = e.CodEmp
            LEFT JOIN dbo.cxpdbfsuplidor AS s ON r.codsup = s.codsup
            LEFT JOIN dbo.invdbfsucursal AS u ON r.sucursal = u.codsuc
            WHERE r.numreg = @Numreg;
            """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var results = await connection.QueryAsync<
            CxpdbfregistrosDto,
            CxpDatosResponse,
            CxpCalculosDto,
            CxpUnionRegister>(
                new CommandDefinition(
                    sql,
                    new { Numreg = numreg },
                    cancellationToken: cancellationToken),
                (registro, datos, calculo) => new CxpUnionRegister(
                    registro,
                    datos ?? new CxpDatosResponse(),
                    calculo),
                splitOn: "Desgas,SuplidoresSaldo");

        return results.SingleOrDefault();
    }


    #region Consultas de notas de crédito / débito y pagos adelantados

    public async Task<PagedResult<CxpdbfdebcreDto>> GetCxpDebCreAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        const string where = """
            (@Search IS NULL OR n.numreg LIKE '%' + @Search + '%'
                OR n.refreg LIKE '%' + @Search + '%'
                OR n.ncf LIKE '%' + @Search + '%'
                OR n.conreg LIKE '%' + @Search + '%'
                OR s.nomsup LIKE '%' + @Search + '%')
            """;
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var parameters = new
        {
            Search = normalizedSearch,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };
        var sql = $"""
            SELECT n.*, s.nomsup AS Nomsup
            FROM dbo.cxpdbfdebcre AS n
            LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = n.codsup
            WHERE {where}
            ORDER BY n.fecreg DESC, n.numreg DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            SELECT COUNT(*)
            FROM dbo.cxpdbfdebcre AS n
            LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = n.codsup
            WHERE {where};
            """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
        var items = (await multi.ReadAsync<CxpdbfdebcreDto>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<CxpdbfdebcreDto>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<IReadOnlyList<CxpdbfdetdebcreDto>> GetCxpNotaDetallesAsync(
        string numreg,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT d.*
            FROM dbo.cxpdbfdetdebcre AS d
            INNER JOIN dbo.cxpdbfdebcre AS n ON n.numreg = d.numreg
            WHERE d.numreg = @Numreg
            ORDER BY d.numfac;
            """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var details = await connection.QueryAsync<CxpdbfdetdebcreDto>(
            new CommandDefinition(sql, new { Numreg = numreg }, cancellationToken: cancellationToken));
        return details.AsList();
    }

    public async Task<PagedResult<CxpdbfpagosDepositosDto>> GetCxpPagosDepositosAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        const string where = """
            (@Search IS NULL OR p.numpag LIKE '%' + @Search + '%'
                OR p.refpag LIKE '%' + @Search + '%'
                OR s.nomsup LIKE '%' + @Search + '%')
            """;
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var parameters = new
        {
            Search = normalizedSearch,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };
        var sql = $"""
            SELECT p.*, s.nomsup AS Nomsuplidor,
                ISNULL(a.TotalAplicado, 0) AS TotalAplicado,
                ISNULL(a.CantidadDocs, 0) AS CantidadDocs
            FROM dbo.cxpdbfpagos_depositos AS p
            LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = p.codsup
            LEFT JOIN (
                SELECT numpag, SUM(monpag) AS TotalAplicado, COUNT(DISTINCT numreg) AS CantidadDocs
                FROM dbo.cxpdbfdetpagos_depositos
                GROUP BY numpag
            ) AS a ON a.numpag = p.numpag
            WHERE {where}
            ORDER BY p.fecpag DESC, p.numpag DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            SELECT COUNT(*)
            FROM dbo.cxpdbfpagos_depositos AS p
            LEFT JOIN dbo.cxpdbfsuplidor AS s ON s.codsup = p.codsup
            WHERE {where};
            """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
        var items = (await multi.ReadAsync<CxpdbfpagosDepositosDto>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<CxpdbfpagosDepositosDto>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<IReadOnlyList<CxpdbfdetpagosDepositosDto>> GetCxpPagoDepositoDetallesAsync(
        string numpag,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT d.*
            FROM dbo.cxpdbfdetpagos_depositos AS d
            INNER JOIN dbo.cxpdbfpagos_depositos AS p ON p.numpag = d.numpag
            WHERE d.numpag = @Numpag
            ORDER BY d.numreg, d.numpagade;
            """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var details = await connection.QueryAsync<CxpdbfdetpagosDepositosDto>(
            new CommandDefinition(sql, new { Numpag = numpag }, cancellationToken: cancellationToken));
        return details.AsList();
    }

    #endregion
    #region Actualizar CXP

    #endregion

    #region Agregar CXP

    #endregion

    #endregion



    #region Modulo de Gastos

    #region Paginar Gastos
    public async Task<PagedResult<CxpdbfgastosDto>> GetCxpGastosAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        SELECT
                codgas AS Codgas,
                desgas AS Desgas,
                nulo AS Nulo,
                itbis_proporcionalidad AS ItbisProporcionalidad
        FROM dbo.cxpdbfgastos
        WHERE
            nulo <> 3
            AND (
            @Search IS NULL
            OR @Search = ''
            OR desgas LIKE '%' + @Search + '%'
            )
        ORDER BY codgas
        OFFSET @Offset ROWS
        FETCH NEXT @PageSize ROWS ONLY;
        
        SELECT COUNT(*)
        FROM dbo.cxpdbfgastos
        WHERE
            nulo <> 3
            AND (
            @Search IS NULL
            OR @Search = ''
            OR desgas LIKE '%' + @Search + '%'
            )
        """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(
                cancellationToken);

        var offset = (page - 1) * pageSize;

        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    Search =search,
                    Offset = offset,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken));

        var items = (await multi.ReadAsync<CxpdbfgastosDto>()).AsList();

        var totalItems = await multi.ReadSingleAsync<int>();

        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(
            totalItems / (double)pageSize);

        return new PagedResult<CxpdbfgastosDto>(
            items,
            page,
            pageSize,
            totalItems,
            totalPages);
    }
    #endregion

    #region Actualizar Gastos

    public async Task<(string Message, bool Success)> UpdateCxpGastosAsync(
        int id,
        CxpdbfgastosDto gasto,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        BEGIN TRY
            IF NOT EXISTS (
                SELECT 1
                FROM dbo.cxpdbfgastos
                WHERE codgas = @Id
            )
            BEGIN
                SELECT
                    CAST('El gasto no existe.' AS varchar(200)) AS Message,
                    CAST(0 AS bit) AS Success;
                RETURN;
            END;
            UPDATE dbo.cxpdbfgastos
            SET
                desgas = @Desgas,
                nulo = @Nulo,
                itbis_proporcionalidad = @ItbisProporcionalidad
            WHERE codgas = @Id;
            SELECT
                CAST('Gasto actualizado correctamente.' AS varchar(200)) AS Message,
                CAST(1 AS bit) AS Success;
        END TRY
        BEGIN CATCH
            SELECT
                ERROR_MESSAGE() AS Message,
                CAST(0 AS bit) AS Success;
        END CATCH;
        """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var parameters = new DynamicParameters(gasto);
        parameters.Add("Id", id);
        var result = await connection.QuerySingleAsync<(string Message, bool Success)>(
            new CommandDefinition(
                sql,
            parameters,
                cancellationToken: cancellationToken));
        return result;
    }
    #endregion

    #region Delete Gastos
    public async Task<(string Message, bool Success)> DeleteCxpGastosAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        UPDATE dbo.cxpdbfgastos
        SET nulo = 3
        WHERE codgas = @Id;
        """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(
                cancellationToken);
        var rowsAffected = await connection.ExecuteAsync(
            new CommandDefinition(
                sql,
                new { Id = id },
                cancellationToken: cancellationToken));
        if (rowsAffected > 0)
        {
            return ("Gasto eliminado exitosamente.", true);
        }
        else
        {
            return ("No se encontró el gasto para eliminar.", false);
        }
    }
    #endregion

    #region Agregar Gastos

    public async Task<(string Message, bool Success)> AddCxpGastosAsync(
        CxpdbfgastosDto gasto,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        BEGIN TRY
            IF EXISTS (
                SELECT 1
                FROM dbo.cxpdbfgastos
                WHERE codgas = @Codgas
            )
            BEGIN
                SELECT
                    CAST('El gasto ya existe.' AS varchar(200)) AS Message,
                    CAST(0 AS bit) AS Success;
                RETURN;
            END;
            INSERT INTO dbo.cxpdbfgastos (codgas, desgas, nulo, itbis_proporcionalidad)
            VALUES (@Codgas, @Desgas, @Nulo, @ItbisProporcionalidad);
            SELECT
                CAST('Gasto agregado correctamente.' AS varchar(200)) AS Message,
                CAST(1 AS bit) AS Success;
        END TRY
        BEGIN CATCH
            SELECT
                ERROR_MESSAGE() AS Message,
                CAST(0 AS bit) AS Success;
        END CATCH;
        """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var result = await connection.QuerySingleAsync<(string Message, bool Success)>(
            new CommandDefinition(
                sql,
                gasto,
                cancellationToken: cancellationToken));
        return result;
    }

    #endregion

    #endregion

    #region Modulo de Conceptos

    #region Paginar Conceptos
    public async Task<PagedResult<CxpdbfconceptosDto>> GetCxpConceptosAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        SELECT
           *
        FROM dbo.cxpdbfconceptos
        WHERE
            nulo <> 3
            AND (
            @Search IS NULL
            OR @Search = ''
            OR descon LIKE '%' + @Search + '%'
            )
        ORDER BY codcon
        OFFSET @Offset ROWS
        FETCH NEXT @PageSize ROWS ONLY;
        
        SELECT COUNT(*)
        FROM dbo.cxpdbfconceptos
        WHERE
            nulo <> 3
            AND (
            @Search IS NULL
            OR @Search = ''
            OR descon LIKE '%' + @Search + '%'
            )
        """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(
                cancellationToken);
        var offset = (page - 1) * pageSize;
        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    Offset = offset,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken));
        var items = (await multi.ReadAsync<CxpdbfconceptosDto>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(
            totalItems / (double)pageSize);
        return new PagedResult<CxpdbfconceptosDto>(
            items,
            page,
            pageSize,
            totalItems,
            totalPages);
    }
    #endregion

    #region Delete Conceptos

    public async Task<(string Message, bool Success)> DeleteCxpConceptosAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        UPDATE dbo.cxpdbfconceptos
        SET nulo = 3
        WHERE codcon = @Id;
        """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(
                cancellationToken);
        var rowsAffected = await connection.ExecuteAsync(
            new CommandDefinition(
                sql,
                new { Id = id },
                cancellationToken: cancellationToken));
        if (rowsAffected > 0)
        {
            return ("Concepto eliminado exitosamente.", true);
        }
        else
        {
            return ("No se encontró el concepto para eliminar.", false);
        }
    }
    #endregion

    #region Actualizar Conceptos

    public async Task<(string Message, bool Success)> UpdateCxpConceptosAsync(
        int id,
        CxpdbfconceptosDto concepto,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        BEGIN TRY
            IF NOT EXISTS (
                SELECT 1
                FROM dbo.cxpdbfconceptos
                WHERE codcon = @Id
            )
            BEGIN
                SELECT
                    CAST('El concepto no existe.' AS varchar(200)) AS Message,
                    CAST(0 AS bit) AS Success;
                RETURN;
            END;
            UPDATE dbo.cxpdbfconceptos
            SET
                descon = @Descon,
                nulo = @Nulo
            WHERE codcon = @Id;
            SELECT
                CAST('Concepto actualizado correctamente.' AS varchar(200)) AS Message,
                CAST(1 AS bit) AS Success;
        END TRY
        BEGIN CATCH
            SELECT
                ERROR_MESSAGE() AS Message,
                CAST(0 AS bit) AS Success;
        END CATCH;
        """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var parameters = new DynamicParameters(concepto);
        parameters.Add("Id", id);
        var result = await connection.QuerySingleAsync<(string Message, bool Success)>(
            new CommandDefinition(
                sql,
                parameters,
                cancellationToken: cancellationToken));
        return result;
    }


    #endregion

    #region Agregar Conceptos

    public async Task<(string Message, bool Success)> AddCxpConceptosAsync(
        CxpdbfconceptosDto concepto,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        BEGIN TRY
            IF EXISTS (
                SELECT 1
                FROM dbo.cxpdbfconceptos
                WHERE codcon = @Codcon
            )
            BEGIN
                SELECT
                    CAST('El concepto ya existe.' AS varchar(200)) AS Message,
                    CAST(0 AS bit) AS Success;
                RETURN;
            END;
            INSERT INTO dbo.cxpdbfconceptos (codcon, descon, nulo)
            VALUES (@Codcon, @Descon, @Nulo);
            SELECT
                CAST('Concepto agregado correctamente.' AS varchar(200)) AS Message,
                CAST(1 AS bit) AS Success;
        END TRY
        BEGIN CATCH
            SELECT
                ERROR_MESSAGE() AS Message,
                CAST(0 AS bit) AS Success;
        END CATCH;
        """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var result = await connection.QuerySingleAsync<(string Message, bool Success)>(
            new CommandDefinition(
                sql,
                concepto,
                cancellationToken: cancellationToken));
        return result;
    }

    #endregion

    #endregion

    #region Modulo de Retenciones

    #region Paginar Retenciones

    public async Task<PagedResult<NcfdbftiposretencionDto>> GetCxpRetencionesAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        SELECT
                codtip AS Codtip,
                destip AS Destip,
                nulo AS Nulo
        FROM dbo.ncfdbftiposretencion
        WHERE
            nulo <> 3
            AND (
            @Search IS NULL
            OR @Search = ''
            OR destip LIKE '%' + @Search + '%'
            )
        ORDER BY codtip
        OFFSET @Offset ROWS
        FETCH NEXT @PageSize ROWS ONLY;
        
        SELECT COUNT(*)
        FROM dbo.ncfdbftiposretencion
        WHERE
            nulo <> 3
            AND (
            @Search IS NULL
            OR @Search = ''
            OR destip LIKE '%' + @Search + '%'
            )
        """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(
                cancellationToken);

        var offset = (page - 1) * pageSize;

        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    Offset = offset,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken));

        var items = (await multi.ReadAsync<NcfdbftiposretencionDto>()).AsList();

        var totalItems = await multi.ReadSingleAsync<int>();

        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(
            totalItems / (double)pageSize);

        return new PagedResult<NcfdbftiposretencionDto>(
            items,
            page,
            pageSize,
            totalItems,
            totalPages);
    }

    #endregion

    #region Delete Retenciones
    /// <summary>
    /// Anulación lógica (nulo = 3, la consulta excluye 3). Se rechaza si un suplidor activo tiene asignado el tipo,
    /// para no dejar referencias a un tipo que ya no aparece en los selectores.
    /// </summary>
    public async Task<(string Message, bool Success)> DeleteCxpRetencionesAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        SET XACT_ABORT ON;
        BEGIN TRANSACTION;
        IF EXISTS (SELECT 1 FROM dbo.cxpdbfsuplidor WHERE codtipret = @Id AND nulo = 0)
        BEGIN
            ROLLBACK TRANSACTION;
            SELECT CAST('Hay suplidores activos con este tipo de retención; cámbialo antes de eliminarlo.' AS nvarchar(200)) AS Message,
                   CAST(0 AS bit) AS Success;
            RETURN;
        END;
        UPDATE dbo.ncfdbftiposretencion SET nulo = 3 WHERE codtip = @Id AND nulo <> 3;
        IF @@ROWCOUNT = 0
        BEGIN
            ROLLBACK TRANSACTION;
            SELECT CAST('No se encontró la retención para eliminar.' AS nvarchar(200)) AS Message, CAST(0 AS bit) AS Success;
            RETURN;
        END;
        COMMIT TRANSACTION;
        SELECT CAST('Retención eliminada exitosamente.' AS nvarchar(200)) AS Message, CAST(1 AS bit) AS Success;
        """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(
                cancellationToken);
        return await connection.QuerySingleAsync<(string Message, bool Success)>(
            new CommandDefinition(sql, new { Id = id }, cancellationToken: cancellationToken));
    }
    #endregion

    #region Actualizar Retenciones
    public async Task<(string Message, bool Success)> UpdateCxpRetencionesAsync(
        int id,
        NcfdbftiposretencionDto retencion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(retencion);
        // Sin TRY/CATCH: un error SQL llega al manejador global (registrado) sin exponer su texto al usuario.
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var filas = await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.ncfdbftiposretencion SET destip = @Destip, nulo = @Nulo WHERE codtip = @Id AND nulo <> 3;",
            new { Id = id, Destip = retencion.destip.Trim(), Nulo = retencion.nulo }, cancellationToken: cancellationToken));
        return filas == 1
            ? ("Retención actualizada correctamente.", true)
            : ("La retención no existe.", false);
    }

    #endregion

    #region Agregar Retenciones

    /// <summary>
    /// Alta con código asignado en el servidor (MAX + 1 bajo UPDLOCK/HOLDLOCK) cuando no se indica uno; con un
    /// código explícito (p. ej. un código DGII) se rechaza si ya existe.
    /// </summary>
    public async Task<(string Message, bool Success)> AddCxpRetencionesAsync(
        NcfdbftiposretencionDto retencion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(retencion);
        const string sql = """
        SET XACT_ABORT ON;
        BEGIN TRANSACTION;
        DECLARE @Codigo int = @Codtip;
        IF @Codigo <= 0
            SELECT @Codigo = ISNULL(MAX(codtip), 0) + 1 FROM dbo.ncfdbftiposretencion WITH (UPDLOCK, HOLDLOCK);
        ELSE IF EXISTS (SELECT 1 FROM dbo.ncfdbftiposretencion WITH (UPDLOCK, HOLDLOCK) WHERE codtip = @Codigo)
        BEGIN
            ROLLBACK TRANSACTION;
            SELECT CAST('La retención ya existe.' AS nvarchar(200)) AS Message, CAST(0 AS bit) AS Success;
            RETURN;
        END;
        INSERT INTO dbo.ncfdbftiposretencion (codtip, destip, nulo) VALUES (@Codigo, @Destip, @Nulo);
        COMMIT TRANSACTION;
        SELECT CAST(CONCAT(N'Retención ', @Codigo, N' agregada correctamente.') AS nvarchar(200)) AS Message,
               CAST(1 AS bit) AS Success;
        """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);

        return await connection.QuerySingleAsync<(string Message, bool Success)>(
            new CommandDefinition(sql, new { Codtip = retencion.codtip, Destip = retencion.destip.Trim(), Nulo = retencion.nulo },
                cancellationToken: cancellationToken));
    }

    #endregion

    #endregion

    #region Modulo de Egresos

    public async Task<CxpEgresosPagina> GetCxpEgresosAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        SELECT
            egreso.numreg AS Numreg,
            egreso.fecreg AS Fecreg,
            egreso.refreg AS Refreg,
            egreso.horreg AS Horreg,
            egreso.nomsup AS Nomsup,
            egreso.totreg AS Totreg,
            egreso.codtra AS Codtra,
            egreso.conreg AS Conreg,
            egreso.nulo AS Nulo,
            egreso.feccan AS Feccan,
            egreso.notcan AS Notcan,
            egreso.usucan AS Usucan,
            egreso.codusu AS Codusu,
            egreso.comreg AS Comreg,
            egreso.fecha_registro AS FechaRegistro,
            egreso.Tasa AS Tasa,
            egreso.Moneda AS Moneda,
            egreso.codsup AS Codsup,
            egreso.balreg AS Balreg,
            egreso.tipreg AS Tipreg,
            egreso.totefe AS Totefe,
            egreso.totche AS Totche,
            egreso.tottar AS Tottar,
            egreso.tottra AS Tottra,
            egreso.numche AS Numche,
            egreso.numregban AS Numregban,
            egreso.numsol AS Numsol,
            egreso.tototr AS Tototr,
            egreso.Sucursal AS Sucursal,
            egreso.Faccer AS Faccer,

            CAST(ISNULL(egreso.totreg, 0) AS decimal(18,2)) AS TotalEgreso,
            CAST(ISNULL(egreso.totefe, 0) AS decimal(18,2)) AS TotalEfectivo,
            CAST(ISNULL(egreso.totche, 0) AS decimal(18,2)) AS TotalCheque,
            CAST(ISNULL(egreso.tottar, 0) AS decimal(18,2)) AS TotalTarjeta,
            CAST(ISNULL(egreso.tottra, 0) AS decimal(18,2)) AS TotalTransferencia,
            CAST(ISNULL(egreso.tototr, 0) AS decimal(18,2)) AS TotalOtros,
            CAST(ISNULL(egreso.balreg, 0) AS decimal(18,2)) AS BalancePendiente
        FROM dbo.cxpdbfegresos AS egreso
        WHERE
            egreso.nulo <> 3
            AND (
                @Search IS NULL
                OR @Search = ''
                OR egreso.numreg LIKE '%' + @Search + '%'
                OR egreso.nomsup LIKE '%' + @Search + '%'
                OR egreso.conreg LIKE '%' + @Search + '%'
            )
        ORDER BY egreso.numreg
        OFFSET @Offset ROWS
        FETCH NEXT @PageSize ROWS ONLY;
        """;

        const string countSql = """
        SELECT COUNT(*)
        FROM dbo.cxpdbfegresos
        WHERE
            nulo <> 3
            AND (
                @Search IS NULL
                OR @Search = ''
                OR numreg LIKE '%' + @Search + '%'
                OR nomsup LIKE '%' + @Search + '%'
                OR conreg LIKE '%' + @Search + '%'
            );
        """;

        const string totalsSql = """
        SELECT
            CAST(ISNULL(SUM(totreg), 0) AS decimal(18,2)) AS TotalEgreso,
            CAST(ISNULL(SUM(totefe), 0) AS decimal(18,2)) AS TotalEfectivo,
            CAST(ISNULL(SUM(totche), 0) AS decimal(18,2)) AS TotalCheque,
            CAST(ISNULL(SUM(tottar), 0) AS decimal(18,2)) AS TotalTarjeta,
            CAST(ISNULL(SUM(tottra), 0) AS decimal(18,2)) AS TotalTransferencia,
            CAST(ISNULL(SUM(tototr), 0) AS decimal(18,2)) AS TotalOtros,
            CAST(ISNULL(SUM(balreg), 0) AS decimal(18,2)) AS BalancePendiente
        FROM dbo.cxpdbfegresos
        WHERE
            nulo <> 3
            AND (
                @Search IS NULL
                OR @Search = ''
                OR numreg LIKE '%' + @Search + '%'
                OR nomsup LIKE '%' + @Search + '%'
                OR conreg LIKE '%' + @Search + '%'
            );
        """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);

        var offset = (page - 1) * pageSize;

        var parameters = new
        {
            Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            Offset = offset,
            PageSize = pageSize
        };

        var items = (await connection.QueryAsync<
            CxpdbfegresosDto,
            CxpEgresosCalculos,
            CxpEgresosRegistro>(
                new CommandDefinition(sql, parameters, cancellationToken: cancellationToken),
                (egreso, calculos) => new CxpEgresosRegistro(egreso, calculos),
                splitOn: "TotalEgreso")).AsList();

        var totalItems = await connection.QuerySingleAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: cancellationToken));
        var calculos = await connection.QuerySingleAsync<CxpEgresosCalculos>(
            new CommandDefinition(totalsSql, parameters, cancellationToken: cancellationToken));
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);

        return new CxpEgresosPagina(items, page, pageSize, totalItems, totalPages, calculos);
    }




    #endregion

    #region Modulo de Pagos de Registros

    public async Task<PagedResult<CxpRegistrosFacturasDto>> GetCxpPagosRegistrosAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        SELECT
            registro.numreg AS Numreg,
            registro.fecreg AS Fecreg,
            registro.refreg AS Refreg,
            registro.horreg AS Horreg,
            registro.fecven AS Fecven,
            registro.ncfreg AS Ncfreg,
            registro.ncfinf AS Ncfinf,
            registro.nulo AS Nulo,
            registro.tipreg AS Tipreg,
            registro.sucursal AS Sucursal,
            registro.notre1 AS Notre1,
            registro.notre2 AS Notre2,
            registro.notre3 AS Notre3,
            registro.codsup AS Codsup,
            suplidor.nomsup AS Nomsup,
            suplidor.dirsup AS Dirsup,
            suplidor.telsup AS Telsup,
            suplidor.rncsup AS Rncsup,
            suplidor.balsup AS Balsup,
            suplidor.codtip AS Codtip,
            suplidor.codciu AS Codciu,
            suplidor.cuecon AS Cuecon,
            suplidor.cuegas AS Cuegas,
            tipo.destip AS Destip,
            registro.codcon AS Codcon,
            concepto.descon AS Descon,
            registro.codgas AS Codgas,
            gasto.desgas AS Desgas,
            registro.totreg - registro.totitb AS Importe,
            registro.totitb AS Totitb,
            registro.totreg AS Totreg,
            registro.balreg AS Balreg,
            registro.totretisr AS Totretisr,
            registro.totretitb AS Totretitb,
            registro.monexe AS Monexe,
            registro.moneda AS Moneda,
            registro.tasa AS Tasa,
            moneda.desmon AS Desmon,
            moneda.abrmon AS Abrmon,
            sucursal.dessuc AS Dessuc,
            registro.servicio_gravado AS ServicioGravado,
            registro.servicio_exento AS ServicioExento,
            registro.servicio_isc AS ServicioIsc,
            registro.servicio_otros AS ServicioOtros,
            registro.servicio_propina AS ServicioPropina,
            registro.servicio_itbis AS ServicioItbis,
            registro.bienes_gravado AS BienesGravado,
            registro.bienes_exento AS BienesExento,
            registro.bienes_isc AS BienesIsc,
            registro.bienes_otros AS BienesOtros,
            registro.bienes_propina AS BienesPropina,
            registro.bienes_itbis AS BienesItbis,
            registro.codisr AS Codisr,
            registro.coditb AS Coditb,
            registro.codtra AS Codtra,
            registro.codusu AS Codusu,
            registro.feccan AS Feccan,
            registro.usucan AS Usucan,
            registro.notcan AS Notcan
        FROM dbo.cxpdbfregistros AS registro
        LEFT JOIN dbo.cxpdbfsuplidor AS suplidor
            ON registro.codsup = suplidor.codsup
        LEFT JOIN dbo.cxpdbftipos AS tipo
            ON suplidor.codtip = tipo.codtip
        LEFT JOIN dbo.cxpdbfconceptos AS concepto
            ON registro.codcon = concepto.codcon
        LEFT JOIN dbo.cxpdbfgastos AS gasto
            ON registro.codgas = gasto.codgas
        LEFT JOIN dbo.invdbfmonedas AS moneda
            ON registro.moneda = moneda.codmon
        LEFT JOIN dbo.invdbfsucursal AS sucursal
            ON registro.sucursal = sucursal.codsuc
        WHERE
            registro.nulo <> 3
            AND (
                @Search IS NULL
                OR @Search = ''
                OR registro.numreg LIKE '%' + @Search + '%'
                OR registro.ncfreg LIKE '%' + @Search + '%'
                OR suplidor.nomsup LIKE '%' + @Search + '%'
            )
        ORDER BY registro.fecreg DESC, registro.numreg
        OFFSET @Offset ROWS
        FETCH NEXT @PageSize ROWS ONLY;

        SELECT COUNT(*)
        FROM dbo.cxpdbfregistros AS registro
        LEFT JOIN dbo.cxpdbfsuplidor AS suplidor
            ON registro.codsup = suplidor.codsup
        WHERE
            registro.nulo <> 3
            AND (
                @Search IS NULL
                OR @Search = ''
                OR registro.numreg LIKE '%' + @Search + '%'
                OR registro.ncfreg LIKE '%' + @Search + '%'
                OR suplidor.nomsup LIKE '%' + @Search + '%'
            );
        """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);

        var offset = (page - 1) * pageSize;

        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    Offset = offset,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken));

        var items = (await multi.ReadAsync<CxpRegistrosFacturasDto>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);

        return new PagedResult<CxpRegistrosFacturasDto>(items, page, pageSize, totalItems, totalPages);
    }




    #endregion



    #region Modulo Sucursales

    #region Paginar Sucursales
    public async Task<PagedResult<InvdbfsucursalDto>> GetCxpSucursalesAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        SELECT
            codsuc AS Codsuc,
            dessuc AS Dessuc,
            nulo AS Nulo
        FROM dbo.invdbfsucursal
        WHERE
            nulo <> 3
            AND (
                @Search IS NULL
                OR @Search = ''
                OR dessuc LIKE '%' + @Search + '%'
            )
        ORDER BY codsuc
        OFFSET @Offset ROWS
        FETCH NEXT @PageSize ROWS ONLY;
        SELECT COUNT(*)
        FROM dbo.invdbfsucursal
        WHERE
            nulo <> 3
            AND (
                @Search IS NULL
                OR @Search = ''
                OR dessuc LIKE '%' + @Search + '%'
            );
        """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var offset = (page - 1) * pageSize;
        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    Offset = offset,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken));
        var items = (await multi.ReadAsync<InvdbfsucursalDto>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<InvdbfsucursalDto>(items, page, pageSize, totalItems, totalPages);
    }

    #endregion
    #region Update Sucursales
    public async Task<(string Message, bool Success)> UpdateCxpSucursalesAsync(
        int id,
        InvdbfsucursalDto sucursal,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        BEGIN TRY
            IF NOT EXISTS (
                SELECT 1
                FROM dbo.invdbfsucursal
                WHERE codsuc = @Codsuc
            )
            BEGIN
                SELECT CAST('La sucursal no existe.' AS varchar(200)) AS Message,
                       CAST(0 AS bit) AS Success;
                RETURN;
            END;
            UPDATE dbo.invdbfsucursal
            SET dessuc = @Dessuc,
                nulo = @Nulo
            WHERE codsuc = @Codsuc;
            SELECT CAST('Sucursal actualizada correctamente.' AS varchar(200)) AS Message,
                   CAST(1 AS bit) AS Success;
        END TRY
        BEGIN CATCH
            SELECT ERROR_MESSAGE() AS Message,
                   CAST(0 AS bit) AS Success;
        END CATCH;
        """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var parameters = new DynamicParameters(sucursal);
        parameters.Add("Codsuc", id);
        return await connection.QuerySingleAsync<(string Message, bool Success)>(
            new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
    }

    #endregion


    #region Delete Sucursales

    public async Task<(string Message, bool Success)> DeleteCxpSucursalesAsync(
       int id,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        UPDATE dbo.invdbfsucursal
        SET nulo = 3
        WHERE codsuc = @Codsuc;
        """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var rowsAffected = await connection.ExecuteAsync(
            new CommandDefinition(
                sql,
                new { Codsuc = id },
                cancellationToken: cancellationToken));
        if (rowsAffected > 0)
        {
            return ("Sucursal eliminada exitosamente.", true);
        }
        else
        {
            return ("No se encontró la sucursal para eliminar.", false);
        }
    }
    #endregion


    #region Add Sucursales
    public async Task<(string Message, bool Success)> AddCxpSucursalesAsync(
        InvdbfsucursalDto sucursal,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        BEGIN TRY
            IF EXISTS (
                SELECT 1
                FROM dbo.invdbfsucursal
                WHERE codsuc = @Codsuc
            )
            BEGIN
                SELECT CAST('La sucursal ya existe.' AS varchar(200)) AS Message,
                       CAST(0 AS bit) AS Success;
                RETURN;
            END;
            INSERT INTO dbo.invdbfsucursal (codsuc, dessuc, nulo)
            VALUES (@Codsuc, @Dessuc, @Nulo);
            SELECT CAST('Sucursal agregada correctamente.' AS varchar(200)) AS Message,
                   CAST(1 AS bit) AS Success;
        END TRY
        BEGIN CATCH
            SELECT ERROR_MESSAGE() AS Message,
                   CAST(0 AS bit) AS Success;
        END CATCH;
        """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<(string Message, bool Success)>(
            new CommandDefinition(sql, sucursal, cancellationToken: cancellationToken));






    }

    #endregion

    #endregion


    #region Modulo


    #region Solicitudes de cheque
    public async Task<PagedResult<BandbfSolicitudDto>> GetCxpSolicitudesAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        SELECT
            numsol AS Numsol,
            fecsol AS Fecsol,
            codsup AS Codsup,
            horsol AS Horsol,
            totsol AS Totsol,
            codtra AS Codtra,
            codusu AS Codusu,
            nulo AS Nulo,
            codcue AS Codcue,
            feccan AS Feccan,
            usucan AS Usucan,
            notcan AS Notcan,
            consol AS Consol,
            Nomben AS Nomben,
            numche AS Numche,
            numreg AS Numreg,
            totretisr AS Totretisr,
            totretitb AS Totretitb,
            tipsol AS Tipsol,
            Sucursal AS Sucursal
        FROM dbo.bandbfSolicitud
        WHERE nulo <> 3
          AND (
                @Search IS NULL
                OR CONVERT(varchar(30), numsol) LIKE '%' + @Search + '%'
                OR Nomben LIKE '%' + @Search + '%'
                OR consol LIKE '%' + @Search + '%'
              )
        ORDER BY fecsol DESC, numsol DESC
        OFFSET @Offset ROWS
        FETCH NEXT @PageSize ROWS ONLY;

        SELECT COUNT(*)
        FROM dbo.bandbfSolicitud
        WHERE nulo <> 3
          AND (
                @Search IS NULL
                OR CONVERT(varchar(30), numsol) LIKE '%' + @Search + '%'
                OR Nomben LIKE '%' + @Search + '%'
                OR consol LIKE '%' + @Search + '%'
              );
        """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken));
        var items = (await multi.ReadAsync<BandbfSolicitudDto>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<BandbfSolicitudDto>(
            items,
            page,
            pageSize,
            totalItems,
            totalPages);
    }

    #endregion

    public async Task<IReadOnlyList<CxcdbfBeneficiarioDto>> GetCxpBeneficiariosAsync(
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT codben AS Codben, nomben AS Nomben, nulo AS Nulo
            FROM dbo.cxcdbfbeneficiarios
            ORDER BY nomben, codben;
            """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var beneficiarios = await connection.QueryAsync<CxcdbfBeneficiarioDto>(
            new CommandDefinition(sql, cancellationToken: cancellationToken));
        return beneficiarios.AsList();
    }

    public async Task<List<CxpdbfregistrosDto>> GetCxpBySupId(
      int supcod,
      CancellationToken cancellationToken = default)
    {
        const string sql = """
        SELECT *
        FROM dbo.cxpdbfregistros
        WHERE codsup = @supcod
          AND balreg > 0
          AND nulo <> 3
        ORDER BY fecven, numreg;
        """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);

        var result = await connection.QueryAsync<CxpdbfregistrosDto>(
            new CommandDefinition(
                sql,
                new { supcod },
                cancellationToken: cancellationToken
            )
        );

        return result.AsList();
    }



    #endregion
    #region Modulo compras

    public async Task<PagedResult<InvdbfComprasDto>> GetCxpComprasAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT *
            FROM dbo.invdbfcompras
            WHERE @Search IS NULL OR numfac LIKE '%' + @Search + '%'
            ORDER BY numfac
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;

            SELECT COUNT(*)
            FROM dbo.invdbfcompras
            WHERE @Search IS NULL OR numfac LIKE '%' + @Search + '%';
            """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken));

        var items = (await multi.ReadAsync<InvdbfComprasDto>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);

        return new PagedResult<InvdbfComprasDto>(
            items,
            page,
            pageSize,
            totalItems,
            totalPages);
    }

    public async Task<InvdbfCompraCompletaDto?> GetCxpComprasByIdsAsync(
        string numfac,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT *
            FROM dbo.invdbfcompras
            WHERE numfac = @Numfac;

            SELECT
                detalle.*,
                producto.despro AS Despro,
                unidad.desuni AS Desuni
            FROM dbo.invdbfdetcompras AS detalle
            LEFT JOIN Duke_Comun.dbo.InvdbfProductos AS producto
                ON producto.codpro = detalle.codpro
            LEFT JOIN Duke_Comun.dbo.invdbfunidades AS unidad
                ON unidad.coduni = detalle.coduni
            WHERE detalle.numfac = @Numfac
            ORDER BY detalle.numord;
            """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new { Numfac = numfac },
                cancellationToken: cancellationToken));

        var compra = await multi.ReadSingleOrDefaultAsync<InvdbfComprasDto>();
        if (compra is null)
        {
            return null;
        }

        var detalles = (await multi.ReadAsync<InvdbfDetComprasDto>()).AsList();
        return new InvdbfCompraCompletaDto(compra, detalles);
    }

    public async Task<InvdbfCompraCompletaDto?> GetCxpCompraByRegistroAsync(
        string numreg,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT TOP (1) compra.*
            FROM dbo.invdbfcompras AS compra
            LEFT JOIN dbo.cxpdbfregistros AS registro
                ON registro.numreg = @Numreg
            WHERE compra.numfac = @Numreg
                OR compra.refreg = @Numreg
                OR (
                    registro.numreg IS NOT NULL
                    AND (
                        compra.refreg = registro.refreg
                        OR compra.ncffac = registro.ncfreg
                    )
                )
            ORDER BY
                CASE
                    WHEN compra.numfac = @Numreg THEN 0
                    WHEN compra.refreg = @Numreg THEN 1
                    WHEN registro.ncfreg IS NOT NULL
                        AND compra.ncffac = registro.ncfreg THEN 2
                    ELSE 3
                END,
                compra.fecfac DESC,
                compra.numfac;

            SELECT
                detalle.*,
                producto.despro AS Despro,
                unidad.desuni AS Desuni
            FROM dbo.invdbfdetcompras AS detalle
            INNER JOIN dbo.invdbfcompras AS compra
                ON compra.numfac = detalle.numfac
            LEFT JOIN Duke_Comun.dbo.InvdbfProductos AS producto
                ON producto.codpro = detalle.codpro
            LEFT JOIN Duke_Comun.dbo.invdbfunidades AS unidad
                ON unidad.coduni = detalle.coduni
            WHERE detalle.numfac = (
                SELECT TOP (1) compra.numfac
                FROM dbo.invdbfcompras AS compra
                LEFT JOIN dbo.cxpdbfregistros AS registro
                    ON registro.numreg = @Numreg
                WHERE compra.numfac = @Numreg
                    OR compra.refreg = @Numreg
                    OR (
                        registro.numreg IS NOT NULL
                        AND (
                            compra.refreg = registro.refreg
                            OR compra.ncffac = registro.ncfreg
                        )
                    )
                ORDER BY
                    CASE
                        WHEN compra.numfac = @Numreg THEN 0
                        WHEN compra.refreg = @Numreg THEN 1
                        WHEN registro.ncfreg IS NOT NULL
                            AND compra.ncffac = registro.ncfreg THEN 2
                        ELSE 3
                    END,
                    compra.fecfac DESC,
                    compra.numfac
            )
            ORDER BY detalle.numord;
            """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, new { Numreg = numreg }, cancellationToken: cancellationToken));

        var compra = await multi.ReadSingleOrDefaultAsync<InvdbfComprasDto>();
        if (compra is null)
        {
            return null;
        }

        var detalles = (await multi.ReadAsync<InvdbfDetComprasDto>()).AsList();
        return new InvdbfCompraCompletaDto(compra, detalles);
    }

    public async Task<(string Message, bool Success)> AddCxpComprasAsync(
        InvdbfCompraCompletaDto compra,
        CancellationToken cancellationToken = default)
    {
        if (compra.Detalles.Count == 0)
        {
            return ("La compra debe incluir al menos un detalle.", false);
        }

        const string headerSql = """
            INSERT INTO dbo.invdbfcompras (
                numfac, fecfac, reffac, totfac, totdes, codsup, codcon, tipfac,
                horfac, venfac, totitb, totfle, codusu, totcos, ncffac, comfac,
                subtot, nulo, codtra, feccan, notcan, usucan, codgas, codalm,
                ordfac, sucursal, totcxp, tasa, moneda, cierre, sumfle, totdev,
                tipitb, confac, refreg, encf_trackid, encf_estatus,
                encf_codigo_seguridad, encf_fecha_firma, totgra, totgraesp,
                totexe, Fec_Ven_Ncf, Totalisrretenido, Totalitbisretenido,
                fecha_registro, TotalRecargo, Conduce, Fecrec
            ) VALUES (
                @Numfac, @Fecfac, @Reffac, @Totfac, @Totdes, @Codsup, @Codcon,
                @Tipfac, @Horfac, @Venfac, @Totitb, @Totfle, @Codusu, @Totcos,
                @Ncffac, @Comfac, @Subtot, @Nulo, @Codtra, @Feccan, @Notcan,
                @Usucan, @Codgas, @Codalm, @Ordfac, @Sucursal, @Totcxp, @Tasa,
                @Moneda, @Cierre, @Sumfle, @Totdev, @Tipitb, @Confac, @Refreg,
                @EncfTrackid, @EncfEstatus, @EncfCodigoSeguridad,
                @EncfFechaFirma, @Totgra, @Totgraesp, @Totexe, @FecVenNcf,
                @Totalisrretenido, @Totalitbisretenido, @FechaRegistro,
                @TotalRecargo, @Conduce, @Fecrec
            );
            """;
        const string detailSql = """
            INSERT INTO dbo.invdbfdetcompras (
                numfac, codpro, cancom, precom, mondes, coduni, monitb, moncos,
                monimp, numord, pordes, candev, conuni, contenido, cosdev,
                tasa_itbis, Montoisrretenido, Montoitbisretenido, Recargomonto,
                Recargoporcentaje, Canent
            ) VALUES (
                @Numfac, @Codpro, @Cancom, @Precom, @Mondes, @Coduni, @Monitb,
                @Moncos, @Monimp, @Numord, @Pordes, @Candev, @Conuni,
                @Contenido, @Cosdev, @TasaItbis, @Montoisrretenido,
                @Montoitbisretenido, @Recargomonto, @Recargoporcentaje, @Canent
            );
            """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction =
            await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(
            new CommandDefinition(
                headerSql,
                compra.Compra,
                transaction,
                cancellationToken: cancellationToken));
        await connection.ExecuteAsync(
            new CommandDefinition(
                detailSql,
                compra.Detalles.Select(detalle => new
                {
                    compra.Compra.Numfac,
                    detalle.Codpro,
                    detalle.Cancom,
                    detalle.Precom,
                    detalle.Mondes,
                    detalle.Coduni,
                    detalle.Monitb,
                    detalle.Moncos,
                    detalle.Monimp,
                    detalle.Numord,
                    detalle.Pordes,
                    detalle.Candev,
                    detalle.Conuni,
                    detalle.Contenido,
                    detalle.Cosdev,
                    detalle.TasaItbis,
                    detalle.Montoisrretenido,
                    detalle.Montoitbisretenido,
                    detalle.Recargomonto,
                    detalle.Recargoporcentaje,
                    detalle.Canent
                }),
                transaction,
                cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return ("Compra agregada correctamente.", true);
    }

    public async Task<(string Message, bool Success)> UpdateCxpComprasAsync(
        string numfac,
        InvdbfCompraCompletaDto compra,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(compra.Compra.Numfac, numfac, StringComparison.Ordinal))
        {
            return ("El número de compra no coincide con la ruta.", false);
        }

        if (compra.Detalles.Count == 0)
        {
            return ("La compra debe incluir al menos un detalle.", false);
        }

        const string headerSql = """
            UPDATE dbo.invdbfcompras
            SET fecfac = @Fecfac, reffac = @Reffac, totfac = @Totfac,
                totdes = @Totdes, codsup = @Codsup, codcon = @Codcon,
                tipfac = @Tipfac, horfac = @Horfac, venfac = @Venfac,
                totitb = @Totitb, totfle = @Totfle, codusu = @Codusu,
                totcos = @Totcos, ncffac = @Ncffac, comfac = @Comfac,
                subtot = @Subtot, nulo = @Nulo, codtra = @Codtra,
                feccan = @Feccan, notcan = @Notcan, usucan = @Usucan,
                codgas = @Codgas, codalm = @Codalm, ordfac = @Ordfac,
                sucursal = @Sucursal, totcxp = @Totcxp, tasa = @Tasa,
                moneda = @Moneda, cierre = @Cierre, sumfle = @Sumfle,
                totdev = @Totdev, tipitb = @Tipitb, confac = @Confac,
                refreg = @Refreg, encf_trackid = @EncfTrackid,
                encf_estatus = @EncfEstatus,
                encf_codigo_seguridad = @EncfCodigoSeguridad,
                encf_fecha_firma = @EncfFechaFirma, totgra = @Totgra,
                totgraesp = @Totgraesp, totexe = @Totexe,
                Fec_Ven_Ncf = @FecVenNcf,
                Totalisrretenido = @Totalisrretenido,
                Totalitbisretenido = @Totalitbisretenido,
                fecha_registro = @FechaRegistro,
                TotalRecargo = @TotalRecargo, Conduce = @Conduce, Fecrec = @Fecrec
            WHERE numfac = @Numfac;
            """;
        const string deleteDetailsSql = """
            DELETE FROM dbo.invdbfdetcompras WHERE numfac = @Numfac;
            """;
        const string detailSql = """
            INSERT INTO dbo.invdbfdetcompras (
                numfac, codpro, cancom, precom, mondes, coduni, monitb, moncos,
                monimp, numord, pordes, candev, conuni, contenido, cosdev,
                tasa_itbis, Montoisrretenido, Montoitbisretenido, Recargomonto,
                Recargoporcentaje, Canent
            ) VALUES (
                @Numfac, @Codpro, @Cancom, @Precom, @Mondes, @Coduni, @Monitb,
                @Moncos, @Monimp, @Numord, @Pordes, @Candev, @Conuni,
                @Contenido, @Cosdev, @TasaItbis, @Montoisrretenido,
                @Montoitbisretenido, @Recargomonto, @Recargoporcentaje, @Canent
            );
            """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction =
            await connection.BeginTransactionAsync(cancellationToken);
        var parameters = new DynamicParameters(compra.Compra);
        var rowsAffected = await connection.ExecuteAsync(
            new CommandDefinition(
                headerSql,
                parameters,
                transaction,
                cancellationToken: cancellationToken));
        if (rowsAffected == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return ("No se encontró la compra para actualizar.", false);
        }

        await connection.ExecuteAsync(
            new CommandDefinition(
                deleteDetailsSql,
                new { Numfac = numfac },
                transaction,
                cancellationToken: cancellationToken));
        await connection.ExecuteAsync(
            new CommandDefinition(
                detailSql,
                compra.Detalles.Select(detalle => new
                {
                    Numfac = numfac,
                    detalle.Codpro,
                    detalle.Cancom,
                    detalle.Precom,
                    detalle.Mondes,
                    detalle.Coduni,
                    detalle.Monitb,
                    detalle.Moncos,
                    detalle.Monimp,
                    detalle.Numord,
                    detalle.Pordes,
                    detalle.Candev,
                    detalle.Conuni,
                    detalle.Contenido,
                    detalle.Cosdev,
                    detalle.TasaItbis,
                    detalle.Montoisrretenido,
                    detalle.Montoitbisretenido,
                    detalle.Recargomonto,
                    detalle.Recargoporcentaje,
                    detalle.Canent
                }),
                transaction,
                cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return ("Compra actualizada correctamente.", true);
    }

    public async Task<(string Message, bool Success)> DeleteCxpComprasAsync(
        string numfac,
        CancellationToken cancellationToken = default)
    {
        const string deleteDetailsSql = """
            DELETE FROM dbo.invdbfdetcompras WHERE numfac = @Numfac;
            """;
        const string deleteHeaderSql = """
            DELETE FROM dbo.invdbfcompras WHERE numfac = @Numfac;
            """;
        const string headerExistsSql = """
            SELECT CAST(
                CASE WHEN EXISTS (
                    SELECT 1
                    FROM dbo.invdbfcompras
                    WHERE numfac = @Numfac
                ) THEN 1 ELSE 0 END
                AS bit
            );
            """;
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction =
            await connection.BeginTransactionAsync(cancellationToken);
        var headerExists = await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(
                headerExistsSql,
                new { Numfac = numfac },
                transaction,
                cancellationToken: cancellationToken));
        if (!headerExists)
        {
            await transaction.RollbackAsync(cancellationToken);
            return ("No se encontró la compra para eliminar.", false);
        }

        await connection.ExecuteAsync(
            new CommandDefinition(
                deleteDetailsSql,
                new { Numfac = numfac },
                transaction,
                cancellationToken: cancellationToken));
        await connection.ExecuteAsync(
            new CommandDefinition(
                deleteHeaderSql,
                new { Numfac = numfac },
                transaction,
                cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return ("Compra eliminada correctamente.", true);
    }

    #endregion



}
