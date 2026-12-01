using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Departments;
using DukeERP.Application.Modules.Inventory;
using DukeERP.Application.Modules.Unidad;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Net.NetworkInformation;
using System.Reflection.Metadata;
using System.Text;

namespace DukeERP.Infrastructure.Modules.Unit;

public sealed class UnitQueries : IUnitQueries
{
    private readonly ISqlConnectionFactory _connectionFactory;

    public UnitQueries(
        ISqlConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);

        _connectionFactory = connectionFactory;
    }

    #region Obtener Todos las unidades
    public async Task<PagedResult<UnidadDto>> GetAllUnitAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        const string countSql = """
    SELECT COUNT(*)
    FROM duke_comun.dbo.invdbfunidades
    WHERE
        (
            @Search IS NULL
            OR @Search = ''
            OR desuni LIKE '%' + @Search + '%'
            OR CAST(coduni AS VARCHAR(20)) LIKE '%' + @Search + '%'
        )
        AND nulo != 3;
    """;

        const string sql = """
    SELECT
        coduni AS CodUni,
        desuni AS DesUni,
        abruni AS AbrUni,
        nulo AS Nulo
    FROM duke_comun.dbo.invdbfunidades
    WHERE
        (
            @Search IS NULL
            OR @Search = ''
            OR desuni LIKE '%' + @Search + '%'
            OR CAST(coduni AS VARCHAR(20)) LIKE '%' + @Search + '%'
        )
        AND nulo != 3
    ORDER BY coduni
    OFFSET @Offset ROWS
    FETCH NEXT @PageSize ROWS ONLY;
    """;

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken);

        var normalizedSearch =
            string.IsNullOrWhiteSpace(search)
                ? null
                : search.Trim();

        var totalItems = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                countSql,
                new
                {
                    Search = normalizedSearch
                },
                cancellationToken: cancellationToken));

        var offset = (page - 1) * pageSize;

        var Units = await connection.QueryAsync<UnidadDto>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = normalizedSearch,
                    Offset = offset,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken));

        var totalPages = (int)Math.Ceiling(
            totalItems / (double)pageSize);

        return new PagedResult<UnidadDto>(
            Units.AsList(),
            page,
            pageSize,
            totalItems,
            totalPages);
    }
    #endregion


    #region Actualizar Unidades

    public async Task<(bool Success, string Message)> UpdateUnitAsync(
        int UnitId,
        UnidadDto Unit,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
    IF NOT EXISTS (
        SELECT 1
        FROM duke_comun.dbo.invdbfunidades
        WHERE coduni = @UnitId
    )
    BEGIN
        SELECT
            CAST(0 AS BIT) AS Success,
            'No existe una unidad con ese código.' AS Message;
    END

    ELSE IF EXISTS (
        SELECT 1
        FROM duke_comun.dbo.invdbfunidades
        WHERE desuni = @DesUni
          AND abruni = @AbrUni
          AND coduni <> @UnitId
    )
    BEGIN
        SELECT
            CAST(0 AS BIT) AS Success,
            'El nombre o la abreviatura ya están siendo utilizados.' AS Message;
    END

    ELSE
    BEGIN

        UPDATE duke_comun.dbo.invdbfunidades
        SET
            desuni = @DesUni,
            abruni = @AbrUni,
            nulo = CASE
                WHEN nulo = 3 THEN 1
                ELSE @Nulo
            END
        WHERE coduni = @UnitId;

        SELECT
            CAST(1 AS BIT) AS Success,
            'Los datos han sido actualizados correctamente.' AS Message;

    END
    """;


        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken);

        var affectedRows = await connection.QuerySingleAsync<(bool Success, string Message)>(
            new CommandDefinition(
                sql,
                new
                {
                    UnitId = UnitId,
                    DesUni = Unit.DesUni,
                    AbrUni = Unit.AbrUni,
                    Nulo = Unit.Nulo
                },
                cancellationToken: cancellationToken));

        return affectedRows;
    }

    #endregion
    #region Delete Unidades
    public async Task<(bool Success, string Message)> DeleteItemAsync(int UnitId,CancellationToken cancellationToken = default)

    {

        const string sql = """
        IF EXISTS (
            SELECT 1
            FROM duke_comun.dbo.invdbfunidades
            WHERE coduni = @UnitId
        )
        BEGIN

            IF EXISTS (
                SELECT 1
                FROM duke.dbo.VIEW_INV_PRODUCTOS
                WHERE coduni = @UnitId
            )
            BEGIN

                UPDATE duke_comun.dbo.invdbfunidades
                SET nulo = 3
                WHERE coduni = @UnitId;

                SELECT
                    CAST(1 AS BIT) AS Success,
                    'La unidad está siendo utilizada y fue marcada como inactiva.' AS Message;
            END
            ELSE
            BEGIN

                DELETE FROM duke_comun.dbo.invdbfunidades
                WHERE coduni = @UnitId;

                SELECT
                    CAST(1 AS BIT) AS Success,
                    'La unidad fue eliminada correctamente.' AS Message;
            END

        END
        ELSE
        BEGIN

            SELECT
                CAST(0 AS BIT) AS Success,
                'No existe una unidad con ese código.' AS Message;

        END
        """;

     await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        var consulta = await connection.QuerySingleAsync<(bool Success, string Message)>(
            new CommandDefinition(sql, new { UnitId = UnitId }, cancellationToken: cancellationToken));

 
        return consulta;
       

    }
    #endregion

    #region Insertar Datos
    public async Task<(bool Success, string Message)> InsertUnitAsync(
     UnidadDto Unit,
     CancellationToken cancellationToken = default)
    {
        if (Unit is null)
            return (false, "Los datos de la unidad son obligatorios.");

        if (string.IsNullOrWhiteSpace(Unit.DesUni))
            return (false, "La descripción de la unidad es obligatoria.");

        if (string.IsNullOrWhiteSpace(Unit.AbrUni))
            return (false, "La abreviatura de la unidad es obligatoria.");

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken);

        const string validationSql = """
        IF EXISTS (
            SELECT 1
            FROM duke_comun.dbo.invdbfunidades
            WHERE desuni = @DesUni
        )
        BEGIN
            SELECT
                CAST(0 AS BIT) AS Success,
                'Ya existe una unidad con esa descripción.' AS Message;
            RETURN;
        END;

        IF EXISTS (
            SELECT 1
            FROM duke_comun.dbo.invdbfunidades
            WHERE abruni = @AbrUni
        )
        BEGIN
            SELECT
                CAST(0 AS BIT) AS Success,
                'Ya existe una unidad con esa abreviatura.' AS Message;
            RETURN;
        END;

        INSERT INTO duke_comun.dbo.invdbfunidades
        (
            coduni,
            desuni,
            abruni,
            nulo
        )
        VALUES
        (
            ISNULL(
                (SELECT MAX(coduni)
                 FROM duke_comun.dbo.invdbfunidades),
                0
            ) + 1,
            @DesUni,
            @AbrUni,
            @Nulo
        );

        SELECT
            CAST(1 AS BIT) AS Success,
            'Unidad creada correctamente.' AS Message;
        """;

        var result =
            await connection.QuerySingleAsync<(bool Success, string Message)>(
                new CommandDefinition(
                    validationSql,
                    new
                    {
                        DesUni = Unit.DesUni.Trim(),
                        AbrUni = Unit.AbrUni.Trim(),
                        Nulo = Unit.Nulo
                    },
                    cancellationToken: cancellationToken));

        return result;
    }
    #endregion
}


