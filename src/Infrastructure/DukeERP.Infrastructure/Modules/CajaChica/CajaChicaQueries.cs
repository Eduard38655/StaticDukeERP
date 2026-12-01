using System.Data;
using System.Globalization;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.CajaChica;
using DukeERP.Application.Modules.Common;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.CajaChica;

public sealed class CajaChicaQueries : ICajaChicaQueries
{
    private readonly ISqlConnectionFactory _connectionFactory;

    public CajaChicaQueries(ISqlConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public async Task<PagedResult<GastoCajaChica>> GetGastosAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        const string sql = """
            SELECT
                numreg AS Numreg,
                fecreg AS Fecreg,
                nomsup AS Nomsup,
                refreg AS Refreg,
                totreg AS Totreg,
                codcue AS Codcue,
                notreg AS Notreg,
                nulo AS Nulo,
                codusu AS Codusu,
                descon AS Descon,
                codcon AS Codcon,
                ncfreg AS Ncfreg,
                sucursal AS Sucursal,
                descue AS Descue
            FROM dbo.View_cajdbfgastos
            WHERE nulo = 0
              AND (@Search IS NULL
                   OR numreg LIKE '%' + @Search + '%'
                   OR nomsup LIKE '%' + @Search + '%'
                   OR descon LIKE '%' + @Search + '%'
                   OR ncfreg LIKE '%' + @Search + '%')
            ORDER BY fecreg DESC, numreg DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;

            SELECT COUNT(*)
            FROM dbo.View_cajdbfgastos
            WHERE nulo = 0
              AND (@Search IS NULL
                   OR numreg LIKE '%' + @Search + '%'
                   OR nomsup LIKE '%' + @Search + '%'
                   OR descon LIKE '%' + @Search + '%'
                   OR ncfreg LIKE '%' + @Search + '%');
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        using var results = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            new { Search = normalizedSearch, Offset = offset, PageSize = pageSize },
            cancellationToken: cancellationToken));

        var items = (await results.ReadAsync<GastoCajaChica>()).AsList();
        var totalItems = await results.ReadSingleAsync<int>();
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<GastoCajaChica>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<PagedResult<GastoElegibleCajaChica>> GetGastosElegiblesAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        const string sql = """
            SELECT
                numreg AS Numreg,
                fecreg AS Fecreg,
                ncfreg AS Ncfreg,
                totreg AS Totreg,
                nomsup AS Nomsup,
                codsup AS Codsup,
                numrep AS Numrep,
                sucursal AS Sucursal
            FROM dbo.view_cajdbfregistros
            WHERE nulo = 0
              AND numrep = 0
              AND (@Search IS NULL
                   OR numreg LIKE '%' + @Search + '%'
                   OR ncfreg LIKE '%' + @Search + '%'
                   OR nomsup LIKE '%' + @Search + '%')
            ORDER BY fecreg, numreg
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;

            SELECT COUNT(*)
            FROM dbo.view_cajdbfregistros
            WHERE nulo = 0
              AND numrep = 0
              AND (@Search IS NULL
                   OR numreg LIKE '%' + @Search + '%'
                   OR ncfreg LIKE '%' + @Search + '%'
                   OR nomsup LIKE '%' + @Search + '%');
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        using var results = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            new { Search = normalizedSearch, Offset = offset, PageSize = pageSize },
            cancellationToken: cancellationToken));

        var items = (await results.ReadAsync<GastoElegibleCajaChica>()).AsList();
        var totalItems = await results.ReadSingleAsync<int>();
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<GastoElegibleCajaChica>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<PagedResult<ReposicionCajaChica>> GetReposicionesAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        const string sql = """
            SELECT
                numrep AS Numrep,
                fecreg AS Fecreg,
                totreg AS Totreg,
                nulo AS Nulo,
                regban AS Regban,
                codusu AS Codusu,
                codban AS Codban,
                sucursal AS Sucursal,
                cuecon AS Cuecon,
                desreg AS Desreg,
                estreg AS Estreg,
                numegr AS Numegr,
                desban AS Desban,
                numcue AS Numcue,
                codcue AS Codcue,
                numche AS Numche,
                codtra AS Codtra
            FROM dbo.View_caj_reposicion
            WHERE nulo = 0
              AND (@Search IS NULL
                   OR CAST(numrep AS varchar(20)) LIKE '%' + @Search + '%'
                   OR desban LIKE '%' + @Search + '%'
                   OR numegr LIKE '%' + @Search + '%')
            ORDER BY fecreg DESC, numrep DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;

            SELECT COUNT(*)
            FROM dbo.View_caj_reposicion
            WHERE nulo = 0
              AND (@Search IS NULL
                   OR CAST(numrep AS varchar(20)) LIKE '%' + @Search + '%'
                   OR desban LIKE '%' + @Search + '%'
                   OR numegr LIKE '%' + @Search + '%');
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        using var results = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            new { Search = normalizedSearch, Offset = offset, PageSize = pageSize },
            cancellationToken: cancellationToken));

        var items = (await results.ReadAsync<ReposicionCajaChica>()).AsList();
        var totalItems = await results.ReadSingleAsync<int>();
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<ReposicionCajaChica>(items, page, pageSize, totalItems, totalPages);
    }

    public Task<(string Message, bool Success)> CrearGastoAsync(
        GastoCajaChicaCommand gasto,
        CancellationToken cancellationToken = default) =>
        GuardarGastoAsync(string.Empty, gasto, "INSERTAR", cancellationToken);

    public Task<(string Message, bool Success)> ActualizarGastoAsync(
        string numero,
        GastoCajaChicaCommand gasto,
        CancellationToken cancellationToken = default) =>
        GuardarGastoAsync(numero, gasto, "MODIFICAR", cancellationToken);

    public async Task<(string Message, bool Success)> CancelarGastoAsync(
        string numero,
        int usuario,
        string motivo,
        CancellationToken cancellationToken = default)
    {
        if (usuario <= 0) return ("No se pudo identificar al usuario.", false);
        var nota = (motivo ?? string.Empty).Trim();
        if (nota.Length is 0 or > 100) return ("Indique el motivo de la cancelación (hasta 100 caracteres).", false);

        // Sin procedimiento legacy de cancelación: transacción con sp_getapplock. Un gasto ya procesado
        // (pa_caj_procesar_gastos_menores le asigna ncfreg) o repuesto no puede cancelarse.
        const string sql = """
            UPDATE dbo.cajdbfgastos
            SET nulo = 1,
                feccan = CAST(GETDATE() AS date),
                notcan = @Motivo,
                usucan = @Usuario
            WHERE numreg = @Numero
              AND nulo = 0
              AND LTRIM(RTRIM(ISNULL(ncfreg, ''))) = '';
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await SqlApplicationLock.AcquireAsync(connection, transaction, $"DukeERP:caja:gasto:{numero.Trim()}", cancellationToken);
        var rowsAffected = await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { Numero = numero.Trim(), Usuario = usuario, Motivo = nota },
            transaction,
            cancellationToken: cancellationToken));
        if (rowsAffected == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return ("No se encontró un gasto activo y sin procesar con ese número.", false);
        }

        await transaction.CommitAsync(cancellationToken);
        return ($"Gasto {numero.Trim()} cancelado correctamente.", true);
    }

    public async Task<(string Message, bool Success)> CrearReposicionAsync(
        ReposicionCajaChicaCommand reposicion,
        CancellationToken cancellationToken = default)
    {
        if (reposicion.Detalles.Count == 0)
        {
            return ("La reposición debe incluir al menos un gasto.", false);
        }

        var totalDetalle = Math.Round(
            reposicion.Detalles.Sum(detalle => detalle.Monreg),
            2,
            MidpointRounding.AwayFromZero);
        if (totalDetalle != Math.Round(reposicion.Totreg, 2, MidpointRounding.AwayFromZero))
        {
            return ("El total debe coincidir con la suma de los gastos seleccionados.", false);
        }

        if ((reposicion.CuentaBanco is null) != (reposicion.TipoMovimientoBanco is null))
        {
            return ("Seleccione tanto la cuenta como el tipo de movimiento bancario.", false);
        }

        var totalDebitos = reposicion.LineasContables.Sum(linea => linea.Mondeb);
        var totalCreditos = reposicion.LineasContables.Sum(linea => linea.Moncre);
        if (reposicion.TipoAsiento.HasValue &&
            (reposicion.LineasContables.Count == 0 ||
             Math.Round(totalDebitos, 2) != Math.Round(totalCreditos, 2) ||
             Math.Round(totalDebitos, 2) != Math.Round(reposicion.Totreg, 2)))
        {
            return ("El asiento contable debe cuadrar con el total de la reposición.", false);
        }

        var detalleXml = BuildReposicionXml(reposicion);
        var bancoXml = BuildBancoXml(reposicion);
        var contabilidadXml = BuildContabilidadXml(reposicion);
        var egresoXml = new XElement("Encabezado", new XElement("Numreg", string.Empty), new XElement("Nomsup", string.Empty));

        var parameters = new DynamicParameters();
        parameters.Add("cDetalle_xml", detalleXml.ToString(SaveOptions.DisableFormatting), DbType.Xml);
        parameters.Add("Banco_xml", bancoXml.ToString(SaveOptions.DisableFormatting), DbType.Xml);
        parameters.Add("Contabilidad_xml", contabilidadXml.ToString(SaveOptions.DisableFormatting), DbType.Xml);
        parameters.Add("Egreso_xml", egresoXml.ToString(SaveOptions.DisableFormatting), DbType.Xml);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var outcome = await DukeERP.Infrastructure.Modules.CxpProcesos.LegacyProcedure.ExecuteAsync(
            connection,
            "dbo.pa_caj_reposicion_caja_chica",
            parameters,
            cancellationToken);

        return outcome.Success
            ? ($"Reposición {outcome.Retorno} creada correctamente.", true)
            : (outcome.ErrorMessage ?? "El procedimiento no confirmó la reposición.", false);
    }

    private async Task<(string Message, bool Success)> GuardarGastoAsync(
        string numero,
        GastoCajaChicaCommand gasto,
        string proceso,
        CancellationToken cancellationToken)
    {
        if (gasto.Codusu <= 0 || gasto.Sucursal <= 0 || gasto.Codcon <= 0 || gasto.Totreg <= 0)
        {
            return ("Fecha, usuario, sucursal, concepto y total son obligatorios.", false);
        }

        var encabezado = new XElement(
            "Encabezado",
            new XElement("Fecreg", gasto.Fecreg.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new XElement("Codusu", gasto.Codusu),
            new XElement("Sucursal", gasto.Sucursal),
            new XElement("Proceso", proceso),
            new XElement("Nomsup", gasto.Nomsup.Trim()),
            new XElement("Totreg", gasto.Totreg.ToString("0.00", CultureInfo.InvariantCulture)),
            new XElement("Refreg", gasto.Refreg.Trim()),
            new XElement("Codcue", gasto.Codcue.Trim()),
            new XElement("Codcon", gasto.Codcon),
            new XElement("Notreg", gasto.Notreg.Trim()),
            new XElement("Ncfreg", gasto.Ncfreg.Trim()));

        var parameters = new DynamicParameters();
        parameters.Add("cDetalle_xml", encabezado.ToString(SaveOptions.DisableFormatting), DbType.Xml);
        parameters.Add("cNumreg", numero, DbType.String, ParameterDirection.InputOutput, size: 10);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var result = await connection.QueryFirstOrDefaultAsync<ProcedureResult>(new CommandDefinition(
            "dbo.pa_caj_gastos_menores",
            parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));

        var savedNumber = result?.Retorno?.Trim();
        return !string.IsNullOrWhiteSpace(savedNumber)
            ? ($"Gasto {savedNumber} guardado correctamente.", true)
            : (result?.CErrorMessage ?? "El procedimiento no confirmó el gasto.", false);
    }

    private static XElement BuildReposicionXml(ReposicionCajaChicaCommand reposicion)
    {
        var encabezado = new XElement(
            "Encabezado",
            new XElement("Fecreg", reposicion.Fecreg.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new XElement("Codusu", reposicion.Codusu),
            new XElement("Sucursal", reposicion.Sucursal),
            new XElement("Moneda", reposicion.Moneda),
            new XElement("Concepto", reposicion.Concepto.Trim()),
            new XElement("Totreg", reposicion.Totreg.ToString("0.00", CultureInfo.InvariantCulture)),
            new XElement("Comrep", reposicion.Comrep.Trim()));

        foreach (var detalle in reposicion.Detalles)
        {
            encabezado.Add(new XElement(
                "Detalle",
                new XElement("Numreg", detalle.Numreg.Trim()),
                new XElement("Fecreg", detalle.Fecreg.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                new XElement("Codsup", detalle.Codsup),
                new XElement("Monreg", detalle.Monreg.ToString("0.00", CultureInfo.InvariantCulture)),
                new XElement("Ncfreg", detalle.Ncfreg.Trim())));
        }

        return encabezado;
    }

    private static XElement BuildBancoXml(ReposicionCajaChicaCommand reposicion)
    {
        var tieneBanco = reposicion.CuentaBanco.HasValue;
        return new XElement(
            "Encabezado",
            new XElement("Numreg", 0),
            new XElement("Codcue", reposicion.CuentaBanco ?? 0),
            new XElement("Codtip", reposicion.TipoMovimientoBanco ?? 0),
            new XElement("Desreg", reposicion.BeneficiarioCheque?.Trim() ?? string.Empty),
            new XElement("Ncfreg", string.Empty),
            new XElement("Notre1", reposicion.ConceptoCheque?.Trim() ?? reposicion.Concepto.Trim()),
            new XElement("Notre2", string.Empty),
            new XElement("Notre3", string.Empty),
            new XElement("Totdeb", reposicion.Totreg.ToString("0.00", CultureInfo.InvariantCulture)),
            new XElement("Totcre", "0.00"),
            new XElement("Numche", reposicion.NumeroCheque ?? 0),
            new XElement("Numsol", string.Empty),
            new XElement("Retorno", 1),
            new XElement("Sucursal", reposicion.Sucursal),
            new XElement("Tasa", "1.00"),
            new XElement("Cheend", 0),
            new XElement("Codsup", 0),
            new XElement("Codusu", reposicion.Codusu),
            new XElement("Estreg", "0"),
            new XElement("Feccan", "1900-01-01"),
            new XElement("Fecreg", reposicion.Fecreg.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new XElement("Impche", 0),
            new XElement("Marcar", 0),
            new XElement("Ncfmod", string.Empty),
            new XElement("Notcan", string.Empty),
            new XElement("Nulo", 0),
            new XElement("Regini", 0),
            new XElement("Tipent", ""),
            new XElement("Totcap", "0.00"),
            new XElement("Totcom", "0.00"),
            new XElement("Totint", "0.00"),
            new XElement("Totretisr", "0.00"),
            new XElement("Totretitb", "0.00"),
            new XElement("Usucan", 0),
            new XElement("Proceso", tieneBanco ? "INSERTAR" : string.Empty));
    }

    private static XElement BuildContabilidadXml(ReposicionCajaChicaCommand reposicion)
    {
        var encabezado = new XElement(
            "Encabezado",
            new XElement("Codusu", reposicion.Codusu),
            new XElement("Retorno", 1),
            new XElement("Codtip", reposicion.TipoAsiento?.ToString(CultureInfo.InvariantCulture) ?? string.Empty),
            new XElement("Proceso", reposicion.TipoAsiento.HasValue ? "INSERTAR" : string.Empty),
            new XElement("Totdeb", reposicion.Totreg.ToString("0.00", CultureInfo.InvariantCulture)),
            new XElement("Totcre", reposicion.Totreg.ToString("0.00", CultureInfo.InvariantCulture)));

        foreach (var linea in reposicion.LineasContables)
        {
            encabezado.Add(new XElement(
                "Detalle",
                new XElement("Codcue", linea.Codcue.Trim()),
                new XElement("Mondeb", linea.Mondeb.ToString("0.00", CultureInfo.InvariantCulture)),
                new XElement("Moncre", linea.Moncre.ToString("0.00", CultureInfo.InvariantCulture)),
                new XElement("Orden", linea.Orden)));
        }

        return encabezado;
    }

    private sealed class ProcedureResult
    {
        public string? Retorno { get; init; }
        public string? CErrorMessage { get; init; }
    }
}
