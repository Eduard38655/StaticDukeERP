using System.Data;
using System.Data.Common;
using System.Net.Mail;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Suplidores;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Entities;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Suplidores;

public sealed class SuplidorQueries : ISuplidorQueries
{
    private readonly ISqlConnectionFactory _connectionFactory;

    private const string Select = """
        s.codsup AS CodSup,
        s.nomsup AS NomSup,
        s.dirsup AS DirSup,
        s.telsup AS TelSup,
        s.codciu AS CodCiu,
        s.codtip AS CodTip,
        s.codcon AS CodCon,
        s.rncsup AS RncSup,
        s.celsup AS CelSup,
        s.faxsup AS FaxSup,
        s.emasup AS EmaSup,
        s.repsup AS RepSup,
        s.noitbi AS NoItbi,
        s.balsup AS BalSup,
        s.codgas AS CodGas,
        s.nulo AS Nulo,
        s.Fecing AS FecIng,
        s.cuecon AS CueCon,
        s.cuegas AS CueGas,
        s.RetIsr,
        s.retItbis AS RetItbis,
        s.refsup AS RefSup,
        s.codtipret AS CodTipRet,
        s.suptar AS SupTar,
        s.ObsSup,
        COALESCE(ci.desciu, N'') AS DesCiu,
        COALESCE(t.destip, N'') AS DesTip,
        COALESCE(co.descon, N'') AS DesCon,
        COALESCE(g.desgas, N'') AS DesGas,
        COALESCE(tr.destip, N'') AS DesTipRet,
        COALESCE(cc.descue, N'') AS DesCueCon,
        COALESCE(cg.descue, N'') AS DesCueGas
        """;

    private const string Joins = """
        FROM dbo.cxpdbfsuplidor AS s
        LEFT JOIN Duke_Comun.dbo.cxcdbfciudades AS ci ON ci.codciu = s.codciu
        LEFT JOIN dbo.cxpdbftipos AS t ON t.codtip = s.codtip
        LEFT JOIN dbo.cxpdbfconceptos AS co ON co.codcon = s.codcon
        LEFT JOIN dbo.cxpdbfgastos AS g ON g.codgas = s.codgas
        LEFT JOIN dbo.ncfdbftiposretencion AS tr ON tr.codtip = s.codtipret
        LEFT JOIN dbo.condbfcatalogo AS cc ON LTRIM(RTRIM(cc.codcue)) = LTRIM(RTRIM(s.cuecon))
        LEFT JOIN dbo.condbfcatalogo AS cg ON LTRIM(RTRIM(cg.codcue)) = LTRIM(RTRIM(s.cuegas))
        """;

    public SuplidorQueries(ISqlConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public async Task<PagedResult<SuplidorDto>> GetAllAsync(
        string? search,
        bool includeInactive,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        const string identifiersSql = """
            SELECT codsup
            FROM dbo.cxpdbfsuplidor
            WHERE (@IncludeInactive = 1 OR nulo = 0)
              AND (@Search IS NULL
                   OR nomsup LIKE N'%' + @Search + N'%'
                   OR rncsup LIKE N'%' + @Search + N'%'
                   OR telsup LIKE N'%' + @Search + N'%'
                   OR celsup LIKE N'%' + @Search + N'%'
                   OR CONVERT(nvarchar(20), codsup) LIKE N'%' + @Search + N'%');
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var identifiers = (await connection.QueryAsync<int>(new CommandDefinition(
            identifiersSql,
            new { Search = normalizedSearch, IncludeInactive = includeInactive },
            cancellationToken: cancellationToken))).AsList();
        identifiers.Sort();

        var totalItems = identifiers.Count;
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        var offset = (long)(page - 1) * pageSize;
        if (offset >= totalItems)
        {
            return new PagedResult<SuplidorDto>([], page, pageSize, totalItems, totalPages);
        }

        var pageIds = identifiers.Skip((int)offset).Take(pageSize).ToArray();
        var sql = $"SELECT {Select} {Joins} WHERE s.codsup IN @SupplierIds ORDER BY s.codsup;";
        var items = (await connection.QueryAsync<SuplidorDto>(new CommandDefinition(
            sql,
            new { SupplierIds = pageIds },
            cancellationToken: cancellationToken))).AsList();

        return new PagedResult<SuplidorDto>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<SuplidorDto?> GetByIdAsync(int supplierId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        return await GetByIdAsync(connection, supplierId, cancellationToken);
    }

    public async Task<CatalogosSuplidorDto> GetCatalogsAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT codciu AS Codigo, LTRIM(RTRIM(desciu)) AS Descripcion
            FROM Duke_Comun.dbo.cxcdbfciudades WHERE nulo = 0 ORDER BY desciu;

            SELECT codtip AS Codigo, LTRIM(RTRIM(destip)) AS Descripcion
            FROM dbo.cxpdbftipos WHERE nulo = 0 ORDER BY destip;

            SELECT codcon AS Codigo, LTRIM(RTRIM(descon)) AS Descripcion
            FROM dbo.cxpdbfconceptos WHERE nulo = 0 ORDER BY descon;

            SELECT codgas AS Codigo, LTRIM(RTRIM(desgas)) AS Descripcion
            FROM dbo.cxpdbfgastos WHERE nulo = 0 ORDER BY desgas;

            SELECT codtip AS Codigo, LTRIM(RTRIM(destip)) AS Descripcion
            FROM dbo.ncfdbftiposretencion WHERE nulo = 0 ORDER BY destip;

            SELECT LTRIM(RTRIM(codcue)) AS Codigo, LTRIM(RTRIM(descue)) AS Descripcion
            FROM dbo.condbfcatalogo WHERE nulo = 0 ORDER BY codcue;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(sql, cancellationToken: cancellationToken));
        var cities = (await multi.ReadAsync<CatalogoSuplidorDto>()).AsList();
        var types = (await multi.ReadAsync<CatalogoSuplidorDto>()).AsList();
        var concepts = (await multi.ReadAsync<CatalogoSuplidorDto>()).AsList();
        var expenses = (await multi.ReadAsync<CatalogoSuplidorDto>()).AsList();
        var retentionTypes = (await multi.ReadAsync<CatalogoSuplidorDto>()).AsList();
        var accounts = (await multi.ReadAsync<CuentaSuplidorDto>()).AsList();
        return new CatalogosSuplidorDto(cities, types, concepts, expenses, retentionTypes, accounts);
    }

    public async Task<Result<SuplidorDto>> CreateAsync(Suplidor supplier, CancellationToken cancellationToken = default)
    {
        var error = Validate(supplier);
        if (error is not null) return Result<SuplidorDto>.Failure(error);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, "DukeERP:cxpdbfsuplidor:write", cancellationToken);
            if (!await ReferencesAreValidAsync(connection, transaction, supplier, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<SuplidorDto>.Failure(SuplidorErrors.InvalidReference);
            }

            if (await HasDuplicateRncAsync(connection, transaction, null, supplier.RncSup, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<SuplidorDto>.Failure(SuplidorErrors.DuplicateRnc);
            }

            var supplierId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT ISNULL(MAX(codsup), 0) + 1 FROM dbo.cxpdbfsuplidor;",
                transaction: transaction,
                cancellationToken: cancellationToken));

            await connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO dbo.cxpdbfsuplidor
                    (codsup, nomsup, dirsup, telsup, codciu, codtip, codcon, rncsup, celsup, faxsup,
                     emasup, repsup, noitbi, balsup, codgas, nulo, Fecing, cuecon, cuegas, RetIsr,
                     retItbis, refsup, codtipret, suptar, ObsSup)
                VALUES
                    (@CodSup, @NomSup, @DirSup, @TelSup, @CodCiu, @CodTip, @CodCon, @RncSup, @CelSup, @FaxSup,
                     @EmaSup, @RepSup, @NoItbi, 0, @CodGas, 0, GETDATE(), @CueCon, @CueGas, @RetIsr,
                     @RetItbis, @RefSup, @CodTipRet, @SupTar, @ObsSup);
                """, Parameters(supplier, supplierId, 0), transaction, cancellationToken: cancellationToken));

            var created = await GetByIdAsync(connection, supplierId, cancellationToken, transaction);
            await transaction.CommitAsync(cancellationToken);
            return Result<SuplidorDto>.Success(created!);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result<SuplidorDto>> UpdateAsync(int supplierId, Suplidor supplier, CancellationToken cancellationToken = default)
    {
        var error = Validate(supplier);
        if (error is not null) return Result<SuplidorDto>.Failure(error);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, "DukeERP:cxpdbfsuplidor:write", cancellationToken);
            var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.cxpdbfsuplidor WHERE codsup = @SupplierId) THEN 1 ELSE 0 END;",
                new { SupplierId = supplierId }, transaction, cancellationToken: cancellationToken)) == 1;
            if (!exists)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<SuplidorDto>.Failure(SuplidorErrors.NotFound(supplierId));
            }

            if (!await ReferencesAreValidAsync(connection, transaction, supplier, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<SuplidorDto>.Failure(SuplidorErrors.InvalidReference);
            }

            if (supplier.Nulo == 0 && await HasDuplicateRncAsync(connection, transaction, supplierId, supplier.RncSup, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<SuplidorDto>.Failure(SuplidorErrors.DuplicateRnc);
            }

            await connection.ExecuteAsync(new CommandDefinition("""
                UPDATE dbo.cxpdbfsuplidor
                SET nomsup = @NomSup, dirsup = @DirSup, telsup = @TelSup, codciu = @CodCiu,
                    codtip = @CodTip, codcon = @CodCon, rncsup = @RncSup, celsup = @CelSup,
                    faxsup = @FaxSup, emasup = @EmaSup, repsup = @RepSup, noitbi = @NoItbi,
                    codgas = @CodGas, nulo = @Nulo, cuecon = @CueCon, cuegas = @CueGas,
                    RetIsr = @RetIsr, retItbis = @RetItbis, refsup = @RefSup,
                    codtipret = @CodTipRet, suptar = @SupTar, ObsSup = @ObsSup
                WHERE codsup = @CodSup;
                """, Parameters(supplier, supplierId, supplier.Nulo), transaction, cancellationToken: cancellationToken));

            var updated = await GetByIdAsync(connection, supplierId, cancellationToken, transaction);
            await transaction.CommitAsync(cancellationToken);
            return Result<SuplidorDto>.Success(updated!);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result> DeleteAsync(int supplierId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.cxpdbfsuplidor SET nulo = 1 WHERE codsup = @SupplierId AND nulo = 0;",
            new { SupplierId = supplierId },
            cancellationToken: cancellationToken));
        return affected > 0 ? Result.Success() : Result.Failure(SuplidorErrors.NotFound(supplierId));
    }

    private static async Task<SuplidorDto?> GetByIdAsync(
        DbConnection connection,
        int supplierId,
        CancellationToken cancellationToken,
        DbTransaction? transaction = null)
    {
        var sql = $"SELECT {Select} {Joins} WHERE s.codsup = @SupplierId;";
        return await connection.QuerySingleOrDefaultAsync<SuplidorDto>(new CommandDefinition(
            sql,
            new { SupplierId = supplierId },
            transaction,
            cancellationToken: cancellationToken));
    }

    private static async Task<bool> ReferencesAreValidAsync(
        DbConnection connection,
        DbTransaction transaction,
        Suplidor supplier,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CASE WHEN
                EXISTS (SELECT 1 FROM Duke_Comun.dbo.cxcdbfciudades WHERE codciu = @CodCiu AND nulo = 0)
                AND EXISTS (SELECT 1 FROM dbo.cxpdbftipos WHERE codtip = @CodTip AND nulo = 0)
                AND EXISTS (SELECT 1 FROM dbo.cxpdbfconceptos WHERE codcon = @CodCon AND nulo = 0)
                AND EXISTS (SELECT 1 FROM dbo.cxpdbfgastos WHERE codgas = @CodGas AND nulo = 0)
                AND (@CodTipRet IS NULL OR @CodTipRet = 0 OR EXISTS (SELECT 1 FROM dbo.ncfdbftiposretencion WHERE codtip = @CodTipRet AND nulo = 0))
                AND EXISTS (SELECT 1 FROM dbo.condbfcatalogo WHERE LTRIM(RTRIM(codcue)) = @CueCon AND nulo = 0)
                AND EXISTS (SELECT 1 FROM dbo.condbfcatalogo WHERE LTRIM(RTRIM(codcue)) = @CueGas AND nulo = 0)
                THEN 1 ELSE 0 END;
            """;
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new
            {
                supplier.CodCiu,
                supplier.CodTip,
                supplier.CodCon,
                supplier.CodGas,
                supplier.CodTipRet,
                CueCon = supplier.CueCon.Trim(),
                CueGas = supplier.CueGas.Trim()
            },
            transaction,
            cancellationToken: cancellationToken)) == 1;
    }

    private static async Task<bool> HasDuplicateRncAsync(
        DbConnection connection,
        DbTransaction transaction,
        int? supplierId,
        string rnc,
        CancellationToken cancellationToken)
    {
        var normalizedRnc = rnc.Trim();
        if (normalizedRnc.Length == 0) return false;
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM dbo.cxpdbfsuplidor
                WHERE nulo = 0 AND codsup <> COALESCE(@SupplierId, -1)
                  AND UPPER(LTRIM(RTRIM(rncsup))) = UPPER(@Rnc)
            ) THEN 1 ELSE 0 END;
            """;
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { SupplierId = supplierId, Rnc = normalizedRnc },
            transaction,
            cancellationToken: cancellationToken)) == 1;
    }

    private static Error? Validate(Suplidor supplier)
    {
        if (string.IsNullOrWhiteSpace(supplier.NomSup)) return SuplidorErrors.NameRequired;
        if (supplier.NomSup.Trim().Length > 100 || supplier.DirSup.Trim().Length > 100 ||
            supplier.TelSup.Trim().Length > 15 || supplier.CelSup.Trim().Length > 15 ||
            supplier.FaxSup.Trim().Length > 15 || supplier.RncSup.Trim().Length > 15 ||
            supplier.EmaSup.Trim().Length > 100 || supplier.RepSup.Trim().Length > 100 ||
            supplier.CueCon.Trim().Length > 25 || supplier.CueGas.Trim().Length > 25 ||
            (supplier.RefSup?.Trim().Length ?? 0) > 40 || (supplier.ObsSup?.Trim().Length ?? 0) > 1500)
        {
            return SuplidorErrors.FieldTooLong;
        }

        if (!string.IsNullOrWhiteSpace(supplier.EmaSup) && !MailAddress.TryCreate(supplier.EmaSup.Trim(), out _))
        {
            return SuplidorErrors.InvalidEmail;
        }

        if (supplier.Nulo is not 0 and not 1) return SuplidorErrors.InvalidStatus;
        if (supplier.CodCiu <= 0 || supplier.CodTip <= 0 || supplier.CodCon <= 0 || supplier.CodGas <= 0 ||
            string.IsNullOrWhiteSpace(supplier.CueCon) || string.IsNullOrWhiteSpace(supplier.CueGas) ||
            supplier.NoItbi < 0 || supplier.RetIsr < 0 || supplier.RetItbis < 0 || supplier.CodTipRet < 0 || supplier.SupTar < 0)
        {
            return SuplidorErrors.InvalidReference;
        }

        return null;
    }

    private static object Parameters(Suplidor supplier, int supplierId, int status) => new
    {
        CodSup = supplierId,
        NomSup = supplier.NomSup.Trim(),
        DirSup = supplier.DirSup.Trim(),
        TelSup = supplier.TelSup.Trim(),
        supplier.CodCiu,
        supplier.CodTip,
        supplier.CodCon,
        RncSup = supplier.RncSup.Trim(),
        CelSup = supplier.CelSup.Trim(),
        FaxSup = supplier.FaxSup.Trim(),
        EmaSup = supplier.EmaSup.Trim(),
        RepSup = supplier.RepSup.Trim(),
        supplier.NoItbi,
        supplier.CodGas,
        Nulo = status,
        CueCon = supplier.CueCon.Trim(),
        CueGas = supplier.CueGas.Trim(),
        supplier.RetIsr,
        supplier.RetItbis,
        RefSup = supplier.RefSup?.Trim(),
        supplier.CodTipRet,
        supplier.SupTar,
        ObsSup = supplier.ObsSup?.Trim()
    };
}
