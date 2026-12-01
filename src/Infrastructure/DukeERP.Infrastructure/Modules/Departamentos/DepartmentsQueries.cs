using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Departments;
using System.Data;

namespace DukeERP.Infrastructure.Modules.Departamentos;

public sealed class DepartmentsQueries : IDepartmentsQueries
{
    private readonly ISqlConnectionFactory _connectionFactory;

    public DepartmentsQueries(
        ISqlConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);

        _connectionFactory = connectionFactory;
    }

 
    public async Task<PagedResult<DepartamentoDto>> GetAllDepartmentAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        const string countSql = """
    SELECT COUNT(*)
    FROM dbo.view_invdbfdepartamentos
    WHERE
        (
            @Search IS NULL
            OR @Search = ''
            OR UPPER(LTRIM(RTRIM(desdep))) LIKE '%' + UPPER(@Search) + '%'
            OR CAST(coddep AS VARCHAR(20)) LIKE '%' + @Search + '%'
        )
        AND ISNULL(nulo, 0) <> 3;
    """;


        const string sql = """
    SELECT
        coddep AS CodDep,
        desdep AS DesDep,
        nulo AS Nulo
    FROM dbo.view_invdbfdepartamentos
    WHERE
        (
            @Search IS NULL
            OR @Search = ''
            OR UPPER(LTRIM(RTRIM(desdep))) LIKE '%' + UPPER(@Search) + '%'
            OR CAST(coddep AS VARCHAR(20)) LIKE '%' + @Search + '%'
        )
        AND ISNULL(nulo, 0) <> 3
    ORDER BY coddep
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

        var departments = await connection.QueryAsync<DepartamentoDto>(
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

        return new PagedResult<DepartamentoDto>(
            departments.AsList(),
            page,
            pageSize,
            totalItems,
            totalPages);
    }

 
    public async Task<DepartamentoDto?> GetDepartmentByIdAsync(
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                coddep AS CodDep,
                desdep AS DesDep,
                nulo AS Nulo
            FROM dbo.view_invdbfdepartamentos
            WHERE coddep = @DepartmentId
              AND nulo <> 3;
            """;

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<DepartamentoDto>(
            new CommandDefinition(
                sql,
                new
                {
                    DepartmentId = departmentId
                },
                cancellationToken: cancellationToken));
    }

 
public async Task<(bool Success, string Message)> DeleteDepartmentByIdAsync(
    int departmentId,
    CancellationToken cancellationToken = default)
    {
        const string sql = """
        BEGIN TRY
            BEGIN TRAN;

            -- Verificar existencia
            IF NOT EXISTS (SELECT 1 FROM dbo.invdbfdepartamentos WHERE coddep = @DepartmentId)
            BEGIN
                SELECT CAST(0 AS bit) AS Success, 'El departamento no existe.' AS Message;
                ROLLBACK TRAN;
                RETURN;
            END

            -- Si tiene relaciones activas en productos o vehiculos -> eliminación lógica
            IF EXISTS (SELECT 1 FROM dbo.VIEW_INV_PRODUCTOS WHERE coddep = @DepartmentId AND ISNULL(nulo,0) <> 3)
               OR EXISTS (SELECT 1 FROM dbo.vehdbfaceites WHERE coddep = @DepartmentId)
            BEGIN
                UPDATE dbo.invdbfdepartamentos
                SET nulo = 3
                WHERE coddep = @DepartmentId;

                SELECT CAST(1 AS bit) AS Success, 'Departamento marcado como eliminado (nulo = 3).' AS Message;
                COMMIT TRAN;
                RETURN;
            END

            -- No tiene relaciones activas: eliminar físicamente
            DELETE FROM dbo.invdbfdepartamentos
            WHERE coddep = @DepartmentId;

            IF @@ROWCOUNT > 0
            BEGIN
                SELECT CAST(1 AS bit) AS Success, 'Departamento eliminado correctamente.' AS Message;
                COMMIT TRAN;
                RETURN;
            END

            SELECT CAST(0 AS bit) AS Success, 'No se pudo eliminar el departamento.' AS Message;
            ROLLBACK TRAN;

        END TRY
        BEGIN CATCH
            IF XACT_STATE() <> 0
                ROLLBACK TRAN;

            SELECT CAST(0 AS bit) AS Success, ERROR_MESSAGE() AS Message;
        END CATCH
        """;

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken);

        return await connection.QuerySingleAsync<
            (bool Success, string Message)
        >(
            new CommandDefinition(
                sql,
                new
                {
                    DepartmentId = departmentId
                },
                cancellationToken: cancellationToken
            )
        );
    }
 


    public async Task<(bool Success, string Message)> AddDepartmentAsync(
    DepartamentoDto request,
    CancellationToken cancellationToken = default)
    {
        var name = request.DesDep?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return (false, "El nombre es obligatorio.");

        if (name.Length > 100)
            return (false, "El nombre no puede superar los 100 caracteres.");

        const string validationSql = """
            IF EXISTS (
                SELECT 1
                FROM dbo.invdbfdepartamentos WITH (UPDLOCK, HOLDLOCK)
                WHERE UPPER(LTRIM(RTRIM(desdep))) = UPPER(LTRIM(RTRIM(@DesDep)))
                  AND ISNULL(nulo, 0) <> 3
            )
            BEGIN
                SELECT CAST(0 AS bit) AS Success,
                    'El departamento "' + @DesDep + '" ya está creado.' AS Message;
                RETURN;
            END;

            DECLARE @CodDep int;
            SELECT @CodDep = ISNULL(MAX(coddep), 0) + 1
            FROM dbo.invdbfdepartamentos WITH (UPDLOCK, HOLDLOCK);

            INSERT INTO dbo.invdbfdepartamentos (coddep, desdep, nulo)
            VALUES (@CodDep, LTRIM(RTRIM(@DesDep)), 0);

            SELECT CAST(1 AS bit) AS Success,
                'Departamento creado correctamente.' AS Message;
            """;

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var result = await connection.QuerySingleAsync<(bool Success, string Message)>(
                new CommandDefinition(
                    validationSql,
                    new { DesDep = name },
                    transaction,
                    cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }


    public async Task<(bool Success, string Message)> UpdateDepartmentFullAsync(
     int departmentId,
     DepartamentoDto request,
     CancellationToken cancellationToken = default)
    {
        var name = request.DesDep?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return (false, "El nombre es obligatorio.");

        if (name.Length > 100)
            return (false, "El nombre no puede superar los 100 caracteres.");

        try
        {
            const string sql = @"
        IF EXISTS (
            SELECT 1 FROM dbo.invdbfdepartamentos
            WHERE UPPER(LTRIM(RTRIM(desdep))) = UPPER(LTRIM(RTRIM(@DesDep)))
              AND coddep != @DepartmentId
              AND ISNULL(nulo, 0) <> 3
        )
        BEGIN
            SELECT -1 AS RowsAffected;
            RETURN;
        END;

        UPDATE dbo.invdbfdepartamentos
        SET desdep = LTRIM(RTRIM(@DesDep)),
            nulo  = @Nulo,
            Pordes = @Orden
        WHERE coddep = @DepartmentId;

        SELECT @@ROWCOUNT AS RowsAffected;
    ";
            await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

            int rowsAffected = await connection.QuerySingleAsync<int>(
                new CommandDefinition(
                    sql,
                    new
                    {
                        DepartmentId = departmentId,
                        DesDep = request.DesDep,
                        Nulo = request.Nulo,
                        Orden = request.porDes 
                    },
                    cancellationToken: cancellationToken));

            if (rowsAffected == -1)
                return (false, "El nombre del departamento ya está en uso por otro registro.");

            if (rowsAffected > 0)
                return (true, "Departamento actualizado correctamente.");

            return (false, $"No se encontró un departamento con ID {departmentId}.");
        }
        catch (Exception ex)
        {
            // Captura errores de SQL (vista no actualizable, restricciones, etc.)
            return (false, $" {ex.Message}");
        }
    }
}
