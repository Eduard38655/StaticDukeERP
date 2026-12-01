using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Platform;
using DukeERP.Application.Modules.SalesOrders;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.SalesOrders;

/// <summary>
/// Pedidos de venta sobre las tablas legacy dbo.invdbfpedidos / dbo.invdbfdetpedidos (pantalla legacy
/// "Registro de Pedidos XML"). La creación y la modificación usan dbo.pa_inv_pedidos (INSERTAR /
/// MODIFICAR), que genera el número con dbo.pa_gen_genera_secuencia (secuencia 9, letra 'G', por
/// sucursal) y maneja su propia transacción. La anulación usa dbo.pa_inv_pedidos_cancelacion, que valida
/// estado, período contable y permisos y registra la auditoría. Un pedido queda "Procesado" cuando una
/// factura lo despacha (pa_inv_factura escribe el número de factura en estped).
/// </summary>
public sealed class SalesOrderService : ISalesOrderService
{
    internal const decimal TaxRate = 0.18m;
    private const int SequenceId = 9;
    private const string LockResource = "DukeERP:invdbfpedidos:write";
    private const string FormatsProcess = "INVPROPEDIDOS";
    private const string ProcessInsert = "INSERTAR";
    private const string ProcessUpdate = "MODIFICAR";

    private readonly ISqlConnectionFactory _connectionFactory;
    private readonly IOperationalContextAccessor _contextAccessor;

    public SalesOrderService(
        ISqlConnectionFactory connectionFactory,
        IOperationalContextAccessor contextAccessor)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        ArgumentNullException.ThrowIfNull(contextAccessor);
        _connectionFactory = connectionFactory;
        _contextAccessor = contextAccessor;
    }

    public Task<Result<SalesOrderDto>> CreateAsync(
        SaveSalesOrderCommand command,
        CancellationToken cancellationToken = default) =>
        SaveAsync(null, command, cancellationToken);

    public Task<Result<SalesOrderDto>> UpdateAsync(
        string number,
        SaveSalesOrderCommand command,
        CancellationToken cancellationToken = default) =>
        SaveAsync(NormalizeNumber(number), command, cancellationToken);

    public async Task<Result<SalesOrderDto>> CancelAsync(
        string number,
        CancelSalesOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        number = NormalizeNumber(number);
        var reason = (command.Reason ?? string.Empty).Trim();
        if (reason.Length is 0 or > 100)
        {
            return Result<SalesOrderDto>.Failure(SalesOrderErrors.ReasonRequired);
        }

        var operatorResult = ResolveOperator();
        if (!operatorResult.IsSuccess)
        {
            return Result<SalesOrderDto>.Failure(operatorResult.Error);
        }

        var (userId, branch) = operatorResult.Value;

        await using (var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken))
        {
            await SqlApplicationLock.AcquireSessionAsync(connection, LockResource, cancellationToken);
            try
            {
                var state = await LoadStateAsync(connection, number, cancellationToken);
                if (state is null)
                {
                    return Result<SalesOrderDto>.Failure(SalesOrderErrors.NotFound(number));
                }

                if (!state.IsEditable)
                {
                    return Result<SalesOrderDto>.Failure(SalesOrderErrors.NotEditable(number));
                }

                var procResult = (await connection.QueryAsync<LegacyProcResult>(new CommandDefinition(
                    "dbo.pa_inv_pedidos_cancelacion",
                    new
                    {
                        Numped = number,
                        Notcan = reason,
                        Feccan = DateTime.Now.Date,
                        Usucan = userId,
                        Sucursal = (byte)Math.Clamp(branch, 1, byte.MaxValue)
                    },
                    commandType: CommandType.StoredProcedure,
                    cancellationToken: cancellationToken))).FirstOrDefault();

                if (!string.Equals(procResult?.Retorno?.Trim(), number, StringComparison.OrdinalIgnoreCase))
                {
                    return Result<SalesOrderDto>.Failure(SalesOrderErrors.ProcedureFailed(DescribeProcedureFailure(procResult)));
                }
            }
            finally
            {
                await SqlApplicationLock.ReleaseSessionAsync(connection, LockResource, CancellationToken.None);
            }
        }

        return await ReloadAsync(number, cancellationToken);
    }

    public async Task<SalesOrderDto?> GetByNumberAsync(string number, CancellationToken cancellationToken = default)
    {
        number = NormalizeNumber(number);
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        var header = await connection.QuerySingleOrDefaultAsync<SalesOrderDto>(new CommandDefinition(
            $"""
            SELECT TOP (1)
                LTRIM(RTRIM(o.numped)) AS Number,
                o.fecped AS Date,
                o.venped AS DueDate,
                LTRIM(RTRIM(o.refped)) AS Reference,
                o.codcli AS CustomerId,
                LTRIM(RTRIM(o.nomcli)) AS CustomerName,
                COALESCE(LTRIM(RTRIM(c.rnccli)), N'') AS CustomerTaxId,
                COALESCE(LTRIM(RTRIM(c.dircli)), N'') AS CustomerAddress,
                {CleanPhoneSql("c.telcli")} AS CustomerPhone,
                o.codcon AS ConditionId,
                COALESCE(LTRIM(RTRIM(cn.descon)), N'') AS ConditionName,
                o.codven AS SalespersonId,
                COALESCE(e.Name, N'') AS SalespersonName,
                COALESCE(o.codrut, 0) AS RouteId,
                COALESCE(LTRIM(RTRIM(r.desrut)), N'') AS RouteName,
                LTRIM(RTRIM(o.comped)) AS Comment,
                o.subtot AS Subtotal,
                o.totdes AS Discount,
                o.totitb AS Tax,
                o.totped AS Total,
                {StatusSql("o")} AS Status,
                LTRIM(RTRIM(ISNULL(o.estped, ''))) AS InvoiceNumber,
                {IsEditableSql("o")} AS IsEditable
            FROM dbo.invdbfpedidos AS o
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes AS c ON c.codcli = o.codcli
            LEFT JOIN Duke_Comun.dbo.cxcdbfcondiciones AS cn ON cn.CodCon = o.codcon
            LEFT JOIN Duke_Comun.dbo.cxcdbfrutas AS r ON r.CodRut = o.codrut
            OUTER APPLY (
                SELECT TOP (1) LTRIM(RTRIM(emp.nomemp)) AS Name
                FROM dbo.nomdbfempleados AS emp
                WHERE emp.codemp = o.codven
            ) AS e
            WHERE o.numped = @Number;
            """,
            new { Number = number },
            cancellationToken: cancellationToken));

        if (header is null)
        {
            return null;
        }

        var lines = (await connection.QueryAsync<SalesOrderLineDto>(new CommandDefinition(
            """
            SELECT
                d.numord AS [Order],
                d.codpro AS ProductId,
                COALESCE(LTRIM(RTRIM(p.despro)), N'') AS Description,
                d.coduni AS UnitId,
                COALESCE(LTRIM(RTRIM(u.desuni)), N'') AS Unit,
                d.canven AS Quantity,
                d.preven AS UnitPrice,
                d.pordes AS DiscountPercent,
                d.mondes AS Discount,
                d.monitb AS Tax,
                d.monimp AS Amount
            FROM dbo.invdbfdetpedidos AS d
            LEFT JOIN Duke_Comun.dbo.InvdbfProductos AS p ON p.codpro = d.codpro
            LEFT JOIN Duke_Comun.dbo.invdbfunidades AS u ON u.coduni = d.coduni
            WHERE d.numped = @Number
            ORDER BY d.numord;
            """,
            new { Number = number },
            cancellationToken: cancellationToken))).AsList();

        return header with { Lines = lines };
    }

    public async Task<PagedResult<SalesOrderSummaryDto>> GetPagedAsync(
        string? search,
        int? customerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var searchValue = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var customerValue = customerId is > 0 ? customerId : null;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        // WITH (NOLOCK): invdbfpedidos no tiene PK; es una lista de consulta de historial.
        const string filter = """
            (@CustomerId IS NULL OR codcli = @CustomerId)
            AND (
                @Search IS NULL
                OR numped LIKE '%' + @Search + '%'
                OR LTRIM(RTRIM(nomcli)) LIKE '%' + @Search + '%'
                OR LTRIM(RTRIM(refped)) LIKE '%' + @Search + '%'
                OR CAST(codcli AS varchar(20)) = @Search
            )
            """;

        var parameters = new { Search = searchValue, CustomerId = customerValue };
        var totalItems = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) FROM dbo.invdbfpedidos WITH (NOLOCK) WHERE {filter};",
            parameters,
            cancellationToken: cancellationToken));

        var items = (await connection.QueryAsync<SalesOrderSummaryDto>(new CommandDefinition(
            $"""
            SELECT
                LTRIM(RTRIM(numped)) AS Number,
                fecped AS Date,
                LTRIM(RTRIM(refped)) AS Reference,
                codcli AS CustomerId,
                LTRIM(RTRIM(nomcli)) AS CustomerName,
                totped AS Total,
                {StatusSql(null)} AS Status,
                {IsEditableSql(null)} AS IsEditable
            FROM dbo.invdbfpedidos WITH (NOLOCK)
            WHERE {filter}
            ORDER BY numped DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """,
            new { Search = searchValue, CustomerId = customerValue, Offset = (page - 1) * pageSize, PageSize = pageSize },
            cancellationToken: cancellationToken))).AsList();

        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<SalesOrderSummaryDto>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<string> GetNextNumberAsync(CancellationToken cancellationToken = default)
    {
        var branch = ResolveBranch();
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        // Solo lectura: misma fórmula que pa_gen_genera_secuencia, sin incrementar ultsec.
        var next = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            """
            SELECT TOP (1) LTRIM(RTRIM(Letra)) + RIGHT('000000000' + CAST(ultsec + 1 AS varchar(9)), 9)
            FROM dbo.Invdbfsecuencias
            WHERE numero = @SequenceId AND sucursal = @Branch;
            """,
            new { SequenceId, Branch = branch },
            cancellationToken: cancellationToken));

        return next?.Trim() ?? string.Empty;
    }

    public async Task<IReadOnlyList<SalesOrderFormatDto>> GetFormatsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var formats = await connection.QueryAsync<SalesOrderFormatDto>(new CommandDefinition(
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

    public async Task<PagedResult<SalesOrderCustomerLookupDto>> SearchCustomersAsync(
        string? search,
        string? searchBy,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var searchValue = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var filter = BuildCustomerFilter(searchBy);
        var orderBy = string.Equals(searchBy?.Trim(), "codigo", StringComparison.OrdinalIgnoreCase)
            ? "c.codcli"
            : "LTRIM(RTRIM(c.nomcli)), c.codcli";

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        var totalItems = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) FROM Duke_Comun.dbo.cxcdbfclientes AS c WITH (NOLOCK) WHERE c.nulo = 0 AND {filter};",
            new { Search = searchValue },
            cancellationToken: cancellationToken));

        var items = (await connection.QueryAsync<SalesOrderCustomerLookupDto>(new CommandDefinition(
            $"""
            SELECT
                c.codcli AS Code,
                LTRIM(RTRIM(c.nomcli)) AS Name,
                {CleanPhoneSql("c.telcli")} AS Phone,
                {CleanPhoneSql("c.faxcli")} AS Fax,
                {CleanPhoneSql("c.celcli")} AS Mobile,
                COALESCE(LTRIM(RTRIM(c.dircli)), N'') AS Address,
                COALESCE(LTRIM(RTRIM(c.emacli)), N'') AS Email,
                COALESCE(LTRIM(RTRIM(ci.desciu)), N'') AS City,
                COALESCE(c.codven, 0) AS SalespersonId,
                COALESCE(e.Name, N'') AS SalespersonName,
                COALESCE(c.codrut, 0) AS RouteId,
                COALESCE(LTRIM(RTRIM(r.desrut)), N'') AS RouteName,
                COALESCE(LTRIM(RTRIM(c.rnccli)), N'') AS TaxId,
                COALESCE(c.codcon, 0) AS ConditionId,
                CASE WHEN COALESCE(c.noitbi, 0) = 1 THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS TaxExempt
            FROM Duke_Comun.dbo.cxcdbfclientes AS c WITH (NOLOCK)
            LEFT JOIN Duke_Comun.dbo.cxcdbfciudades AS ci ON ci.codciu = c.codciu
            LEFT JOIN Duke_Comun.dbo.cxcdbfrutas AS r ON r.CodRut = c.codrut
            OUTER APPLY (
                SELECT TOP (1) LTRIM(RTRIM(emp.nomemp)) AS Name
                FROM dbo.nomdbfempleados AS emp
                WHERE emp.codemp = c.codven
            ) AS e
            WHERE c.nulo = 0 AND {filter}
            ORDER BY {orderBy}
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """,
            new { Search = searchValue, Offset = (page - 1) * pageSize, PageSize = pageSize },
            cancellationToken: cancellationToken))).AsList();

        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<SalesOrderCustomerLookupDto>(items, page, pageSize, totalItems, totalPages);
    }

    /// <summary>
    /// Replica el cálculo de las pantallas legacy de pedidos y cotizaciones (verificado contra
    /// invdbfdetpedidos y el 99 % de las líneas recientes de invdbfdetcotizaciones): el precio incluye
    /// ITBIS; monimp es la base sin ITBIS antes del descuento (bruto / 1.18) y mondes = monimp × %desc.
    /// El ITBIS es la parte del bruto descontado que no es base: monitb = (bruto × (1 − %desc)) −
    /// (monimp − mondes), así el total de la línea es exactamente el precio con ITBIS (395.00 → base
    /// 334.75 + ITBIS 60.25) y no se arrastra el centavo de calcular base × 18 %. Totales: subtot =
    /// Σmonimp, totdes = Σmondes, totitb = Σmonitb, totped = subtot − totdes + totitb. Productos exentos
    /// (itbpro = 0) o clientes sin ITBIS (noitbi = 1) llevan base = bruto e ITBIS cero.
    /// </summary>
    internal static SalesOrderLineCalculation CalculateLine(
        SaveSalesOrderLineCommand requested,
        SalesOrderProductRow product,
        bool customerTaxExempt,
        int order)
    {
        var gross = Round(requested.Quantity * requested.UnitPrice);
        var taxable = product.IsTaxable == 1 && !customerTaxExempt;
        var taxableBase = taxable ? Round(gross / (1m + TaxRate)) : gross;
        var discount = Round(taxableBase * requested.DiscountPercent / 100m);
        var discountedGross = Round(gross * (1m - requested.DiscountPercent / 100m));
        var tax = taxable ? Math.Max(discountedGross - (taxableBase - discount), 0m) : 0m;

        return new SalesOrderLineCalculation(
            order,
            product.ProductId,
            product.UnitId,
            requested.Quantity,
            requested.UnitPrice,
            requested.DiscountPercent,
            discount,
            tax,
            taxableBase,
            product.Cost);
    }

    internal static SalesOrderCalculation BuildSalesOrder(
        SaveSalesOrderCommand command,
        SalesOrderReferences references,
        DateTime today)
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

        return new SalesOrderCalculation(
            date,
            date.AddDays(Math.Max(references.Condition.Days, 0)),
            command.Reference.Trim(),
            references.Customer.CustomerId,
            Truncate(customerName, 100),
            references.Condition.ConditionId,
            references.Condition.Days > 0 ? 1 : 0,
            references.Customer.SalespersonId,
            references.Customer.RouteId,
            command.Comment.Trim(),
            subtotal,
            discount,
            tax,
            subtotal - discount + tax,
            lines.Sum(line => Round(line.UnitCost * line.Quantity)),
            lines);
    }

    /// <summary>
    /// XML que lee dbo.pa_inv_pedidos: nodo Encabezado con los campos que consulta vía
    /// T.Item.query(...) y un nodo Detalle por línea (Encabezado/Detalle). En INSERTAR el proc ignora
    /// Numped y genera el número con la secuencia 9 de la sucursal.
    /// </summary>
    internal static XElement BuildSalesOrderXml(
        SalesOrderCalculation order,
        string process,
        string number,
        int userId,
        int branch)
    {
        var culture = CultureInfo.InvariantCulture;
        string Money(decimal value) => value.ToString("0.00", culture);
        string Qty(decimal value) => value.ToString("0.0000", culture);
        string DateOnly(DateTime value) => value.ToString("yyyy-MM-dd", culture);

        var encabezado = new XElement(
            "Encabezado",
            new XElement("Proceso", process),
            new XElement("Numped", number),
            new XElement("Fecped", DateOnly(order.Date)),
            new XElement("Refped", order.Reference),
            new XElement("Totped", Money(order.Total)),
            new XElement("Totdes", Money(order.Discount)),
            new XElement("Codcli", order.CustomerId),
            new XElement("Codcon", order.ConditionId),
            new XElement("Tipped", order.OrderType),
            new XElement("Codven", order.SalespersonId),
            new XElement("Venped", DateOnly(order.DueDate)),
            new XElement("Totitb", Money(order.Tax)),
            new XElement("Nomcli", order.CustomerName),
            new XElement("Totfle", Money(0m)),
            new XElement("Codusu", userId),
            new XElement("Totcos", Money(order.TotalCost)),
            new XElement("Comped", order.Comment),
            new XElement("Subtot", Money(order.Subtotal)),
            // estped vacío = pendiente; lo llena pa_inv_factura con el número de factura al despacharlo.
            new XElement("Estped", string.Empty),
            new XElement("Sucursal", branch),
            // Recibidoen / Puid son de la sincronización con la app móvil; en pedidos de escritorio van vacíos.
            new XElement("Recibidoen", "1900-01-01"),
            new XElement("Puid", string.Empty),
            new XElement("Codrut", order.RouteId));

        foreach (var line in order.Lines)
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
                new XElement("Canent", 0)));
        }

        return encabezado;
    }

    /// <summary>Filtro de la consulta de clientes según el "Buscar por" de la pantalla legacy.</summary>
    internal static string BuildCustomerFilter(string? searchBy) =>
        (searchBy ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "codigo" => "(@Search IS NULL OR CAST(c.codcli AS varchar(20)) LIKE @Search + '%')",
            "rnc" => "(@Search IS NULL OR REPLACE(LTRIM(RTRIM(c.rnccli)), '-', '') LIKE REPLACE(@Search, '-', '') + '%')",
            "telefono" => "(@Search IS NULL OR c.telcli LIKE '%' + @Search + '%' OR c.celcli LIKE '%' + @Search + '%')",
            _ => "(@Search IS NULL OR LTRIM(RTRIM(c.nomcli)) LIKE '%' + @Search + '%')",
        };

    internal static Error? Validate(SaveSalesOrderCommand command)
    {
        if (command.CustomerId <= 0) return SalesOrderErrors.CustomerRequired;
        if (command.ConditionId <= 0) return SalesOrderErrors.ConditionRequired;
        if (command.Lines.Count == 0) return SalesOrderErrors.LinesRequired;
        if ((command.Reference ?? string.Empty).Trim().Length > 15 ||
            (command.Comment ?? string.Empty).Trim().Length > 200 ||
            (command.CustomerName?.Trim().Length ?? 0) > 100)
        {
            return SalesOrderErrors.InvalidHeader;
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
            ? SalesOrderErrors.InvalidLine
            : null;
    }

    private async Task<Result<SalesOrderDto>> SaveAsync(
        string? number,
        SaveSalesOrderCommand command,
        CancellationToken cancellationToken)
    {
        command = command with
        {
            Reference = command.Reference ?? string.Empty,
            Comment = command.Comment ?? string.Empty,
            Lines = command.Lines ?? [],
        };

        var validationError = Validate(command);
        if (validationError is not null)
        {
            return Result<SalesOrderDto>.Failure(validationError);
        }

        var operatorResult = ResolveOperator();
        if (!operatorResult.IsSuccess)
        {
            return Result<SalesOrderDto>.Failure(operatorResult.Error);
        }

        var (userId, branch) = operatorResult.Value;
        var updating = number is not null;
        string savedNumber;

        await using (var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken))
        {
            // Sin transacción .NET ambiente: pa_inv_pedidos maneja su propia transacción. El lock de
            // sesión serializa altas, modificaciones y anulaciones de pedidos hechas desde DukeERP.
            await SqlApplicationLock.AcquireSessionAsync(connection, LockResource, cancellationToken);
            try
            {
                if (updating)
                {
                    var state = await LoadStateAsync(connection, number!, cancellationToken);
                    if (state is null)
                    {
                        return Result<SalesOrderDto>.Failure(SalesOrderErrors.NotFound(number!));
                    }

                    if (!state.IsEditable)
                    {
                        return Result<SalesOrderDto>.Failure(SalesOrderErrors.NotEditable(number!));
                    }
                }

                var references = await LoadReferencesAsync(connection, null, command, cancellationToken);
                if (!references.IsSuccess || references.Value is null)
                {
                    return Result<SalesOrderDto>.Failure(references.Error);
                }

                var order = BuildSalesOrder(command, references.Value, DateTime.Now.Date);
                var xml = BuildSalesOrderXml(
                    order,
                    updating ? ProcessUpdate : ProcessInsert,
                    number ?? string.Empty,
                    userId,
                    branch);

                var parameters = new DynamicParameters();
                parameters.Add("cDetalle_xml", xml.ToString(), DbType.Xml);
                var procResult = (await connection.QueryAsync<LegacyProcResult>(new CommandDefinition(
                    "dbo.pa_inv_pedidos",
                    parameters,
                    commandType: CommandType.StoredProcedure,
                    cancellationToken: cancellationToken))).FirstOrDefault();

                savedNumber = procResult?.Retorno?.Trim() ?? string.Empty;
                var succeeded = updating
                    ? string.Equals(savedNumber, number, StringComparison.OrdinalIgnoreCase)
                    : savedNumber.Length > 0;

                if (!succeeded)
                {
                    return Result<SalesOrderDto>.Failure(SalesOrderErrors.ProcedureFailed(DescribeProcedureFailure(procResult)));
                }
            }
            finally
            {
                await SqlApplicationLock.ReleaseSessionAsync(connection, LockResource, CancellationToken.None);
            }
        }

        return await ReloadAsync(savedNumber, cancellationToken);
    }

    private async Task<Result<SalesOrderDto>> ReloadAsync(string number, CancellationToken cancellationToken)
    {
        var order = await GetByNumberAsync(number, cancellationToken);
        return order is null
            ? Result<SalesOrderDto>.Failure(SalesOrderErrors.NotFound(number))
            : Result<SalesOrderDto>.Success(order);
    }

    private static async Task<SalesOrderStateRow?> LoadStateAsync(
        DbConnection connection,
        string number,
        CancellationToken cancellationToken) =>
        await connection.QuerySingleOrDefaultAsync<SalesOrderStateRow>(new CommandDefinition(
            $"""
            SELECT TOP (1) {IsEditableSql(null)} AS IsEditable
            FROM dbo.invdbfpedidos
            WHERE numped = @Number;
            """,
            new { Number = number },
            cancellationToken: cancellationToken));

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
            return Result<(int, int)>.Failure(SalesOrderErrors.UserRequired);
        }

        return Result<(int, int)>.Success((userId, ParseIntOrDefault(contextResult.Value.Sucursal, 1)));
    }

    private int ResolveBranch()
    {
        var contextResult = _contextAccessor.GetContext();
        return contextResult.IsSuccess && contextResult.Value is not null
            ? ParseIntOrDefault(contextResult.Value.Sucursal, 1)
            : 1;
    }

    private static async Task<Result<SalesOrderReferences>> LoadReferencesAsync(
        DbConnection connection,
        DbTransaction? transaction,
        SaveSalesOrderCommand command,
        CancellationToken cancellationToken)
    {
        var customer = await connection.QuerySingleOrDefaultAsync<SalesOrderCustomerRow>(new CommandDefinition(
            """
            SELECT TOP (1)
                codcli AS CustomerId,
                LTRIM(RTRIM(nomcli)) AS Name,
                COALESCE(codven, 0) AS SalespersonId,
                COALESCE(codrut, 0) AS RouteId,
                CASE WHEN COALESCE(noitbi, 0) = 1 THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS TaxExempt
            FROM Duke_Comun.dbo.cxcdbfclientes
            WHERE codcli = @CustomerId AND nulo = 0;
            """,
            new { command.CustomerId },
            transaction,
            cancellationToken: cancellationToken));

        var condition = await connection.QuerySingleOrDefaultAsync<SalesOrderConditionRow>(new CommandDefinition(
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
            return Result<SalesOrderReferences>.Failure(SalesOrderErrors.InvalidReference);
        }

        if (customer.SalespersonId <= 0)
        {
            return Result<SalesOrderReferences>.Failure(SalesOrderErrors.SalespersonMissing);
        }

        var productIds = command.Lines.Select(line => line.ProductId).Distinct().ToArray();
        var products = (await connection.QueryAsync<SalesOrderProductRow>(new CommandDefinition(
            """
            SELECT
                p.codpro AS ProductId,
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
            return Result<SalesOrderReferences>.Failure(SalesOrderErrors.InvalidReference);
        }

        return Result<SalesOrderReferences>.Success(new SalesOrderReferences(customer, condition, products));
    }

    // Columnas de teléfono legacy con máscara FoxPro ("-  --  -"): se devuelven vacías si no hay dígitos.
    private static string CleanPhoneSql(string column) => $"""
        CASE WHEN REPLACE(REPLACE(LTRIM(RTRIM(ISNULL({column}, ''))), '-', ''), ' ', '') = '' THEN N''
             ELSE LTRIM(RTRIM({column})) END
        """;

    private static string StatusSql(string? alias)
    {
        var prefix = alias is null ? string.Empty : alias + ".";
        return $"""
            CASE WHEN {prefix}nulo = 1 THEN N'{SalesOrderStatus.Cancelled}'
                 WHEN LTRIM(RTRIM(ISNULL({prefix}estped, ''))) <> '' THEN N'{SalesOrderStatus.Processed}'
                 ELSE N'{SalesOrderStatus.Active}' END
            """;
    }

    private static string IsEditableSql(string? alias)
    {
        var prefix = alias is null ? string.Empty : alias + ".";
        return $"""
            CASE WHEN {prefix}nulo = 0 AND LTRIM(RTRIM(ISNULL({prefix}estped, ''))) = ''
                 THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END
            """;
    }

    private static string DescribeProcedureFailure(LegacyProcResult? procResult)
    {
        var message = string.IsNullOrWhiteSpace(procResult?.CErrorMessage)
            ? "No se pudo procesar el pedido."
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

    internal sealed record SalesOrderCustomerRow(
        int CustomerId,
        string Name,
        int SalespersonId,
        int RouteId,
        bool TaxExempt);

    internal sealed record SalesOrderConditionRow(int ConditionId, int Days);

    internal sealed record SalesOrderProductRow(int ProductId, int UnitId, int IsTaxable, decimal Cost);

    internal sealed record SalesOrderReferences(
        SalesOrderCustomerRow Customer,
        SalesOrderConditionRow Condition,
        IReadOnlyDictionary<int, SalesOrderProductRow> Products);

    internal sealed record SalesOrderLineCalculation(
        int Order,
        int ProductId,
        int UnitId,
        decimal Quantity,
        decimal UnitPrice,
        decimal DiscountPercent,
        decimal Discount,
        decimal Tax,
        decimal TaxableBase,
        decimal UnitCost);

    internal sealed record SalesOrderCalculation(
        DateTime Date,
        DateTime DueDate,
        string Reference,
        int CustomerId,
        string CustomerName,
        int ConditionId,
        int OrderType,
        int SalespersonId,
        int RouteId,
        string Comment,
        decimal Subtotal,
        decimal Discount,
        decimal Tax,
        decimal Total,
        decimal TotalCost,
        IReadOnlyList<SalesOrderLineCalculation> Lines);

    private sealed record SalesOrderStateRow(bool IsEditable);
}
