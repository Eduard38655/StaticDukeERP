using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.NCF;
using DukeERP.Domain.Entities;

namespace DukeERP.Infrastructure.Modules.NCF;

public sealed class NCFQueries(ISqlConnectionFactory sqlConnectionFactory) : INCFQueries
{
    public Task<PagedResult<NcfEncfSecuenciaDto>> GetAllData(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default) =>
        GetPageAsync<NcfEncfSecuenciaDto>(
            """
            SELECT
                id_registro AS IdRegistro,
                Fecha,
                hora AS Hora,
                numero_solicitud AS NumeroSolicitud,
                numero_autorizacion AS NumeroAutorizacion,
                Tipo_ncf AS TipoNcf,
                Serie,
                ncf_aprobados AS NcfAprobados,
                inicio AS Inicio,
                fin AS Fin,
                secuencia AS Secuencia,
                fec_ven_ncf AS FecVenNcf,
                usuario AS Usuario,
                fecha_registro AS FechaRegistro,
                nulo AS Nulo
            FROM dbo.ncfdbfencf_secuencia
            WHERE @Search IS NULL
                OR CONVERT(varchar(20), id_registro) LIKE @Search
                OR Tipo_ncf LIKE @Search
                OR numero_autorizacion LIKE @Search
            ORDER BY id_registro
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """,
            """
            SELECT COUNT(*)
            FROM dbo.ncfdbfencf_secuencia
            WHERE @Search IS NULL
                OR CONVERT(varchar(20), id_registro) LIKE @Search
                OR Tipo_ncf LIKE @Search
                OR numero_autorizacion LIKE @Search;
            """,
            search,
            page,
            pageSize,
            cancellationToken);

    public async Task<(NcfEncfSecuenciaDto, bool Success, string Message)> CreateDataAsync(
        NcfEncfSecuenciaDto dto,
        CancellationToken cancellationToken = default)
    {
        if (dto.NcfAprobados <= 0 || dto.Inicio <= 0 || dto.Fin < dto.Inicio ||
            dto.Secuencia < dto.Inicio || dto.Secuencia > dto.Fin)
        {
            return (dto, false, "El rango de la secuencia no es válido.");
        }

        await using var connection =
            await sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction =
            await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var exists = await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(
                "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.ncfdbfencf_secuencia WITH (UPDLOCK, HOLDLOCK) WHERE id_registro = @IdRegistro) THEN 1 ELSE 0 END;",
                new { dto.IdRegistro },
                transaction,
                cancellationToken: cancellationToken));
        if (exists)
        {
            await transaction.RollbackAsync(cancellationToken);
            return (dto, false, "Ya existe una secuencia con ese identificador.");
        }

        var overlapsExistingRange = await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(
                """
                SELECT CASE WHEN EXISTS (
                    SELECT 1
                    FROM dbo.ncfdbfencf_secuencia WITH (UPDLOCK, HOLDLOCK)
                    WHERE Tipo_ncf = @TipoNcf
                        AND Serie = @Serie
                        AND inicio <= @Fin
                        AND fin >= @Inicio
                ) THEN 1 ELSE 0 END;
                """,
                dto,
                transaction,
                cancellationToken: cancellationToken));
        if (overlapsExistingRange)
        {
            await transaction.RollbackAsync(cancellationToken);
            return (dto, false, "El rango de la secuencia se solapa con otro rango autorizado.");
        }

        const string sql = """
            INSERT INTO dbo.ncfdbfencf_secuencia
                (id_registro, Fecha, hora, numero_solicitud, numero_autorizacion, Tipo_ncf, Serie,
                 ncf_aprobados, inicio, fin, secuencia, fec_ven_ncf, usuario, fecha_registro, nulo)
            VALUES
                (@IdRegistro, @Fecha, @Hora, @NumeroSolicitud, @NumeroAutorizacion, @TipoNcf, @Serie,
                 @NcfAprobados, @Inicio, @Fin, @Secuencia, @FecVenNcf, @Usuario, @FechaRegistro, @Nulo);
            """;
        await connection.ExecuteAsync(new CommandDefinition(
            sql,
            dto,
            transaction,
            cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return (dto, true, "La secuencia fue creada correctamente.");
    }

    public Task<PagedResult<GendbfNcfSaltosDto>> GetAllDataSaltos(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default) =>
        GetPageAsync<GendbfNcfSaltosDto>(
            """
            SELECT ncf AS Ncf, usado AS Usado
            FROM dbo.gendbfncf_saltos
            WHERE @Search IS NULL OR ncf LIKE @Search
            ORDER BY ncf
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """,
            """
            SELECT COUNT(*)
            FROM dbo.gendbfncf_saltos
            WHERE @Search IS NULL OR ncf LIKE @Search;
            """,
            search,
            page,
            pageSize,
            cancellationToken);

    public Task<GendbfNcfSaltosDto?> GetDataSalstosByIdAsync(
        string id,
        CancellationToken cancellationToken = default) =>
        GetByIdAsync<GendbfNcfSaltosDto>(
            "SELECT ncf AS Ncf, usado AS Usado FROM dbo.gendbfncf_saltos WHERE ncf = @Id;",
            id,
            cancellationToken);

    public async Task<(GendbfNcfSaltosDto, bool Success, string Message)> CreateDataSaltosAsync(
        GendbfNcfSaltosDto dto,
        CancellationToken cancellationToken = default)
    {
        await using var connection =
            await sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction =
            await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var count = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                "SELECT COUNT(*) FROM dbo.gendbfncf_saltos WITH (UPDLOCK, HOLDLOCK) WHERE ncf = @Ncf;",
                dto,
                transaction,
                cancellationToken: cancellationToken));
        if (count != 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return (dto, false, "Ya existe un registro para ese NCF.");
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO dbo.gendbfncf_saltos (ncf, usado) VALUES (@Ncf, @Usado);",
            dto,
            transaction,
            cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return (dto, true, "El salto de NCF fue creado correctamente.");
    }

    public Task<(bool Success, string Message)> UpdateDataSaltosAsync(
        GendbfNcfSaltosDto dto,
        CancellationToken cancellationToken = default) =>
        UpdateUniqueAsync(
            "dbo.gendbfncf_saltos",
            "ncf",
            dto.Ncf,
            "UPDATE dbo.gendbfncf_saltos SET usado = @Usado WHERE ncf = @Id;",
            new { dto.Usado },
            cancellationToken);

    public Task<(bool Success, string Message)> DeleteDataSaltosAsync(
        string id,
        CancellationToken cancellationToken = default) =>
        DeleteUniqueAsync("dbo.gendbfncf_saltos", "ncf", id, cancellationToken);

    public Task<PagedResult<NcfEncfTiposDto>> GetAllDataTipos(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default) =>
        GetPageAsync<NcfEncfTiposDto>(
            """
            SELECT
                tipo_NCF AS TipoNcf,
                serie AS Serie,
                descripcion AS Descripcion,
                UsoVentas AS UsoVentas,
                alerta_restando AS AlertaRestando,
                Pedir_fecha AS PedirFecha,
                NoEnviar AS NoEnviar
            FROM dbo.ncfdbfencf_tipos
            WHERE @Search IS NULL
                OR tipo_NCF LIKE @Search
                OR descripcion LIKE @Search
            ORDER BY tipo_NCF
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """,
            """
            SELECT COUNT(*)
            FROM dbo.ncfdbfencf_tipos
            WHERE @Search IS NULL
                OR tipo_NCF LIKE @Search
                OR descripcion LIKE @Search;
            """,
            search,
            page,
            pageSize,
            cancellationToken);

    public Task<NcfEncfTiposDto?> GetDataTiposByIdAsync(
        string id,
        CancellationToken cancellationToken = default) =>
        GetByIdAsync<NcfEncfTiposDto>(
            """
            SELECT
                tipo_NCF AS TipoNcf,
                serie AS Serie,
                descripcion AS Descripcion,
                UsoVentas AS UsoVentas,
                alerta_restando AS AlertaRestando,
                Pedir_fecha AS PedirFecha,
                NoEnviar AS NoEnviar
            FROM dbo.ncfdbfencf_tipos
            WHERE tipo_NCF = @Id;
            """,
            id,
            cancellationToken);

    public Task<(NcfEncfTiposDto, bool Success, string Message)> CreateDataTiposAsync(
        NcfEncfTiposDto dto,
        CancellationToken cancellationToken = default) =>
        CreateAsync(
            """
            INSERT INTO dbo.ncfdbfencf_tipos
                (tipo_NCF, serie, descripcion, UsoVentas, alerta_restando, Pedir_fecha, NoEnviar)
            VALUES
                (@TipoNcf, @Serie, @Descripcion, @UsoVentas, @AlertaRestando, @PedirFecha, @NoEnviar);
            """,
            dto,
            "El tipo de NCF fue creado correctamente.",
            cancellationToken);

    public Task<(bool Success, string Message)> UpdateDataTiposAsync(
        NcfEncfTiposDto dto,
        CancellationToken cancellationToken = default) =>
        UpdateAsync(
            """
            UPDATE dbo.ncfdbfencf_tipos
            SET serie = @Serie,
                descripcion = @Descripcion,
                UsoVentas = @UsoVentas,
                alerta_restando = @AlertaRestando,
                Pedir_fecha = @PedirFecha,
                NoEnviar = @NoEnviar
            WHERE tipo_NCF = @TipoNcf;
            """,
            dto,
            cancellationToken);

    public Task<(bool Success, string Message)> DeleteDataTiposAsync(
        string id,
        CancellationToken cancellationToken = default) =>
        DeleteAsync("DELETE FROM dbo.ncfdbfencf_tipos WHERE tipo_NCF = @Id;", id, cancellationToken);

    public Task<PagedResult<NcfTiposRetencionDto>> GetAllDataRetencion(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default) =>
        GetPageAsync<NcfTiposRetencionDto>(
            """
            SELECT codtip AS Codtip, destip AS Destip, nulo AS Nulo
            FROM dbo.ncfdbftiposretencion
            WHERE @Search IS NULL
                OR CONVERT(varchar(20), codtip) LIKE @Search
                OR destip LIKE @Search
            ORDER BY codtip
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """,
            """
            SELECT COUNT(*)
            FROM dbo.ncfdbftiposretencion
            WHERE @Search IS NULL
                OR CONVERT(varchar(20), codtip) LIKE @Search
                OR destip LIKE @Search;
            """,
            search,
            page,
            pageSize,
            cancellationToken);

    public Task<NcfTiposRetencionDto?> GetDataRetencionByIdAsync(
        int id,
        CancellationToken cancellationToken = default) =>
        GetByIdAsync<NcfTiposRetencionDto>(
            """
            SELECT codtip AS Codtip, destip AS Destip, nulo AS Nulo
            FROM dbo.ncfdbftiposretencion
            WHERE codtip = @Id;
            """,
            id,
            cancellationToken);

    public Task<(NcfTiposRetencionDto, bool Success, string Message)> CreateDataRetencionAsync(
        NcfTiposRetencionDto dto,
        CancellationToken cancellationToken = default) =>
        CreateAsync(
            "INSERT INTO dbo.ncfdbftiposretencion (codtip, destip, nulo) VALUES (@Codtip, @Destip, @Nulo);",
            dto,
            "El tipo de retención fue creado correctamente.",
            cancellationToken);

    public Task<(bool Success, string Message)> UpdateDataRetencionAsync(
        NcfTiposRetencionDto dto,
        CancellationToken cancellationToken = default) =>
        UpdateAsync(
            "UPDATE dbo.ncfdbftiposretencion SET destip = @Destip, nulo = @Nulo WHERE codtip = @Codtip;",
            dto,
            cancellationToken);

    public Task<(bool Success, string Message)> DeleteDataRetencionAsync(
        int id,
        CancellationToken cancellationToken = default) =>
        DeleteAsync("DELETE FROM dbo.ncfdbftiposretencion WHERE codtip = @Id;", id, cancellationToken);

    public Task<PagedResult<GendbfNcfDto>> GetAllDataNcf(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default) =>
        GetPageAsync<GendbfNcfDto>(
            """
            SELECT
                numero AS Numero,
                tipo_ncf AS TipoNcf,
                descripcion AS Descripcion,
                serie AS Serie,
                secuencia AS Secuencia,
                final AS Final,
                Fec_Ven_Ncf AS FecVenNcf,
                UsoVentas AS UsoVentas,
                alerta_restando AS AlertaRestando
            FROM dbo.gendbfncf
            WHERE @Search IS NULL
                OR CONVERT(varchar(20), numero) LIKE @Search
                OR tipo_ncf LIKE @Search
                OR descripcion LIKE @Search
            ORDER BY numero
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """,
            """
            SELECT COUNT(*)
            FROM dbo.gendbfncf
            WHERE @Search IS NULL
                OR CONVERT(varchar(20), numero) LIKE @Search
                OR tipo_ncf LIKE @Search
                OR descripcion LIKE @Search;
            """,
            search,
            page,
            pageSize,
            cancellationToken);

    public Task<GendbfNcfDto?> GetDataNcfByIdAsync(
        int id,
        CancellationToken cancellationToken = default) =>
        GetByIdAsync<GendbfNcfDto>(
            """
            SELECT
                numero AS Numero,
                tipo_ncf AS TipoNcf,
                descripcion AS Descripcion,
                serie AS Serie,
                secuencia AS Secuencia,
                final AS Final,
                Fec_Ven_Ncf AS FecVenNcf,
                UsoVentas AS UsoVentas,
                alerta_restando AS AlertaRestando
            FROM dbo.gendbfncf
            WHERE numero = @Id;
            """,
            id,
            cancellationToken);

    public Task<(GendbfNcfDto, bool Success, string Message)> CreateDataNcfAsync(
        GendbfNcfDto dto,
        CancellationToken cancellationToken = default) =>
        CreateAsync(
            """
            INSERT INTO dbo.gendbfncf
                (numero, tipo_ncf, descripcion, serie, secuencia, final, Fec_Ven_Ncf, UsoVentas, alerta_restando)
            VALUES
                (@Numero, @TipoNcf, @Descripcion, @Serie, @Secuencia, @Final, @FecVenNcf, @UsoVentas, @AlertaRestando);
            """,
            dto,
            "El registro NCF fue creado correctamente.",
            cancellationToken);

    public Task<(bool Success, string Message)> UpdateDataNcfAsync(
        GendbfNcfDto dto,
        CancellationToken cancellationToken = default) =>
        UpdateAsync(
            """
            UPDATE dbo.gendbfncf
            SET tipo_ncf = @TipoNcf,
                descripcion = @Descripcion,
                serie = @Serie,
                secuencia = @Secuencia,
                final = @Final,
                Fec_Ven_Ncf = @FecVenNcf,
                UsoVentas = @UsoVentas,
                alerta_restando = @AlertaRestando
            WHERE numero = @Numero;
            """,
            dto,
            cancellationToken);

    public Task<(bool Success, string Message)> DeleteDataNcfAsync(
        int id,
        CancellationToken cancellationToken = default) =>
        DeleteAsync("DELETE FROM dbo.gendbfncf WHERE numero = @Id;", id, cancellationToken);

    public Task<PagedResult<(Ncf606Dto Header, NcfDet606Dto Detail)>> GetAllNcf606(
        string period,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default) =>
        GetNcf606PageAsync(period, page, pageSize, cancellationToken);

    public Task<PagedResult<(Ncf607Dto Header, NcfDet607Dto Detail)>> GetAllNcf607(
        string period,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default) =>
        GetNcf607PageAsync(period, page, pageSize, cancellationToken);

    public Task<PagedResult<(Ncf608Dto Header, NcfDet608Dto Detail)>> GetAllNcf608(
        string period,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default) =>
        GetNcf608PageAsync(period, page, pageSize, cancellationToken);

    public async Task<PagedResult<ElectronicFiscalDocumentDto>> GetElectronicFiscalDocumentsAsync(
        DateTime? startDate,
        DateTime? endDate,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        const string dataSql = """
            SELECT
                idregistro AS IdRegistro,
                documento AS Documento,
                trackid AS TrackId,
                id_encf AS IdEncf,
                Origen AS Origen,
                estado AS Estado,
                encf AS Encf,
                url AS Url,
                mensaje AS Mensaje,
                fecha AS Fecha,
                fecha_ultima_actualizacion AS FechaUltimaActualizacion,
                fecha_firma AS FechaFirma,
                fecha_recepcion AS FechaRecepcion
            FROM dbo.gendbfencf_respuesta
            WHERE (@StartDate IS NULL OR fecha >= @StartDate)
                AND (@EndDate IS NULL OR fecha < DATEADD(day, 1, @EndDate))
                AND (
                    @Search IS NULL
                    OR documento LIKE @Search
                    OR encf LIKE @Search
                    OR trackid LIKE @Search
                )
            ORDER BY fecha DESC, idregistro DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        const string countSql = """
            SELECT COUNT(*)
            FROM dbo.gendbfencf_respuesta
            WHERE (@StartDate IS NULL OR fecha >= @StartDate)
                AND (@EndDate IS NULL OR fecha < DATEADD(day, 1, @EndDate))
                AND (
                    @Search IS NULL
                    OR documento LIKE @Search
                    OR encf LIKE @Search
                    OR trackid LIKE @Search
                );
            """;
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";
        var parameters = new
        {
            StartDate = startDate?.Date,
            EndDate = endDate?.Date,
            Search = normalizedSearch,
            Offset = (long)(page - 1) * pageSize,
            PageSize = pageSize
        };

        await using var connection =
            await sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        // Los mensajes legacy incluyen «Token: eyJ…» y los RFCE guardan el JWT como trackid: se ocultan (SPEC 13).
        var items = (await connection.QueryAsync<ElectronicFiscalDocumentDto>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).Select(SinTokens).ToList();
        var totalItems = await connection.QuerySingleAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: cancellationToken));
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<ElectronicFiscalDocumentDto>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<ElectronicFiscalDocumentDto?> GetElectronicFiscalDocumentByTrackIdAsync(
        string trackId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT TOP (1)
                idregistro AS IdRegistro,
                documento AS Documento,
                trackid AS TrackId,
                id_encf AS IdEncf,
                Origen AS Origen,
                estado AS Estado,
                encf AS Encf,
                url AS Url,
                mensaje AS Mensaje,
                fecha AS Fecha,
                fecha_ultima_actualizacion AS FechaUltimaActualizacion,
                fecha_firma AS FechaFirma,
                fecha_recepcion AS FechaRecepcion
            FROM dbo.gendbfencf_respuesta
            WHERE trackid = @TrackId
            ORDER BY fecha_ultima_actualizacion DESC, fecha DESC, idregistro DESC;
            """;
        await using var connection =
            await sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var document = await connection.QuerySingleOrDefaultAsync<ElectronicFiscalDocumentDto>(
            new CommandDefinition(sql, new { TrackId = trackId }, cancellationToken: cancellationToken));
        return document is null ? null : SinTokens(document);
    }

    internal static ElectronicFiscalDocumentDto SinTokens(ElectronicFiscalDocumentDto document) => new()
    {
        IdRegistro = document.IdRegistro,
        Documento = document.Documento,
        TrackId = document.TrackId is null ? null : DukeERP.Application.Modules.Ecf.EcfRedaccion.TrackId(document.TrackId),
        IdEncf = document.IdEncf,
        Origen = document.Origen,
        Estado = document.Estado,
        Encf = document.Encf,
        Url = document.Url,
        Mensaje = DukeERP.Application.Modules.Ecf.EcfRedaccion.Texto(document.Mensaje),
        Fecha = document.Fecha,
        FechaUltimaActualizacion = document.FechaUltimaActualizacion,
        FechaFirma = document.FechaFirma,
        FechaRecepcion = document.FechaRecepcion,
    };

    private async Task<PagedResult<T>> GetPageAsync<T>(
        string dataSql,
        string countSql,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";
        var parameters = new
        {
            Search = normalizedSearch,
            Offset = (long)(page - 1) * pageSize,
            PageSize = pageSize
        };
        await using var connection =
            await sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var items = (await connection.QueryAsync<T>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();
        var totalItems = await connection.QuerySingleAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: cancellationToken));
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<T>(items, page, pageSize, totalItems, totalPages);
    }

    private async Task<T?> GetByIdAsync<T>(
        string sql,
        object id,
        CancellationToken cancellationToken)
    {
        await using var connection =
            await sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<T>(
            new CommandDefinition(sql, new { Id = id }, cancellationToken: cancellationToken));
    }

    private async Task<(T, bool Success, string Message)> CreateAsync<T>(
        string sql,
        T dto,
        string successMessage,
        CancellationToken cancellationToken)
    {
        await using var connection =
            await sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            sql,
            dto,
            cancellationToken: cancellationToken));
        return (dto, true, successMessage);
    }

    private async Task<(bool Success, string Message)> UpdateAsync<T>(
        string sql,
        T dto,
        CancellationToken cancellationToken)
    {
        await using var connection =
            await sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            sql,
            dto,
            cancellationToken: cancellationToken));
        return affected == 1
            ? (true, "El registro fue actualizado correctamente.")
            : (false, "No se encontró el registro para actualizar.");
    }

    private async Task<(bool Success, string Message)> DeleteAsync(
        string sql,
        object id,
        CancellationToken cancellationToken)
    {
        await using var connection =
            await sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { Id = id },
            cancellationToken: cancellationToken));
        return affected == 1
            ? (true, "El registro fue eliminado correctamente.")
            : (false, "No se encontró el registro para eliminar.");
    }

    private async Task<(bool Success, string Message)> UpdateUniqueAsync(
        string table,
        string keyColumn,
        string id,
        string updateSql,
        object updateParameters,
        CancellationToken cancellationToken)
    {
        await using var connection =
            await sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction =
            await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var count = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) FROM {table} WITH (UPDLOCK, HOLDLOCK) WHERE {keyColumn} = @Id;",
            new { Id = id },
            transaction,
            cancellationToken: cancellationToken));
        if (count != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return (false, count == 0
                ? "No se encontró el registro para actualizar."
                : "No se puede actualizar porque la clave identifica más de un registro.");
        }

        var parameters = new DynamicParameters(updateParameters);
        parameters.Add("Id", id);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            updateSql,
            parameters,
            transaction,
            cancellationToken: cancellationToken));
        if (affected != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return (false, "No se pudo actualizar exactamente un registro.");
        }

        await transaction.CommitAsync(cancellationToken);
        return (true, "El registro fue actualizado correctamente.");
    }

    private async Task<(bool Success, string Message)> DeleteUniqueAsync(
        string table,
        string keyColumn,
        string id,
        CancellationToken cancellationToken)
    {
        await using var connection =
            await sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction =
            await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var count = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) FROM {table} WITH (UPDLOCK, HOLDLOCK) WHERE {keyColumn} = @Id;",
            new { Id = id },
            transaction,
            cancellationToken: cancellationToken));
        if (count != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return (false, count == 0
                ? "No se encontró el registro para eliminar."
                : "No se puede eliminar porque la clave identifica más de un registro.");
        }

        var affected = await connection.ExecuteAsync(new CommandDefinition(
            $"DELETE FROM {table} WHERE {keyColumn} = @Id;",
            new { Id = id },
            transaction,
            cancellationToken: cancellationToken));
        if (affected != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return (false, "No se pudo eliminar exactamente un registro.");
        }

        await transaction.CommitAsync(cancellationToken);
        return (true, "El registro fue eliminado correctamente.");
    }

    private async Task<PagedResult<(Ncf606Dto Header, NcfDet606Dto Detail)>> GetNcf606PageAsync(
        string period,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        const string dataSql = """
            SELECT
                h.numreg AS Numreg, h.rncemp AS RncEmp, h.fecreg AS Fecreg, h.perenv AS Perenv,
                h.canreg AS Canreg, h.nomemp AS NomEmp, h.totreg AS Totreg, h.totitb AS Totitb,
                h.codusu AS Codusu, h.totretitb AS Totretitb, h.totretisr AS Totretisr,
                d.numreg AS DetailStart, d.rncsup AS RncSup, d.tipfac AS Tipfac, d.fecfac AS Fecfac,
                d.monfac AS Monfac, d.monitb AS Monitb, d.ordreg AS Ordreg, d.tipobs AS Tipobs,
                d.fecpag AS Fecpag, d.itbret AS Itbret, d.commod AS Commod, d.numdoc AS Numdoc,
                d.reffac AS Reffac, d.tipreg AS Tipreg, d.nomsup AS NomSup, d.tipo AS Tipo,
                d.totret AS Totret, d.forpag AS Forpag, d.monpro AS Monpro, d.monotros AS Monotros,
                d.monimpsel AS Monimpsel, d.monisrper AS Monisrper, d.codtipret AS Codtipret,
                d.monitbcom AS Monitbcom, d.monitbade AS Monitbade, d.monitbcos AS Monitbcos,
                d.monitbpro AS Monitbpro, d.montobie AS Montobie, d.montoser AS Montoser,
                d.isrret AS Isrret, d.ncfreg AS Ncfreg,
                d.itbis_proporcionalidad AS ItbisProporcionalidad
            FROM dbo.ncfdbf606 AS h
            INNER JOIN dbo.ncfdbfdet606 AS d ON d.numreg = h.numreg
            WHERE h.perenv = @Period
            ORDER BY h.numreg, d.ordreg
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        const string countSql = """
            SELECT COUNT(*)
            FROM dbo.ncfdbf606 AS h
            INNER JOIN dbo.ncfdbfdet606 AS d ON d.numreg = h.numreg
            WHERE h.perenv = @Period;
            """;
        return await GetReportPageAsync<Ncf606Dto, NcfDet606Dto>(
            dataSql,
            countSql,
            period,
            page,
            pageSize,
            (header, detail) =>
            {
                detail.Numreg = header.Numreg;
                return (header, detail);
            },
            cancellationToken);
    }

    private async Task<PagedResult<(Ncf607Dto Header, NcfDet607Dto Detail)>> GetNcf607PageAsync(
        string period,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        const string dataSql = """
            SELECT
                h.numreg AS Numreg, h.rncemp AS RncEmp, h.fecreg AS Fecreg, h.perenv AS Perenv,
                h.canreg AS Canreg, h.nomemp AS NomEmp, h.totreg AS Totreg, h.totitb AS Totitb,
                h.codusu AS Codusu,
                d.numreg AS DetailStart, d.rnccli AS RncCli, d.tipreg AS Tipreg, d.fecfac AS Fecfac,
                d.ncfreg AS Ncfreg, d.ncfmod AS Ncfmod, d.monitb AS Monitb, d.monfac AS Monfac,
                d.ordreg AS Ordreg, d.numref AS Numref, d.tiptra AS Tiptra, d.nomcli AS NomCli,
                d.tipo_ingreso AS TipoIngreso, d.fecha_retencion AS FechaRetencion,
                d.itbis_retenido AS ItbisRetenido, d.itbis_percibido AS ItbisPercibido,
                d.Retencion_Renta AS RetencionRenta, d.isr_percibido AS IsrPercibido,
                d.selectivo_consumo AS SelectivoConsumo, d.Otros_impuestos_tasa AS OtrosImpuestosTasa,
                d.Propina_ley AS PropinaLey, d.venta_Efectivo AS VentaEfectivo,
                d.venta_cheque AS VentaCheque, d.venta_Tarjeta AS VentaTarjeta,
                d.venta_credito AS VentaCredito, d.venta_Bonos AS VentaBonos,
                d.venta_Permuta AS VentaPermuta, d.venta_Otras_formas AS VentaOtrasFormas
            FROM dbo.ncfdbf607 AS h
            INNER JOIN dbo.ncfdbfdet607 AS d ON d.numreg = h.numreg
            WHERE h.perenv = @Period
            ORDER BY h.numreg, d.ordreg
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        const string countSql = """
            SELECT COUNT(*)
            FROM dbo.ncfdbf607 AS h
            INNER JOIN dbo.ncfdbfdet607 AS d ON d.numreg = h.numreg
            WHERE h.perenv = @Period;
            """;
        return await GetReportPageAsync<Ncf607Dto, NcfDet607Dto>(
            dataSql,
            countSql,
            period,
            page,
            pageSize,
            (header, detail) =>
            {
                detail.Numreg = header.Numreg;
                return (header, detail);
            },
            cancellationToken);
    }

    private async Task<PagedResult<(Ncf608Dto Header, NcfDet608Dto Detail)>> GetNcf608PageAsync(
        string period,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        const string dataSql = """
            SELECT
                h.numreg AS Numreg, h.rncemp AS RncEmp, h.fecreg AS Fecreg, h.perenv AS Perenv,
                h.canreg AS Canreg, h.nomemp AS NomEmp, h.codusu AS Codusu,
                d.numreg AS DetailStart, d.fecfac AS Fecfac, d.ncfreg AS Ncfreg,
                d.ordreg AS Ordreg, d.numfac AS Numfac, d.CodTip AS CodTip, d.nomncf AS NomNcf,
                d.notcan AS Notcan, d.Feccan AS Feccan
            FROM dbo.ncfdbf608 AS h
            INNER JOIN dbo.ncfdbfdet608 AS d ON d.numreg = h.numreg
            WHERE h.perenv = @Period
            ORDER BY h.numreg, d.ordreg
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        const string countSql = """
            SELECT COUNT(*)
            FROM dbo.ncfdbf608 AS h
            INNER JOIN dbo.ncfdbfdet608 AS d ON d.numreg = h.numreg
            WHERE h.perenv = @Period;
            """;
        return await GetReportPageAsync<Ncf608Dto, NcfDet608Dto>(
            dataSql,
            countSql,
            period,
            page,
            pageSize,
            (header, detail) =>
            {
                detail.Numreg = header.Numreg;
                return (header, detail);
            },
            cancellationToken);
    }

    private async Task<PagedResult<(THeader Header, TDetail Detail)>> GetReportPageAsync<THeader, TDetail>(
        string dataSql,
        string countSql,
        string period,
        int page,
        int pageSize,
        Func<THeader, TDetail, (THeader Header, TDetail Detail)> map,
        CancellationToken cancellationToken)
        where THeader : class
        where TDetail : class
    {
        var parameters = new
        {
            Period = period,
            Offset = (long)(page - 1) * pageSize,
            PageSize = pageSize
        };
        await using var connection =
            await sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var items = (await connection.QueryAsync<THeader, TDetail, (THeader Header, TDetail Detail)>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken),
            map,
            splitOn: "DetailStart")).AsList();
        var totalItems = await connection.QuerySingleAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: cancellationToken));
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<(THeader Header, TDetail Detail)>(
            items,
            page,
            pageSize,
            totalItems,
            totalPages);
    }
}
