using System.Data;
using System.Globalization;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Platform;
using DukeERP.Application.Modules.SalesReturns;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.SalesReturns;
using DukeERP.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;

namespace DukeERP.Infrastructure.Modules.SalesReturns;

public sealed class SalesReturnService : ISalesReturnService
{
    private readonly ISqlConnectionFactory _connectionFactory;
    private readonly IOperationalContextAccessor _contextAccessor;

    public SalesReturnService(
        ISqlConnectionFactory connectionFactory,
        IOperationalContextAccessor contextAccessor)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        ArgumentNullException.ThrowIfNull(contextAccessor);
        _connectionFactory = connectionFactory;
        _contextAccessor = contextAccessor;
    }

    public async Task<PagedResult<SalesReturnInvoiceSummaryDto>> GetInvoicesAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var searchValue = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        const string filter = """
            nulo = 0
            AND totfac > ISNULL(totdev, 0)
            AND (@Search IS NULL OR @Search = ''
                OR LTRIM(RTRIM(numfac)) LIKE '%' + @Search + '%'
                OR LTRIM(RTRIM(nomcli)) LIKE '%' + @Search + '%'
                OR LTRIM(RTRIM(rnccli)) LIKE '%' + @Search + '%'
                OR LTRIM(RTRIM(ncffac)) LIKE '%' + @Search + '%')
            """;
        var totalItems = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) FROM dbo.view_inv_ventas WITH (NOLOCK) WHERE {filter};",
            new { Search = searchValue }, cancellationToken: cancellationToken));

        var items = (await connection.QueryAsync<SalesReturnInvoiceSummaryDto>(new CommandDefinition(
            $"""
            WITH EligibleInvoices AS
            (
                SELECT
                    LTRIM(RTRIM(numfac)) AS Number,
                    fecfac AS Date,
                    LTRIM(RTRIM(ncffac)) AS Ncf,
                    LTRIM(RTRIM(nomcli)) AS ClientName,
                    LTRIM(RTRIM(rnccli)) AS ClientTaxId,
                    tipfac AS InvoiceKind,
                    totfac AS Total,
                    ISNULL(totdev, 0) AS ReturnedTotal,
                    ROW_NUMBER() OVER (ORDER BY fecfac DESC, numfac DESC) AS RowNumber
                FROM dbo.view_inv_ventas WITH (NOLOCK)
                WHERE {filter}
            )
            SELECT Number, Date, Ncf, ClientName, ClientTaxId, InvoiceKind, Total, ReturnedTotal
            FROM EligibleInvoices
            WHERE RowNumber > @Offset AND RowNumber <= @Offset + @PageSize
            ORDER BY RowNumber;
            """,
            new { Search = searchValue, Offset = (page - 1) * pageSize, PageSize = pageSize },
            cancellationToken: cancellationToken))).AsList();

        return new PagedResult<SalesReturnInvoiceSummaryDto>(
            items, page, pageSize, totalItems, totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize));
    }

    public async Task<SalesReturnInvoiceDto?> GetInvoiceAsync(
        string number,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var header = await connection.QuerySingleOrDefaultAsync<SalesReturnInvoiceDto>(new CommandDefinition(
            """
            SELECT
                LTRIM(RTRIM(v.numfac)) AS Number,
                v.fecfac AS Date,
                LTRIM(RTRIM(v.ncffac)) AS Ncf,
                LTRIM(RTRIM(v.nomcli)) AS ClientName,
                LTRIM(RTRIM(v.rnccli)) AS ClientTaxId,
                LTRIM(RTRIM(v.dircli)) AS ClientAddress,
                v.codcli AS ClientId,
                v.tipfac AS InvoiceKind,
                v.codven AS SalespersonId,
                v.totfac AS Total,
                ISNULL(v.totdev, 0) AS ReturnedTotal,
                ISNULL(v.balcli, 0) AS Balance,
                ISNULL(f.sucursal, 1) AS Branch,
                ISNULL(f.codalm, 1) AS Warehouse,
                ISNULL(v.moneda, 1) AS Currency,
                ISNULL(v.tasa, 1) AS ExchangeRate
            FROM dbo.view_inv_ventas AS v
            INNER JOIN dbo.invdbfventas AS f ON f.numfac = v.numfac
            WHERE v.numfac = @Number AND v.nulo = 0;
            """,
            new { Number = number.Trim() }, cancellationToken: cancellationToken));

        if (header is null)
        {
            return null;
        }

        var lines = (await connection.QueryAsync<SalesReturnInvoiceLineDto>(new CommandDefinition(
            """
            SELECT
                d.numord AS [Order],
                d.codpro AS ProductId,
                d.coduni AS UnitId,
                LTRIM(RTRIM(d.despro)) AS Description,
                COALESCE(LTRIM(RTRIM(v.abruni)), N'') AS Unit,
                d.canven AS SoldQuantity,
                ISNULL(d.candev, 0) AS ReturnedQuantity,
                CASE WHEN d.canven - ISNULL(d.candev, 0) > 0
                     THEN d.canven - ISNULL(d.candev, 0) ELSE 0 END AS AvailableQuantity,
                d.preven AS UnitPrice,
                d.mondes AS Discount,
                d.monitb AS Tax,
                ISNULL(d.tasitb, 0) AS TaxRate
            FROM dbo.invdbfdetventas AS d
            LEFT JOIN dbo.view_Inv_detalle_Ventas AS v
                ON v.numfac = d.numfac AND v.numord = d.numord
            WHERE d.numfac = @Number
            ORDER BY d.numord;
            """,
            new { Number = header.Number }, cancellationToken: cancellationToken))).AsList();

        return header with { Lines = lines };
    }

    public async Task<Result<SalesReturnCreatedDto>> CreateAsync(
        CreateSalesReturnCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var number = command.InvoiceNumber?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(number) || number.Length > 10 || command.Date == default ||
            command.Comment is null || command.Comment.Length > 100 || command.AccountingLines is null)
        {
            return Result<SalesReturnCreatedDto>.Failure(SalesReturnErrors.InvalidInvoice);
        }

        if (command.Lines is null || command.Lines.Count == 0)
        {
            return Result<SalesReturnCreatedDto>.Failure(SalesReturnErrors.LinesRequired);
        }

        if (command.Lines.Any(line => line.Order <= 0 || line.Quantity <= 0) ||
            command.Lines.Select(line => line.Order).Distinct().Count() != command.Lines.Count)
        {
            return Result<SalesReturnCreatedDto>.Failure(SalesReturnErrors.InvalidLines);
        }

        if (command.Lines.Any(line => line.Quantity != Round(line.Quantity)))
        {
            return Result<SalesReturnCreatedDto>.Failure(SalesReturnErrors.QuantityPrecision);
        }

        var contextResult = _contextAccessor.GetContext();
        if (!contextResult.IsSuccess || contextResult.Value is null ||
            !int.TryParse(contextResult.Value.Usuario, out var userId) || userId <= 0 ||
            !int.TryParse(contextResult.Value.Sucursal, out var contextBranch) || contextBranch <= 0)
        {
            return Result<SalesReturnCreatedDto>.Failure(
                contextResult.IsSuccess ? SalesReturnErrors.InvalidContext : contextResult.Error);
        }

        const string lockResourcePrefix = "DukeERP:SalesReturn:";
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await SqlApplicationLock.AcquireSessionAsync(connection, lockResourcePrefix + number, cancellationToken);
        try
        {
            var invoice = await ReadInvoiceAsync(connection, number, cancellationToken);
            if (invoice is null)
            {
                return Result<SalesReturnCreatedDto>.Failure(SalesReturnErrors.InvoiceNotFound(number));
            }

            if (invoice.IsCanceled || invoice.Header.InvoiceKind is not (0 or 1))
            {
                return Result<SalesReturnCreatedDto>.Failure(SalesReturnErrors.InvalidInvoice);
            }

            var requestedLines = command.Lines.ToDictionary(line => line.Order);
            var selected = invoice.Lines.Where(line => requestedLines.ContainsKey(line.Order)).ToList();
            if (selected.Count != requestedLines.Count)
            {
                return Result<SalesReturnCreatedDto>.Failure(SalesReturnErrors.InvalidLines);
            }

            foreach (var line in selected)
            {
                var quantity = requestedLines[line.Order].Quantity;
                if (quantity > line.SoldQuantity - line.ReturnedQuantity)
                {
                    return Result<SalesReturnCreatedDto>.Failure(SalesReturnErrors.QuantityUnavailable);
                }
            }

            if (!IsRefundMethodAllowed(invoice.Header.InvoiceKind, command.RefundMethod))
            {
                return Result<SalesReturnCreatedDto>.Failure(SalesReturnErrors.InvalidRefundMethod);
            }

            var totals = CalculateReturn(selected, requestedLines, command.ReturnTax);
            if (totals.Total <= 0)
            {
                return Result<SalesReturnCreatedDto>.Failure(SalesReturnErrors.InvalidLines);
            }

            var accountingError = await ValidateAccountingAsync(connection, command.AccountingLines, cancellationToken);
            if (accountingError is not null)
            {
                return Result<SalesReturnCreatedDto>.Failure(accountingError);
            }

            var detailXml = BuildDetailXml(
                invoice.Header, selected, requestedLines, totals, command, userId, contextBranch);
            var accountingXml = BuildAccountingXml(command.AccountingLines, userId);
            var parameters = new DynamicParameters();
            parameters.Add("cDetalle_xml", detailXml.ToString(SaveOptions.DisableFormatting), DbType.Xml);
            parameters.Add("Contabilidad_xml", accountingXml.ToString(SaveOptions.DisableFormatting), DbType.Xml);

            var rows = (await connection.QueryAsync<LegacyProcedureResult>(new CommandDefinition(
                "dbo.pa_Inv_devoluciones_ventas",
                parameters,
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken))).AsList();
            var result = rows.FirstOrDefault();
            var returnNumber = result?.Retorno?.Trim();
            if (string.IsNullOrWhiteSpace(returnNumber) || returnNumber == "0")
            {
                var message = string.IsNullOrWhiteSpace(result?.CErrorMessage)
                    ? "El procedimiento de devoluciones no confirmó el registro."
                    : result!.CErrorMessage!;
                return Result<SalesReturnCreatedDto>.Failure(SalesReturnErrors.ProcedureFailed(message));
            }

            var savedReturn = await connection.QuerySingleOrDefaultAsync<SavedReturnRow>(new CommandDefinition(
                "SELECT LTRIM(RTRIM(ncfdev)) AS Ncf, totdev AS Total, totitb AS Tax FROM dbo.invdbfdevventas WHERE numdev = @Number AND nulo = 0;",
                new { Number = returnNumber }, cancellationToken: cancellationToken));
            if (savedReturn is null)
            {
                return Result<SalesReturnCreatedDto>.Failure(SalesReturnErrors.ProcedureFailed(
                    "El procedimiento indicó éxito, pero no se encontraron los datos guardados. Revise el estado de la factura antes de volver a procesar."));
            }

            return Result<SalesReturnCreatedDto>.Success(new SalesReturnCreatedDto
            {
                Number = returnNumber,
                InvoiceNumber = number,
                Ncf = savedReturn.Ncf.Trim(),
                Subtotal = Round(savedReturn.Total - savedReturn.Tax),
                Tax = savedReturn.Tax,
                Total = savedReturn.Total,
                RefundMethod = command.RefundMethod
            });
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, lockResourcePrefix + number, CancellationToken.None);
        }
    }

    public async Task<PagedResult<SalesReturnSummaryDto>> GetReturnsAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var searchValue = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        const string filter = """
            (@Search IS NULL OR @Search = ''
                OR LTRIM(RTRIM(numdev)) LIKE '%' + @Search + '%'
                OR LTRIM(RTRIM(numfac)) LIKE '%' + @Search + '%'
                OR LTRIM(RTRIM(nomcli)) LIKE '%' + @Search + '%'
                OR LTRIM(RTRIM(ncfdev)) LIKE '%' + @Search + '%')
            """;
        var totalItems = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) FROM dbo.view_inv_dev_ventas WITH (NOLOCK) WHERE {filter};",
            new { Search = searchValue }, cancellationToken: cancellationToken));
        var items = (await connection.QueryAsync<SalesReturnSummaryDto>(new CommandDefinition(
            $"""
            WITH Returns AS
            (
                SELECT
                    LTRIM(RTRIM(numdev)) AS Number,
                    fecdev AS Date,
                    LTRIM(RTRIM(numfac)) AS InvoiceNumber,
                    LTRIM(RTRIM(ncfdev)) AS Ncf,
                    LTRIM(RTRIM(nomcli)) AS ClientName,
                    totdev AS Total,
                    totitb AS Tax,
                    tipfac AS InvoiceKind,
                    CAST(nulo AS bit) AS IsCanceled,
                    CASE WHEN nulo <> 0 THEN feccan END AS CancellationDate,
                    LTRIM(RTRIM(notcan)) AS CancellationReason,
                    ROW_NUMBER() OVER (ORDER BY fecdev DESC, numdev DESC) AS RowNumber
                FROM dbo.view_inv_dev_ventas WITH (NOLOCK)
                WHERE {filter}
            )
            SELECT Number, Date, InvoiceNumber, Ncf, ClientName, Total, Tax, InvoiceKind,
                   IsCanceled, CancellationDate, CancellationReason
            FROM Returns
            WHERE RowNumber > @Offset AND RowNumber <= @Offset + @PageSize
            ORDER BY RowNumber;
            """,
            new { Search = searchValue, Offset = (page - 1) * pageSize, PageSize = pageSize },
            cancellationToken: cancellationToken))).AsList();
        return new PagedResult<SalesReturnSummaryDto>(
            items, page, pageSize, totalItems, totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize));
    }

    public async Task<SalesReturnPrintDto?> GetForPrintAsync(
        string number,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var header = await connection.QuerySingleOrDefaultAsync<SalesReturnPrintDto>(new CommandDefinition(
            """
            SELECT
                LTRIM(RTRIM(d.numdev)) AS Number,
                d.fecdev AS Date,
                LTRIM(RTRIM(d.ncfdev)) AS Ncf,
                LTRIM(RTRIM(d.numfac)) AS InvoiceNumber,
                LTRIM(RTRIM(d.ncfmod)) AS InvoiceNcf,
                LTRIM(RTRIM(d.nomcli)) AS ClientName,
                LTRIM(RTRIM(d.rnccli)) AS ClientTaxId,
                LTRIM(RTRIM(d.dircli)) AS ClientAddress,
                LTRIM(RTRIM(d.notdev)) AS Comment,
                d.tipfac AS InvoiceKind,
                CAST(d.nulo AS bit) AS IsCanceled,
                CASE WHEN d.nulo <> 0 THEN d.feccan END AS CancellationDate,
                LTRIM(RTRIM(d.notcan)) AS CancellationReason,
                d.totimp AS Subtotal,
                d.totitb AS Tax,
                d.totdev AS Total,
                ISNULL(d.totefe, 0) AS CashAmount,
                ISNULL(d.totvou, 0) AS VoucherAmount,
                ISNULL(d.totcre, 0) AS CreditAmount
            FROM dbo.view_inv_dev_ventas AS d
            WHERE d.numdev = @Number;
            """,
            new { Number = number.Trim() }, cancellationToken: cancellationToken));
        if (header is null)
        {
            return null;
        }

        var lines = (await connection.QueryAsync<SalesReturnPrintLineDto>(new CommandDefinition(
            """
            SELECT
                COALESCE(NULLIF(LTRIM(RTRIM(d.despro)), N''), LTRIM(RTRIM(v.despro)), N'') AS Description,
                COALESCE(LTRIM(RTRIM(v.abruni)), N'') AS Unit,
                d.candev AS Quantity,
                d.predev AS UnitPrice,
                d.monitb AS Tax,
                d.monimp + d.monitb AS Amount
            FROM dbo.invdbfdetdevventas AS d
            OUTER APPLY (SELECT TOP (1) despro, abruni FROM dbo.view_inv_detalle_dev_ventas AS legacy
                         WHERE legacy.numdev = d.numdev AND legacy.codpro = d.codpro AND legacy.coduni = d.coduni) AS v
            WHERE d.numdev = @Number
            ORDER BY d.numord, d.codpro;
            """,
            new { Number = header.Number }, cancellationToken: cancellationToken))).AsList();
        return header with { Lines = lines };
    }

    public async Task<Result<SalesReturnCanceledDto>> CancelAsync(
        string number,
        CancelSalesReturnCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (string.IsNullOrWhiteSpace(number) || number.Trim().Length > 10 || command.Date == default ||
            string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length > 70)
        {
            return Result<SalesReturnCanceledDto>.Failure(SalesReturnErrors.InvalidCancellation);
        }

        number = number.Trim();
        var contextResult = _contextAccessor.GetContext();
        if (!contextResult.IsSuccess || contextResult.Value is null ||
            !int.TryParse(contextResult.Value.Usuario, out var userId) || userId <= 0 ||
            !int.TryParse(contextResult.Value.Sucursal, out var branch) || branch is <= 0 or > 255)
        {
            return Result<SalesReturnCanceledDto>.Failure(
                contextResult.IsSuccess ? SalesReturnErrors.InvalidContext : contextResult.Error);
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var invoiceNumber = await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            "SELECT LTRIM(RTRIM(refdev)) FROM dbo.invdbfdevventas WHERE numdev = @Number;",
            new { Number = number }, cancellationToken: cancellationToken));
        if (string.IsNullOrWhiteSpace(invoiceNumber))
        {
            return Result<SalesReturnCanceledDto>.Failure(SalesReturnErrors.ReturnNotFound(number));
        }

        var resource = "DukeERP:SalesReturn:" + invoiceNumber;
        await SqlApplicationLock.AcquireSessionAsync(connection, resource, cancellationToken);
        try
        {
            // The outer transaction keeps the legacy reversal and corrections atomic. A legacy
            // ROLLBACK may end this transaction; check Connection before rollback and handle SQL 266.
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            try
            {
                var header = await connection.QuerySingleOrDefaultAsync<CancellationHeader>(new CommandDefinition(
                    """
                    SELECT LTRIM(RTRIM(refdev)) AS InvoiceNumber, totdev AS Total, nulo AS IsCanceled,
                           ISNULL(sucursal, 1) AS Branch, ISNULL(numvou, 0) AS VoucherId
                    FROM dbo.invdbfdevventas WITH (UPDLOCK, HOLDLOCK) WHERE numdev = @Number;
                    """, new { Number = number }, transaction, cancellationToken: cancellationToken));
                if (header is null) return Result<SalesReturnCanceledDto>.Failure(SalesReturnErrors.ReturnNotFound(number));
                if (header.IsCanceled != 0) return Result<SalesReturnCanceledDto>.Failure(SalesReturnErrors.AlreadyCanceled);
                if (header.InvoiceNumber != invoiceNumber || header.Branch is <= 0 or > 255)
                    return Result<SalesReturnCanceledDto>.Failure(SalesReturnErrors.CannotCancel);

                var returnedTotal = await connection.QuerySingleOrDefaultAsync<decimal?>(new CommandDefinition(
                    "SELECT totdev FROM dbo.invdbfventas WITH (UPDLOCK, HOLDLOCK) WHERE numfac = @InvoiceNumber;",
                    new { InvoiceNumber = invoiceNumber }, transaction, cancellationToken: cancellationToken));
                var invoiceLines = (await connection.QueryAsync<InvoiceReturnBalance>(new CommandDefinition(
                    """
                    SELECT numord AS [Order], codpro AS ProductId, coduni AS UnitId,
                           ISNULL(candev, 0) AS Quantity, ISNULL(cosdev, 0) AS Cost
                    FROM dbo.invdbfdetventas WITH (UPDLOCK, HOLDLOCK) WHERE numfac = @InvoiceNumber;
                    """, new { InvoiceNumber = invoiceNumber }, transaction, cancellationToken: cancellationToken))).AsList();
                var returnedLines = (await connection.QueryAsync<ReturnedLine>(new CommandDefinition(
                    """
                    SELECT ISNULL(numord, 0) AS [Order], codpro AS ProductId, coduni AS UnitId,
                           ISNULL(candev, 0) AS Quantity, ISNULL(moncos, 0) AS Cost
                    FROM dbo.invdbfdetdevventas WITH (UPDLOCK, HOLDLOCK) WHERE numdev = @Number;
                    """, new { Number = number }, transaction, cancellationToken: cancellationToken))).AsList();
                var reversed = SalesReturnReversal.Calculate(invoiceLines, returnedLines);
                if (reversed is null || returnedTotal is null || header.Total <= 0 || returnedTotal < header.Total)
                    return Result<SalesReturnCanceledDto>.Failure(SalesReturnErrors.CannotCancel);

                if (header.VoucherId > 0)
                {
                    // Prevent consumption of this voucher between legacy validation and reversal.
                    var unused = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                        "SELECT COUNT(*) FROM dbo.invdbfvoucher WITH (UPDLOCK, HOLDLOCK) WHERE numvou = @Id AND nulo = 0 AND balvou = monvou;",
                        new { Id = header.VoucherId }, transaction, cancellationToken: cancellationToken));
                    if (unused != 1) return Result<SalesReturnCanceledDto>.Failure(SalesReturnErrors.ProcedureFailed(
                        "El voucher de esta devolución fue utilizado o está inactivo y no permite anulación."));
                }

                var parameters = new DynamicParameters();
                parameters.Add("Numdev", number, DbType.AnsiString, size: 10);
                parameters.Add("Notcan", command.Reason.Trim(), DbType.AnsiString, size: 70);
                parameters.Add("Feccan", command.Date.Date, DbType.Date);
                parameters.Add("Usucan", userId, DbType.Int32);
                parameters.Add("Codanu", 0, DbType.Byte); // Verified legacy parameter is unused.
                parameters.Add("Sucursal", header.Branch, DbType.Byte);
                var results = (await connection.QueryAsync<LegacyProcedureResult>(new CommandDefinition(
                    "dbo.pa_Inv_devoluciones_ventas_cancelacion", parameters, transaction,
                    commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken))).AsList();
                if (results.Count != 1 || results[0].Retorno?.Trim() != number || transaction.Connection is null)
                    return Result<SalesReturnCanceledDto>.Failure(SalesReturnErrors.ProcedureFailed(
                        results.FirstOrDefault(row => !string.IsNullOrWhiteSpace(row.CErrorMessage))?.CErrorMessage
                        ?? "El procedimiento no confirmó la anulación."));

                // Legacy joins only by product and subtracts unit cost. Restore the captured invoice
                // balances with the exact reversal by numord, including unchanged duplicate products.
                foreach (var line in reversed)
                {
                    var updated = await connection.ExecuteAsync(new CommandDefinition(
                        """
                        UPDATE dbo.invdbfdetventas SET candev = @Quantity, cosdev = @Cost
                        WHERE numfac = @InvoiceNumber AND numord = @Order AND codpro = @ProductId AND coduni = @UnitId;
                        """, new { InvoiceNumber = invoiceNumber, line.Order, line.ProductId, line.UnitId, line.Quantity, line.Cost },
                        transaction, cancellationToken: cancellationToken));
                    if (updated != 1) throw new InvalidOperationException("No se pudo reconciliar el detalle de la factura.");
                }

                var headerUpdated = await connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE dbo.invdbfventas SET totdev = @Total WHERE numfac = @InvoiceNumber;",
                    new { Total = returnedTotal.Value - header.Total, InvoiceNumber = invoiceNumber }, transaction,
                    cancellationToken: cancellationToken));
                var isCanceled = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM dbo.invdbfdevventas WHERE numdev = @Number AND nulo = 1;",
                    new { Number = number }, transaction, cancellationToken: cancellationToken));
                if (headerUpdated != 1 || isCanceled != 1) throw new InvalidOperationException("No se pudo verificar la anulación.");

                await transaction.CommitAsync(cancellationToken);
                return Result<SalesReturnCanceledDto>.Success(new SalesReturnCanceledDto(
                    number, invoiceNumber, command.Date.Date, command.Reason.Trim()));
            }
            catch (SqlException exception)
            {
                return Result<SalesReturnCanceledDto>.Failure(SalesReturnErrors.ProcedureFailed(exception.Message));
            }
            finally
            {
                if (transaction.Connection is not null) await transaction.RollbackAsync(CancellationToken.None);
            }
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, resource, CancellationToken.None);
        }
    }

    private sealed record CancellationHeader
    {
        public string InvoiceNumber { get; init; } = string.Empty;
        public decimal Total { get; init; }
        public int IsCanceled { get; init; }
        public int Branch { get; init; }
        public int VoucherId { get; init; }
    }

    private static async Task<InvoiceSnapshot?> ReadInvoiceAsync(
        IDbConnection connection,
        string number,
        CancellationToken cancellationToken)
    {
        var header = await connection.QuerySingleOrDefaultAsync<InvoiceHeaderRow>(new CommandDefinition(
            """
            SELECT
                LTRIM(RTRIM(v.numfac)) AS Number,
                v.fecfac AS Date,
                LTRIM(RTRIM(v.ncffac)) AS Ncf,
                LTRIM(RTRIM(v.nomcli)) AS ClientName,
                LTRIM(RTRIM(v.rnccli)) AS ClientTaxId,
                LTRIM(RTRIM(v.dircli)) AS ClientAddress,
                v.codcli AS ClientId,
                v.tipfac AS InvoiceKind,
                v.codven AS SalespersonId,
                v.totfac AS Total,
                ISNULL(v.totdev, 0) AS ReturnedTotal,
                ISNULL(v.balcli, 0) AS Balance,
                ISNULL(f.sucursal, 1) AS Branch,
                ISNULL(f.codalm, 1) AS Warehouse,
                ISNULL(v.moneda, 1) AS Currency,
                ISNULL(v.tasa, 1) AS ExchangeRate,
                ISNULL(f.faccer, 0) AS Faccer,
                LTRIM(RTRIM(ISNULL(f.numnif, ''))) AS Numnif,
                LTRIM(RTRIM(ISNULL(f.numcaj, ''))) AS CashRegister,
                ISNULL(f.totgraesp, 0) AS SpecialTaxable,
                ISNULL(f.nulo, 0) AS IsCanceled
            FROM dbo.view_inv_ventas AS v
            INNER JOIN dbo.invdbfventas AS f ON f.numfac = v.numfac
            WHERE v.numfac = @Number;
            """,
            new { Number = number }, cancellationToken: cancellationToken));
        if (header is null)
        {
            return null;
        }

        var lines = (await connection.QueryAsync<InvoiceLineRow>(new CommandDefinition(
            """
            SELECT
                d.numord AS [Order],
                d.codpro AS ProductId,
                d.coduni AS UnitId,
                LTRIM(RTRIM(d.despro)) AS Description,
                COALESCE(LTRIM(RTRIM(v.abruni)), N'') AS Unit,
                d.canven AS SoldQuantity,
                ISNULL(d.candev, 0) AS ReturnedQuantity,
                d.preven AS UnitPrice,
                ISNULL(d.mondes, 0) AS Discount,
                ISNULL(d.monitb, 0) AS Tax,
                ISNULL(d.monimp, 0) AS TaxableBase,
                ISNULL(d.moncos, 0) AS Cost,
                ISNULL(d.itbpro, 0) AS Taxable,
                ISNULL(d.contenido, 1) AS Content,
                ISNULL(d.conuni, 1) AS UnitContent,
                ISNULL(d.tasitb, 0) AS TaxRate
            FROM dbo.invdbfdetventas AS d
            LEFT JOIN dbo.view_Inv_detalle_Ventas AS v
                ON v.numfac = d.numfac AND v.numord = d.numord
            WHERE d.numfac = @Number
            ORDER BY d.numord;
            """,
            new { Number = number }, cancellationToken: cancellationToken))).AsList();
        return new InvoiceSnapshot(header, lines);
    }

    internal static ReturnTotals CalculateReturn(
        IReadOnlyList<InvoiceLineRow> lines,
        Dictionary<int, SalesReturnLineInput> requested,
        bool returnTax)
    {
        decimal subtotal = 0;
        decimal tax = 0;
        decimal taxable = 0;
        decimal exempt = 0;
        decimal cost = 0;
        var entries = new List<ReturnLineAmounts>(lines.Count);
        foreach (var line in lines)
        {
            if (!requested.TryGetValue(line.Order, out var input))
            {
                continue;
            }

            var amounts = SalesReturnAmounts.Calculate(line.SoldQuantity, line.ReturnedQuantity, input.Quantity,
                line.UnitPrice, line.Discount, line.Tax, line.Cost, returnTax);
            var discount = amounts.Discount;
            var lineSubtotal = amounts.Subtotal;
            var lineTax = amounts.Tax;
            subtotal += lineSubtotal;
            tax += lineTax;
            if (line.Taxable != 0) taxable += lineSubtotal;
            else exempt += lineSubtotal;
            cost += amounts.Cost;
            entries.Add(new ReturnLineAmounts(line, input.Quantity, discount, lineSubtotal, lineTax,
                amounts.Cost));
        }

        subtotal = Round(subtotal);
        tax = Round(tax);
        return new ReturnTotals(subtotal, tax, Round(subtotal + tax), Round(taxable), Round(exempt), Round(cost), entries);
    }

    internal static XElement BuildDetailXml(
        InvoiceHeaderRow invoice,
        IReadOnlyList<InvoiceLineRow> lines,
        Dictionary<int, SalesReturnLineInput> requested,
        ReturnTotals totals,
        CreateSalesReturnCommand command,
        int userId,
        int contextBranch)
    {
        var cash = command.RefundMethod == "cash" ? totals.Total : 0;
        var voucher = command.RefundMethod == "voucher" ? totals.Total : 0;
        var credit = command.RefundMethod == "credit" ? totals.Total : 0;
        var tipdev = command.RefundMethod switch { "voucher" => 1, "cash" => 2, _ => 3 };
        var ncfType = GetReturnNcfType(invoice.Ncf);
        var ncfNumber = new XElement("Tipo_ncf", ncfType);
        var header = new XElement("Encabezado",
            new XElement("Fecdev", command.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new XElement("Refdev", invoice.Number),
            new XElement("Nomcli", invoice.ClientName),
            new XElement("Notdev", command.Comment.Trim()),
            new XElement("Ncfmod", invoice.Ncf),
            new XElement("Rnccli", invoice.ClientTaxId),
            ncfNumber,
            new XElement("Codcli", invoice.ClientId),
            new XElement("Codven", invoice.SalespersonId),
            new XElement("Codusu", userId),
            new XElement("Tipfac", invoice.InvoiceKind),
            new XElement("Sucursal", invoice.Branch > 0 ? invoice.Branch : contextBranch),
            new XElement("Moneda", invoice.Currency),
            new XElement("Codalm", invoice.Warehouse),
            new XElement("Totdev", Money(totals.Total)),
            new XElement("Totvou", Money(voucher)),
            new XElement("Totcre", Money(credit)),
            new XElement("Totitb", Money(totals.Tax)),
            new XElement("Totimp", Money(totals.Subtotal)),
            new XElement("Totgra", Money(totals.Taxable)),
            new XElement("Totexe", Money(totals.Exempt)),
            new XElement("Tasa", Money(invoice.ExchangeRate)),
            new XElement("Totcos", Money(totals.Cost)),
            new XElement("Totefe", Money(cash)),
            new XElement("Faccer", invoice.Faccer),
            new XElement("Numnif", invoice.Numnif),
            new XElement("Numcaj", invoice.CashRegister),
            new XElement("Totgraesp", Money(0)),
            new XElement("Tipdev", tipdev));

        foreach (var item in totals.Lines)
        {
            var line = item.Source;
            var quantity = item.Quantity;
            header.Add(new XElement("Detalle",
                new XElement("Codpro", line.ProductId),
                new XElement("Candev", Qty(quantity)),
                new XElement("Precio", Qty(line.UnitPrice)),
                new XElement("Coduni", line.UnitId),
                new XElement("Monitb", Money(item.Tax)),
                new XElement("Monimp", Money(item.Subtotal)),
                new XElement("Contenido", Qty(line.Content)),
                new XElement("Conuni", Qty(line.UnitContent)),
                new XElement("Moncos", Cost(item.Cost)),
                new XElement("Mondes", Money(item.Discount)),
                new XElement("Tasa_itbis", Money(line.TaxRate)),
                new XElement("Moncar", Money(0)),
                new XElement("Numord", line.Order),
                new XElement("Despro", line.Description),
                new XElement("Cantidad", Qty(quantity))));
        }

        return header;
    }

    internal static XElement BuildAccountingXml(
        IReadOnlyList<SalesReturnAccountingLineInput> lines,
        int userId)
    {
        var header = new XElement("Encabezado");
        if (lines.Count == 0)
        {
            header.Add(new XElement("Codtip", string.Empty));
            return header;
        }

        header.Add(
            new XElement("Codtip", "DV"),
            new XElement("Codusu", userId),
            new XElement("Retorno", 0),
            new XElement("Totdeb", Money(lines.Sum(line => line.Debit))),
            new XElement("Totcre", Money(lines.Sum(line => line.Credit))));
        foreach (var line in lines.OrderBy(line => line.Order))
        {
            header.Add(new XElement("Detalle",
                new XElement("Codcue", line.Account.Trim()),
                new XElement("Mondeb", Money(line.Debit)),
                new XElement("Moncre", Money(line.Credit)),
                new XElement("Orden", line.Order)));
        }
        return header;
    }

    private static async Task<Error?> ValidateAccountingAsync(
        IDbConnection connection,
        IReadOnlyList<SalesReturnAccountingLineInput> lines,
        CancellationToken cancellationToken)
    {
        if (lines.Count == 0) return null;
        if (lines.Any(line => string.IsNullOrWhiteSpace(line.Account) || line.Debit < 0 || line.Credit < 0 ||
                              line.Debit != Round(line.Debit) || line.Credit != Round(line.Credit) ||
                              (line.Debit > 0 && line.Credit > 0) || line.Order <= 0) ||
            lines.Select(line => line.Order).Distinct().Count() != lines.Count)
        {
            return SalesReturnErrors.AccountingNotBalanced;
        }

        var debit = Round(lines.Sum(line => line.Debit));
        var credit = Round(lines.Sum(line => line.Credit));
        if (debit <= 0 || debit != credit)
        {
            return SalesReturnErrors.AccountingNotBalanced;
        }

        var accounts = lines.Select(line => line.Account.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var activeCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(DISTINCT RTRIM(codcue)) FROM dbo.condbfcatalogo WHERE nulo = 0 AND RTRIM(codcue) IN @Accounts;",
            new { Accounts = accounts }, cancellationToken: cancellationToken));
        return activeCount == accounts.Length ? null : SalesReturnErrors.AccountingAccountInvalid;
    }

    private static bool IsRefundMethodAllowed(int invoiceKind, string method) =>
        invoiceKind == 0 ? method is "cash" or "voucher" : method == "credit";

    private static string GetReturnNcfType(string sourceNcf)
    {
        var value = sourceNcf.Trim();
        if (value.Length == 0) return string.Empty;
        if (value.StartsWith('E')) return "34";
        if (value.StartsWith('B')) return "04";
        if (value.StartsWith('A')) return "01";
        return string.Empty;
    }

    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
    private static string Qty(decimal value) => value.ToString("0.000000", CultureInfo.InvariantCulture);
    private static string Cost(decimal value) => value.ToString("0.000000", CultureInfo.InvariantCulture);

    private sealed record InvoiceSnapshot(InvoiceHeaderRow Header, IReadOnlyList<InvoiceLineRow> Lines)
    {
        public bool IsCanceled => Header.IsCanceled != 0;
    }

    internal sealed record InvoiceHeaderRow
    {
        public string Number { get; init; } = string.Empty;
        public DateTime Date { get; init; }
        public string Ncf { get; init; } = string.Empty;
        public string ClientName { get; init; } = string.Empty;
        public string ClientTaxId { get; init; } = string.Empty;
        public string ClientAddress { get; init; } = string.Empty;
        public int ClientId { get; init; }
        public int InvoiceKind { get; init; }
        public int SalespersonId { get; init; }
        public decimal Total { get; init; }
        public decimal ReturnedTotal { get; init; }
        public decimal Balance { get; init; }
        public int Branch { get; init; }
        public int Warehouse { get; init; }
        public int Currency { get; init; }
        public decimal ExchangeRate { get; init; }
        public int Faccer { get; init; }
        public string Numnif { get; init; } = string.Empty;
        public string CashRegister { get; init; } = string.Empty;
        public decimal SpecialTaxable { get; init; }
        public int IsCanceled { get; init; }
    }

    internal sealed record InvoiceLineRow
    {
        public int Order { get; init; }
        public int ProductId { get; init; }
        public int UnitId { get; init; }
        public string Description { get; init; } = string.Empty;
        public string Unit { get; init; } = string.Empty;
        public decimal SoldQuantity { get; init; }
        public decimal ReturnedQuantity { get; init; }
        public decimal UnitPrice { get; init; }
        public decimal Discount { get; init; }
        public decimal Tax { get; init; }
        public decimal TaxableBase { get; init; }
        public decimal Cost { get; init; }
        public int Taxable { get; init; }
        public decimal Content { get; init; }
        public decimal UnitContent { get; init; }
        public decimal TaxRate { get; init; }
    }

    internal sealed record ReturnLineAmounts(
        InvoiceLineRow Source,
        decimal Quantity,
        decimal Discount,
        decimal Subtotal,
        decimal Tax,
        decimal Cost);

    internal sealed record ReturnTotals(
        decimal Subtotal,
        decimal Tax,
        decimal Total,
        decimal Taxable,
        decimal Exempt,
        decimal Cost,
        IReadOnlyList<ReturnLineAmounts> Lines);

    private sealed record LegacyProcedureResult
    {
        public string? Retorno { get; init; }
        public string? CErrorMessage { get; init; }
    }

    private sealed record SavedReturnRow
    {
        public string Ncf { get; init; } = string.Empty;
        public decimal Total { get; init; }
        public decimal Tax { get; init; }
    }
}
