using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Platform;
using DukeERP.Application.Modules.Quotes;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Quotes;

/// <summary>
/// Cotizaciones de venta sobre las tablas legacy dbo.invdbfcotizaciones / dbo.invdbfdetcotizaciones.
/// La modificación y la anulación usan los procedimientos legacy dbo.pa_inv_cotizaciones (MODIFICAR) y
/// dbo.pa_inv_cotizaciones_cancelacion. La creación NO usa pa_inv_cotizaciones (INSERTAR): ese proc no
/// inserta numpla/desveh, que en la tabla son NOT NULL sin default, así que fallaría siempre. En su lugar
/// se replica su INSERT en una transacción .NET, generando el número con el mismo
/// dbo.pa_gen_genera_secuencia (secuencia 4, letra 'E', sucursal 1) que usa el proc.
/// </summary>
public sealed class QuoteService : IQuoteService
{
    internal const decimal TaxRate = 0.18m;
    private const int SequenceId = 4;
    // pa_inv_cotizaciones genera la secuencia siempre con la sucursal 1 (fijo en el proc).
    private const int SequenceBranch = 1;
    private const string LockResource = "DukeERP:invdbfcotizaciones:write";
    private const string FormatsProcess = "INVPROCOTIZACIONES";

    private readonly ISqlConnectionFactory _connectionFactory;
    private readonly IOperationalContextAccessor _contextAccessor;

    public QuoteService(
        ISqlConnectionFactory connectionFactory,
        IOperationalContextAccessor contextAccessor)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        ArgumentNullException.ThrowIfNull(contextAccessor);
        _connectionFactory = connectionFactory;
        _contextAccessor = contextAccessor;
    }

    public async Task<Result<QuoteDto>> CreateAsync(
        SaveQuoteCommand command,
        CancellationToken cancellationToken = default)
    {
        var validationError = Validate(command);
        if (validationError is not null)
        {
            return Result<QuoteDto>.Failure(validationError);
        }

        var operatorResult = ResolveOperator();
        if (!operatorResult.IsSuccess)
        {
            return Result<QuoteDto>.Failure(operatorResult.Error);
        }

        var (userId, branch) = operatorResult.Value;
        string number;

        await using (var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken))
        await using (var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken))
        {
            try
            {
                await SqlApplicationLock.AcquireAsync(connection, transaction, LockResource, cancellationToken);

                var references = await LoadReferencesAsync(connection, transaction, command, cancellationToken);
                if (!references.IsSuccess || references.Value is null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return Result<QuoteDto>.Failure(references.Error);
                }

                var quote = BuildQuote(command, references.Value, DateTime.Now.Date);

                var sequenceParameters = new DynamicParameters();
                sequenceParameters.Add("nidsecuencia", SequenceId);
                sequenceParameters.Add("nIdsucursal", SequenceBranch);
                sequenceParameters.Add("csecuencia", dbType: DbType.String, size: 10, direction: ParameterDirection.Output);
                await connection.ExecuteAsync(new CommandDefinition(
                    "dbo.pa_gen_genera_secuencia",
                    sequenceParameters,
                    transaction,
                    commandType: CommandType.StoredProcedure,
                    cancellationToken: cancellationToken));

                number = sequenceParameters.Get<string?>("csecuencia")?.Trim() ?? string.Empty;
                if (number.Length == 0)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return Result<QuoteDto>.Failure(QuoteErrors.ProcedureFailed(
                        "No se pudo generar el número de cotización (secuencia 4 en Invdbfsecuencias)."));
                }

                // Mismo INSERT que pa_inv_cotizaciones (INSERTAR), más numpla/desveh vacíos y Rnccli.
                await connection.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO dbo.invdbfcotizaciones
                        (numcot, feccot, refcot, totcot, totdes, codcli, codcon, tipcot,
                         codven, horcot, vencot, totitb, nomcli, totfle, codusu, totcos,
                         comcot, subtot, nulo, feccan, notcan, usucan, dircli, telcli,
                         numpla, desveh, Sucursal, numfac, moneda, Norma0707, totgraesp, Rnccli)
                    VALUES
                        (@Number, @Date, @Reference, @Total, @Discount, @CustomerId, @ConditionId, @QuoteType,
                         @SalespersonId, @Time, @DueDate, @Tax, @CustomerName, 0, @UserId, @TotalCost,
                         @Comment, @Subtotal, 0, @EmptyDate, '', 0, @CustomerAddress, @CustomerPhone,
                         '', '', @Branch, '', 1, 0, 0, @CustomerTaxId);
                    """,
                    new
                    {
                        Number = number,
                        quote.Date,
                        quote.Reference,
                        quote.Total,
                        quote.Discount,
                        quote.CustomerId,
                        quote.ConditionId,
                        quote.QuoteType,
                        quote.SalespersonId,
                        Time = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                        quote.DueDate,
                        quote.Tax,
                        quote.CustomerName,
                        UserId = userId,
                        quote.TotalCost,
                        quote.Comment,
                        quote.Subtotal,
                        EmptyDate = new DateTime(1900, 1, 1),
                        quote.CustomerAddress,
                        quote.CustomerPhone,
                        Branch = branch,
                        quote.CustomerTaxId
                    },
                    transaction,
                    cancellationToken: cancellationToken));

                foreach (var line in quote.Lines)
                {
                    await connection.ExecuteAsync(new CommandDefinition(
                        """
                        INSERT INTO dbo.invdbfdetcotizaciones
                            (numcot, codpro, canven, preven, mondes, coduni, monitb, moncos,
                             monimp, numord, pordes, conuni, contenido, Despro, mongraesp)
                        VALUES
                            (@Number, @ProductId, @Quantity, @UnitPrice, @Discount, @UnitId, @Tax, @UnitCost,
                             @TaxableBase, @Order, @DiscountPercent, 1, 1, @Description, 0);
                        """,
                        new
                        {
                            Number = number,
                            line.ProductId,
                            line.Quantity,
                            line.UnitPrice,
                            line.Discount,
                            line.UnitId,
                            line.Tax,
                            line.UnitCost,
                            line.TaxableBase,
                            line.Order,
                            line.DiscountPercent,
                            line.Description
                        },
                        transaction,
                        cancellationToken: cancellationToken));
                }

                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        return await ReloadAsync(number, cancellationToken);
    }

    public async Task<Result<QuoteDto>> UpdateAsync(
        string number,
        SaveQuoteCommand command,
        CancellationToken cancellationToken = default)
    {
        number = NormalizeNumber(number);
        var validationError = Validate(command);
        if (validationError is not null)
        {
            return Result<QuoteDto>.Failure(validationError);
        }

        var operatorResult = ResolveOperator();
        if (!operatorResult.IsSuccess)
        {
            return Result<QuoteDto>.Failure(operatorResult.Error);
        }

        var (userId, branch) = operatorResult.Value;

        await using (var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken))
        {
            // Sin transacción .NET ambiente: pa_inv_cotizaciones maneja su propia transacción (ver
            // SqlApplicationLock.AcquireSessionAsync). El lock de sesión serializa contra CreateAsync.
            await SqlApplicationLock.AcquireSessionAsync(connection, LockResource, cancellationToken);
            try
            {
                var state = await connection.QuerySingleOrDefaultAsync<QuoteStateRow>(new CommandDefinition(
                    """
                    SELECT TOP (1) nulo AS Cancelled, LTRIM(RTRIM(ISNULL(numfac, ''))) AS InvoiceNumber
                    FROM dbo.invdbfcotizaciones
                    WHERE numcot = @Number;
                    """,
                    new { Number = number },
                    cancellationToken: cancellationToken));

                if (state is null)
                {
                    return Result<QuoteDto>.Failure(QuoteErrors.NotFound(number));
                }

                if (state.Cancelled == 1 || state.InvoiceNumber.Length > 0)
                {
                    return Result<QuoteDto>.Failure(QuoteErrors.NotEditable(number));
                }

                var references = await LoadReferencesAsync(connection, null, command, cancellationToken);
                if (!references.IsSuccess || references.Value is null)
                {
                    return Result<QuoteDto>.Failure(references.Error);
                }

                var quote = BuildQuote(command, references.Value, DateTime.Now.Date);
                var xml = BuildQuoteXml(quote, "MODIFICAR", number, userId, branch);

                var parameters = new DynamicParameters();
                parameters.Add("cDetalle_xml", xml.ToString(), DbType.Xml);
                var procResult = (await connection.QueryAsync<LegacyProcResult>(new CommandDefinition(
                    "dbo.pa_inv_cotizaciones",
                    parameters,
                    commandType: CommandType.StoredProcedure,
                    cancellationToken: cancellationToken))).FirstOrDefault();

                if (!string.Equals(procResult?.Retorno?.Trim(), number, StringComparison.OrdinalIgnoreCase))
                {
                    return Result<QuoteDto>.Failure(QuoteErrors.ProcedureFailed(DescribeProcedureFailure(procResult)));
                }
            }
            finally
            {
                await SqlApplicationLock.ReleaseSessionAsync(connection, LockResource, CancellationToken.None);
            }
        }

        return await ReloadAsync(number, cancellationToken);
    }

    public async Task<Result<QuoteDto>> CancelAsync(
        string number,
        CancelQuoteCommand command,
        CancellationToken cancellationToken = default)
    {
        number = NormalizeNumber(number);
        var reason = (command.Reason ?? string.Empty).Trim();
        if (reason.Length is 0 or > 100)
        {
            return Result<QuoteDto>.Failure(QuoteErrors.ReasonRequired);
        }

        var operatorResult = ResolveOperator();
        if (!operatorResult.IsSuccess)
        {
            return Result<QuoteDto>.Failure(operatorResult.Error);
        }

        var (userId, branch) = operatorResult.Value;

        await using (var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken))
        {
            await SqlApplicationLock.AcquireSessionAsync(connection, LockResource, cancellationToken);
            try
            {
                var state = await connection.QuerySingleOrDefaultAsync<QuoteStateRow>(new CommandDefinition(
                    """
                    SELECT TOP (1) nulo AS Cancelled, LTRIM(RTRIM(ISNULL(numfac, ''))) AS InvoiceNumber
                    FROM dbo.invdbfcotizaciones
                    WHERE numcot = @Number;
                    """,
                    new { Number = number },
                    cancellationToken: cancellationToken));

                if (state is null)
                {
                    return Result<QuoteDto>.Failure(QuoteErrors.NotFound(number));
                }

                if (state.Cancelled == 1 || state.InvoiceNumber.Length > 0)
                {
                    return Result<QuoteDto>.Failure(QuoteErrors.NotEditable(number));
                }

                // El procedimiento existente conserva las validaciones contables y la auditoría.
                var procResult = (await connection.QueryAsync<LegacyProcResult>(new CommandDefinition(
                    "dbo.pa_inv_cotizaciones_cancelacion",
                    new
                    {
                        Numcot = number,
                        Notcan = reason,
                        Feccan = DateTime.Now.Date,
                        Usucan = userId,
                        Sucursal = (byte)Math.Clamp(branch, 1, byte.MaxValue)
                    },
                    commandType: CommandType.StoredProcedure,
                    cancellationToken: cancellationToken))).FirstOrDefault();

                if (!string.Equals(procResult?.Retorno?.Trim(), number, StringComparison.OrdinalIgnoreCase))
                {
                    return Result<QuoteDto>.Failure(QuoteErrors.ProcedureFailed(DescribeProcedureFailure(procResult)));
                }
            }
            finally
            {
                await SqlApplicationLock.ReleaseSessionAsync(connection, LockResource, CancellationToken.None);
            }
        }

        return await ReloadAsync(number, cancellationToken);
    }

    public async Task<QuoteDto?> GetByNumberAsync(string number, CancellationToken cancellationToken = default)
    {
        number = NormalizeNumber(number);
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        var header = await connection.QuerySingleOrDefaultAsync<QuoteDto>(new CommandDefinition(
            """
            SELECT TOP (1)
                LTRIM(RTRIM(q.numcot)) AS Number,
                q.feccot AS Date,
                q.vencot AS DueDate,
                LTRIM(RTRIM(q.refcot)) AS Reference,
                q.codcli AS CustomerId,
                LTRIM(RTRIM(q.nomcli)) AS CustomerName,
                COALESCE(NULLIF(LTRIM(RTRIM(q.Rnccli)), N''), LTRIM(RTRIM(c.rnccli)), N'') AS CustomerTaxId,
                COALESCE(LTRIM(RTRIM(q.dircli)), N'') AS CustomerAddress,
                COALESCE(LTRIM(RTRIM(q.telcli)), N'') AS CustomerPhone,
                q.codcon AS ConditionId,
                COALESCE(LTRIM(RTRIM(cn.descon)), N'') AS ConditionName,
                q.codven AS SalespersonId,
                COALESCE(LTRIM(RTRIM(e.nomemp)), N'') AS SalespersonName,
                LTRIM(RTRIM(q.comcot)) AS Comment,
                q.subtot AS Subtotal,
                q.totdes AS Discount,
                q.totitb AS Tax,
                q.totcot AS Total,
                CASE WHEN q.nulo = 1 THEN N'Anulada'
                     WHEN LTRIM(RTRIM(ISNULL(q.numfac, ''))) <> '' THEN N'Facturada'
                     ELSE N'Activa' END AS Status,
                LTRIM(RTRIM(ISNULL(q.numfac, ''))) AS InvoiceNumber,
                CASE WHEN q.nulo = 0 AND LTRIM(RTRIM(ISNULL(q.numfac, ''))) = ''
                     THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS IsEditable
            FROM dbo.invdbfcotizaciones AS q
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes AS c ON c.codcli = q.codcli
            LEFT JOIN Duke_Comun.dbo.cxcdbfcondiciones AS cn ON cn.CodCon = q.codcon
            LEFT JOIN dbo.nomdbfempleados AS e ON e.codemp = q.codven
            WHERE q.numcot = @Number;
            """,
            new { Number = number },
            cancellationToken: cancellationToken));

        if (header is null)
        {
            return null;
        }

        var lines = (await connection.QueryAsync<QuoteLineDto>(new CommandDefinition(
            """
            SELECT
                d.numord AS [Order],
                d.codpro AS ProductId,
                COALESCE(NULLIF(LTRIM(RTRIM(d.Despro)), N''), LTRIM(RTRIM(p.despro)), N'') AS Description,
                d.coduni AS UnitId,
                COALESCE(LTRIM(RTRIM(u.desuni)), N'') AS Unit,
                d.canven AS Quantity,
                d.preven AS UnitPrice,
                d.pordes AS DiscountPercent,
                d.mondes AS Discount,
                d.monitb AS Tax,
                d.monimp AS Amount
            FROM dbo.invdbfdetcotizaciones AS d
            LEFT JOIN Duke_Comun.dbo.InvdbfProductos AS p ON p.codpro = d.codpro
            LEFT JOIN Duke_Comun.dbo.invdbfunidades AS u ON u.coduni = d.coduni
            WHERE d.numcot = @Number
            ORDER BY d.numord;
            """,
            new { Number = number },
            cancellationToken: cancellationToken))).AsList();

        return header with { Lines = lines };
    }

    public async Task<PagedResult<QuoteSummaryDto>> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var searchValue = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        // WITH (NOLOCK): invdbfcotizaciones no tiene PK; es una lista de consulta de historial.
        const string filter = """
            (
                @Search IS NULL
                OR numcot LIKE '%' + @Search + '%'
                OR LTRIM(RTRIM(nomcli)) LIKE '%' + @Search + '%'
                OR LTRIM(RTRIM(refcot)) LIKE '%' + @Search + '%'
                OR CAST(codcli AS varchar(20)) = @Search
            )
            """;

        var totalItems = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) FROM dbo.invdbfcotizaciones WITH (NOLOCK) WHERE {filter};",
            new { Search = searchValue },
            cancellationToken: cancellationToken));

        var items = (await connection.QueryAsync<QuoteSummaryDto>(new CommandDefinition(
            $"""
            SELECT
                LTRIM(RTRIM(numcot)) AS Number,
                feccot AS Date,
                LTRIM(RTRIM(refcot)) AS Reference,
                codcli AS CustomerId,
                LTRIM(RTRIM(nomcli)) AS CustomerName,
                totcot AS Total,
                CASE WHEN nulo = 1 THEN N'Anulada'
                     WHEN LTRIM(RTRIM(ISNULL(numfac, ''))) <> '' THEN N'Facturada'
                     ELSE N'Activa' END AS Status,
                CASE WHEN nulo = 0 AND LTRIM(RTRIM(ISNULL(numfac, ''))) = ''
                     THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS IsEditable
            FROM dbo.invdbfcotizaciones WITH (NOLOCK)
            WHERE {filter}
            ORDER BY numcot DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """,
            new { Search = searchValue, Offset = (page - 1) * pageSize, PageSize = pageSize },
            cancellationToken: cancellationToken))).AsList();

        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<QuoteSummaryDto>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<string> GetNextNumberAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        // Solo lectura: misma fórmula que pa_gen_genera_secuencia, sin incrementar ultsec.
        var next = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            """
            SELECT TOP (1) LTRIM(RTRIM(Letra)) + RIGHT('000000000' + CAST(ultsec + 1 AS varchar(9)), 9)
            FROM dbo.Invdbfsecuencias
            WHERE numero = @SequenceId AND sucursal = @Branch;
            """,
            new { SequenceId, Branch = SequenceBranch },
            cancellationToken: cancellationToken));

        return next?.Trim() ?? string.Empty;
    }

    public async Task<IReadOnlyList<QuoteFormatDto>> GetFormatsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var formats = await connection.QueryAsync<QuoteFormatDto>(new CommandDefinition(
            """
            SELECT numrep AS Id, LTRIM(RTRIM(TitRep)) AS Name, LTRIM(RTRIM(nomrep)) AS Report
            FROM dbo.invdbfreportes
            WHERE LTRIM(RTRIM(NomPro)) = @Process
            ORDER BY LTRIM(RTRIM(TitRep));
            """,
            new { Process = FormatsProcess },
            cancellationToken: cancellationToken));

        return formats.AsList();
    }

    /// <summary>
    /// Replica el cálculo del sistema legacy (verificado contra invdbfdetcotizaciones): el precio incluye
    /// ITBIS; monimp es la base sin ITBIS antes del descuento, mondes = monimp × %desc, y el ITBIS se
    /// calcula sobre la base ya descontada. Totales: subtot = Σmonimp, totdes = Σmondes, totitb = Σmonitb,
    /// totcot = subtot − totdes + totitb. Productos exentos (itbpro = 0) o clientes sin ITBIS (noitbi = 1)
    /// llevan base = bruto e ITBIS cero.
    /// </summary>
    internal static QuoteLineCalculation CalculateLine(
        SaveQuoteLineCommand requested,
        QuoteProductRow product,
        bool customerTaxExempt,
        int order)
    {
        var gross = Round(requested.Quantity * requested.UnitPrice);
        var taxable = product.IsTaxable == 1 && !customerTaxExempt;
        var taxableBase = taxable ? Round(gross / (1m + TaxRate)) : gross;
        var discount = Round(taxableBase * requested.DiscountPercent / 100m);
        var tax = taxable ? Round((taxableBase - discount) * TaxRate) : 0m;

        return new QuoteLineCalculation(
            order,
            product.ProductId,
            product.Description,
            product.UnitId,
            requested.Quantity,
            requested.UnitPrice,
            requested.DiscountPercent,
            discount,
            tax,
            taxableBase,
            product.Cost);
    }

    internal static QuoteCalculation BuildQuote(SaveQuoteCommand command, QuoteReferences references, DateTime today)
    {
        var lines = command.Lines
            .Select((line, index) => CalculateLine(line, references.Products[line.ProductId], references.Customer.TaxExempt, index + 1))
            .ToArray();

        var subtotal = lines.Sum(line => line.TaxableBase);
        var discount = lines.Sum(line => line.Discount);
        var tax = lines.Sum(line => line.Tax);
        var date = (command.Date ?? today).Date;
        var customerName = string.IsNullOrWhiteSpace(command.CustomerName)
            ? references.Customer.Name
            : command.CustomerName.Trim();

        return new QuoteCalculation(
            date,
            date.AddDays(Math.Max(references.Condition.Days, 0)),
            command.Reference.Trim(),
            references.Customer.CustomerId,
            Truncate(customerName, 100),
            references.Customer.TaxId,
            Truncate(references.Customer.Address, 200),
            Truncate(references.Customer.Phone, 20),
            references.Condition.ConditionId,
            references.Condition.Days > 0 ? 1 : 0,
            references.Customer.SalespersonId,
            command.Comment.Trim(),
            subtotal,
            discount,
            tax,
            subtotal - discount + tax,
            lines.Sum(line => Round(line.UnitCost * line.Quantity)),
            lines);
    }

    /// <summary>
    /// XML que lee dbo.pa_inv_cotizaciones: nodo Encabezado con los campos que consulta vía
    /// T.Item.query(...) y un nodo Detalle por línea (Encabezado/Detalle).
    /// </summary>
    internal static XElement BuildQuoteXml(QuoteCalculation quote, string process, string number, int userId, int branch)
    {
        var culture = CultureInfo.InvariantCulture;
        string Money(decimal value) => value.ToString("0.00", culture);
        string Qty(decimal value) => value.ToString("0.0000", culture);
        string DateOnly(DateTime value) => value.ToString("yyyy-MM-dd", culture);

        var encabezado = new XElement(
            "Encabezado",
            new XElement("Proceso", process),
            new XElement("Numcot", number),
            new XElement("Feccot", DateOnly(quote.Date)),
            new XElement("Refcot", quote.Reference),
            new XElement("Totcot", Money(quote.Total)),
            new XElement("Totdes", Money(quote.Discount)),
            new XElement("Codcli", quote.CustomerId),
            new XElement("Codcon", quote.ConditionId),
            new XElement("Tipcot", quote.QuoteType),
            new XElement("Codven", quote.SalespersonId),
            new XElement("Vencot", DateOnly(quote.DueDate)),
            new XElement("Totitb", Money(quote.Tax)),
            new XElement("Nomcli", quote.CustomerName),
            new XElement("Totfle", Money(0m)),
            new XElement("Codusu", userId),
            new XElement("Totcos", Money(quote.TotalCost)),
            new XElement("Comcot", quote.Comment),
            new XElement("Subtot", Money(quote.Subtotal)),
            new XElement("Dircli", quote.CustomerAddress),
            new XElement("Telcli", quote.CustomerPhone),
            new XElement("Sucursal", branch),
            new XElement("Numfac", string.Empty),
            new XElement("Moneda", 1),
            new XElement("Norma0707", 0),
            new XElement("Totgraesp", Money(0m)));

        foreach (var line in quote.Lines)
        {
            encabezado.Add(new XElement(
                "Detalle",
                new XElement("Codpro", line.ProductId),
                new XElement("Canven", Money(line.Quantity)),
                new XElement("Preven", Money(line.UnitPrice)),
                new XElement("Mondes", Money(line.Discount)),
                new XElement("Coduni", line.UnitId),
                new XElement("Monitb", Money(line.Tax)),
                new XElement("Moncos", Money(line.UnitCost)),
                new XElement("Monimp", Money(line.TaxableBase)),
                new XElement("Numord", line.Order),
                new XElement("Pordes", Money(line.DiscountPercent)),
                new XElement("Conuni", Qty(1m)),
                new XElement("Contenido", Qty(1m)),
                new XElement("Despro", line.Description),
                new XElement("Mongraesp", Money(0m))));
        }

        return encabezado;
    }

    private async Task<Result<QuoteDto>> ReloadAsync(string number, CancellationToken cancellationToken)
    {
        var quote = await GetByNumberAsync(number, cancellationToken);
        return quote is null
            ? Result<QuoteDto>.Failure(QuoteErrors.NotFound(number))
            : Result<QuoteDto>.Success(quote);
    }

    private Result<(int UserId, int Branch)> ResolveOperator()
    {
        var contextResult = _contextAccessor.GetContext();
        if (!contextResult.IsSuccess || contextResult.Value is null)
        {
            return Result<(int, int)>.Failure(contextResult.Error);
        }

        var userId = ParseIntOrDefault(contextResult.Value.Usuario, 0);
        if (userId <= 0)
        {
            return Result<(int, int)>.Failure(QuoteErrors.UserRequired);
        }

        return Result<(int, int)>.Success((userId, ParseIntOrDefault(contextResult.Value.Sucursal, 1)));
    }

    private static async Task<Result<QuoteReferences>> LoadReferencesAsync(
        DbConnection connection,
        DbTransaction? transaction,
        SaveQuoteCommand command,
        CancellationToken cancellationToken)
    {
        var customer = await connection.QuerySingleOrDefaultAsync<QuoteCustomerRow>(new CommandDefinition(
            """
            SELECT TOP (1)
                codcli AS CustomerId,
                LTRIM(RTRIM(nomcli)) AS Name,
                COALESCE(LTRIM(RTRIM(rnccli)), N'') AS TaxId,
                COALESCE(LTRIM(RTRIM(dircli)), N'') AS Address,
                COALESCE(LTRIM(RTRIM(telcli)), N'') AS Phone,
                COALESCE(codven, 0) AS SalespersonId,
                CASE WHEN COALESCE(noitbi, 0) = 1 THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS TaxExempt
            FROM Duke_Comun.dbo.cxcdbfclientes
            WHERE codcli = @CustomerId AND nulo = 0;
            """,
            new { command.CustomerId },
            transaction,
            cancellationToken: cancellationToken));

        var condition = await connection.QuerySingleOrDefaultAsync<QuoteConditionRow>(new CommandDefinition(
            """
            SELECT TOP (1) CodCon AS ConditionId, COALESCE(candia, 0) AS Days
            FROM Duke_Comun.dbo.cxcdbfcondiciones
            WHERE CodCon = @ConditionId AND nulo = 0;
            """,
            new { command.ConditionId },
            transaction,
            cancellationToken: cancellationToken));

        if (customer is null || condition is null)
        {
            return Result<QuoteReferences>.Failure(QuoteErrors.InvalidReference);
        }

        if (customer.SalespersonId <= 0)
        {
            return Result<QuoteReferences>.Failure(QuoteErrors.SalespersonMissing);
        }

        var productIds = command.Lines.Select(line => line.ProductId).Distinct().ToArray();
        var products = (await connection.QueryAsync<QuoteProductRow>(new CommandDefinition(
            """
            SELECT
                p.codpro AS ProductId,
                LEFT(LTRIM(RTRIM(p.despro)), 200) AS Description,
                p.coduni AS UnitId,
                p.itbpro AS IsTaxable,
                COALESCE(p.cospro, 0) AS Cost
            FROM Duke_Comun.dbo.InvdbfProductos AS p
            WHERE p.codpro IN @ProductIds AND p.nulo = 0;
            """,
            new { ProductIds = productIds },
            transaction,
            cancellationToken: cancellationToken))).ToDictionary(product => product.ProductId);

        if (products.Count != productIds.Length)
        {
            return Result<QuoteReferences>.Failure(QuoteErrors.InvalidReference);
        }

        return Result<QuoteReferences>.Success(new QuoteReferences(customer, condition, products));
    }

    private static Error? Validate(SaveQuoteCommand command)
    {
        if (command.CustomerId <= 0) return QuoteErrors.CustomerRequired;
        if (command.ConditionId <= 0) return QuoteErrors.ConditionRequired;
        if (command.Lines.Count == 0) return QuoteErrors.LinesRequired;
        if (command.Reference.Trim().Length > 15 || command.Comment.Trim().Length > 200 ||
            (command.CustomerName?.Trim().Length ?? 0) > 100)
        {
            return QuoteErrors.InvalidHeader;
        }

        return command.Lines.Select(line => line.ProductId).Distinct().Count() != command.Lines.Count ||
            command.Lines.Any(line =>
                line.ProductId <= 0 ||
                line.Quantity is <= 0 or > 99999999m ||
                line.UnitPrice is < 0 or > 999999999m ||
                line.DiscountPercent is < 0 or > 100 ||
                decimal.Round(line.Quantity, 2) != line.Quantity ||
                decimal.Round(line.UnitPrice, 2) != line.UnitPrice ||
                decimal.Round(line.DiscountPercent, 2) != line.DiscountPercent)
            ? QuoteErrors.InvalidLine
            : null;
    }

    private static string DescribeProcedureFailure(LegacyProcResult? procResult)
    {
        var message = string.IsNullOrWhiteSpace(procResult?.CErrorMessage)
            ? "No se pudo procesar la cotización."
            : procResult!.CErrorMessage!.Replace("\r", string.Empty).Replace("\n", " ").Trim();

        if (!string.IsNullOrWhiteSpace(procResult?.CErrorProcedure) || procResult?.CErrorLine is > 0)
        {
            message += $" (procedimiento {procResult?.CErrorProcedure}, línea {procResult?.CErrorLine})";
        }

        return message;
    }

    private static string NormalizeNumber(string? number) => (number ?? string.Empty).Trim().ToUpperInvariant();

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static int ParseIntOrDefault(string? value, int fallback) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0
            ? parsed
            : fallback;

    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    internal sealed record QuoteCustomerRow(
        int CustomerId,
        string Name,
        string TaxId,
        string Address,
        string Phone,
        int SalespersonId,
        bool TaxExempt);

    internal sealed record QuoteConditionRow(int ConditionId, int Days);

    internal sealed record QuoteProductRow(int ProductId, string Description, int UnitId, int IsTaxable, decimal Cost);

    internal sealed record QuoteReferences(
        QuoteCustomerRow Customer,
        QuoteConditionRow Condition,
        IReadOnlyDictionary<int, QuoteProductRow> Products);

    internal sealed record QuoteLineCalculation(
        int Order,
        int ProductId,
        string Description,
        int UnitId,
        decimal Quantity,
        decimal UnitPrice,
        decimal DiscountPercent,
        decimal Discount,
        decimal Tax,
        decimal TaxableBase,
        decimal UnitCost);

    internal sealed record QuoteCalculation(
        DateTime Date,
        DateTime DueDate,
        string Reference,
        int CustomerId,
        string CustomerName,
        string CustomerTaxId,
        string CustomerAddress,
        string CustomerPhone,
        int ConditionId,
        int QuoteType,
        int SalespersonId,
        string Comment,
        decimal Subtotal,
        decimal Discount,
        decimal Tax,
        decimal Total,
        decimal TotalCost,
        IReadOnlyList<QuoteLineCalculation> Lines);

    private sealed record QuoteStateRow(int Cancelled, string InvoiceNumber);
}
