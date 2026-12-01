using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Marca;
using System.Data;

namespace DukeERP.Infrastructure.Modules.Marca;

public sealed class MarcaQueries : IMarcaQueries
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public MarcaQueries(ISqlConnectionFactory sqlConnectionFactory)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    // ============================================================
    // GET ALL
    // ============================================================

    public async Task<PagedResult<MarcaDto>> GetAllMarcasAsync(
     string? search,
     int page,
     int pageSize,
     CancellationToken cancellationToken = default)
    {
        const string sql = """
        SELECT
            codmar AS CodMar,
            desmar AS DesMar,
            nulo AS Nulo
        FROM dbo.view_invdbfmarcas
        WHERE
            nulo <> 3
            AND (
            @Search IS NULL
            OR @Search = ''
            OR desmar LIKE '%' + @Search + '%'
            )
        ORDER BY desmar
        OFFSET @Offset ROWS
        FETCH NEXT @PageSize ROWS ONLY;

        SELECT COUNT(*)
        FROM dbo.view_invdbfmarcas
        WHERE
            nulo <> 3
            AND (
            @Search IS NULL
            OR @Search = ''
            OR desmar LIKE '%' + @Search + '%'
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

        var items = (await multi.ReadAsync<MarcaDto>()).AsList();

        var totalItems = await multi.ReadSingleAsync<int>();

        var totalPages = (int)Math.Ceiling(
            totalItems / (double)pageSize);

        return new PagedResult<MarcaDto>(
            items,
            page,
            pageSize,
            totalItems,
            totalPages);
    }

    // ============================================================
    // GET BY ID
    // ============================================================

    public async Task<MarcaDto?> GetMarcaByIdAsync(
        int marcaId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                codmar AS CodMar,
                desmar AS DesMar,
                nulo AS Nulo
            FROM dbo.view_invdbfmarcas
                        WHERE codmar = @MarcaId
                            AND nulo <> 3;
            """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(
                cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<MarcaDto>(
            new CommandDefinition(
                sql,
                new { MarcaId = marcaId },
                cancellationToken: cancellationToken));
    }

    // ============================================================
    // DELETE
    // ============================================================
    public async Task<(bool Success, string Message)> DeleteMarcaAsync(
    int marcaId,
    CancellationToken cancellationToken = default)
    {
        const string sql = """
        IF NOT EXISTS (
            SELECT 1
            FROM dbo.view_invdbfmarcas
            WHERE codmar = @MarcaId
              AND nulo <> 3
        )
        BEGIN
            SELECT CAST(0 AS bit) AS Success,
                'La marca no existe o ya fue eliminada.' AS Message;
            RETURN;
        END;

        IF EXISTS (
            SELECT 1
            FROM dbo.VIEW_INV_PRODUCTOS
            WHERE codmar = @MarcaId
              AND ISNULL(nulo, 0) <> 3
        )
        BEGIN
            UPDATE dbo.view_invdbfmarcas
            SET nulo = 3
            WHERE codmar = @MarcaId;

            SELECT CAST(1 AS bit) AS Success,
                'La marca está siendo utilizada y fue marcada como eliminada.' AS Message;
            RETURN;
        END;

        DELETE FROM dbo.view_invdbfmarcas
        WHERE codmar = @MarcaId;

        SELECT CAST(1 AS bit) AS Success,
            'Marca eliminada correctamente.' AS Message;
        """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(
                cancellationToken);

        return await connection.QuerySingleAsync<(bool Success, string Message)>(
            new CommandDefinition(
                sql,
                new
                {
                    MarcaId = marcaId
                },
                cancellationToken: cancellationToken));
    }
    // ============================================================
    // UPDATE
    // ============================================================
    public async Task<(bool Success, string Message)> UpdateMarcaAsync(
    int marcaId,
    MarcaDto marca,
    CancellationToken cancellationToken = default)
    {
        const string sql = """
        IF NOT EXISTS (
            SELECT 1 FROM dbo.view_invdbfmarcas
            WHERE codmar = @MarcaId AND nulo <> 3
        )
        BEGIN
            SELECT CAST(0 AS bit) AS Success,
                'La marca no existe.' AS Message;
            RETURN;
        END;

        IF EXISTS (
            SELECT 1 FROM dbo.view_invdbfmarcas
            WHERE codmar <> @MarcaId
              AND nulo <> 3
              AND UPPER(LTRIM(RTRIM(desmar))) = UPPER(LTRIM(RTRIM(@DesMar)))
        )
        BEGIN
            SELECT CAST(0 AS bit) AS Success,
                'Ya existe una marca con ese nombre.' AS Message;
            RETURN;
        END;

        UPDATE dbo.view_invdbfmarcas
        SET
            desmar = @DesMar,
            nulo = @Nulo
        WHERE codmar = @MarcaId;

        IF @@ROWCOUNT > 0
        BEGIN
            SELECT
                CAST(1 AS bit) AS Success,
                'Marca actualizada correctamente.' AS Message;

            RETURN;
        END;

        SELECT
            CAST(0 AS bit) AS Success,
            'La marca no existe o no pudo ser actualizada.' AS Message;
        """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(
                cancellationToken);

        return await connection.QuerySingleAsync<(bool Success, string Message)>(
            new CommandDefinition(
                sql,
                new
                {
                    MarcaId = marcaId,
                    DesMar = marca.DesMar,
                    Nulo = marca.Nulo
                },
                cancellationToken: cancellationToken));
    }

    // ============================================================
    // INSERT
    // ============================================================
    public async Task<(bool Success, string Message)> InsertMarcaAsync(
    MarcaDto marca,
    CancellationToken cancellationToken = default)
    {
        const string sql = """
        IF EXISTS (
            SELECT 1 FROM dbo.view_invdbfmarcas
            WHERE nulo <> 3
              AND UPPER(LTRIM(RTRIM(desmar))) = UPPER(LTRIM(RTRIM(@DesMar)))
        )
        BEGIN
            SELECT CAST(0 AS bit) AS Success,
                'Ya existe una marca con ese nombre.' AS Message;
            RETURN;
        END;

        INSERT INTO dbo.view_invdbfmarcas
        (codmar,
            desmar,
            nulo
        )
        VALUES
        (@codmar,
            @DesMar,
            @Nulo
        );

        SELECT
            CAST(1 AS bit) AS Success,
            'Marca insertada correctamente.' AS Message;
        """;

        try
        {
            await using var connection =
                await _sqlConnectionFactory.OpenConnectionAsync(
                    cancellationToken);

            return await connection.QuerySingleAsync<(bool Success, string Message)>(
                new CommandDefinition(
                    sql,
                    new
                    {
                        codmar = (await connection.ExecuteScalarAsync<int>(
                            new CommandDefinition(
                                "SELECT ISNULL(MAX(codmar), 0) + 1 FROM dbo.view_invdbfmarcas WITH (UPDLOCK, HOLDLOCK);",
                                cancellationToken: cancellationToken))),
                        DesMar = marca.DesMar,
                        Nulo = marca.Nulo
                    },
                    cancellationToken: cancellationToken));
        }
        catch
        {
            return (
                false,
                "No fue posible insertar la marca."
            );
        }
    

}
}
