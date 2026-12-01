using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Modules.Invoices;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Modules.InventoryProcesses;
using DukeERP.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;

namespace DukeERP.Infrastructure.Modules.Invoices;

/// <summary>
/// Programa 7: convertir cotización/pedido en factura y modificar facturas emitidas.
/// Conversión: dbo.pa_inv_ventas_villa_lubri (el SP que usa INVPROVENTAS) con Numcot/Numped; el SP marca el origen.
/// Modificación: dbo.pa_inv_factura con Proceso = MODIFICAR, el único SP con ruta de modificación; se llama tal cual
/// (defectos documentados en specs/migration/facturacion-precios-spec.md).
/// </summary>
public sealed partial class InvoiceService : IInvoiceEditing
{
    private const string InvoiceLockResource = "DukeERP:invdbfprefactura:write";
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public async Task<Result<InvoiceSourceDto>> GetSourceAsync(string type, string number, CancellationToken cancellationToken = default)
    {
        var reference = CreateSourceReference(type, number);
        if (reference.Error is not null) return Result<InvoiceSourceDto>.Failure(reference.Error);
        var source = reference.Value!;
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var headers = (await connection.QueryAsync<SourceHeaderRow>(new CommandDefinition(
            SourceHeaderSql(source.Type), new { source.Number }, cancellationToken: cancellationToken))).AsList();
        if (headers.Count == 0) return Result<InvoiceSourceDto>.Failure(InvoiceEditErrors.SourceNotFound(source.Type, source.Number));
        var header = headers[0];
        var lines = (await connection.QueryAsync<InvoiceDocumentLineDto>(new CommandDefinition(
            SourceLinesSql(source.Type), new { source.Number }, cancellationToken: cancellationToken))).AsList();
        var reason = headers.Count > 1 ? InvoiceEditErrors.DuplicateNumber.Description : SourceBlocker(source, header);
        return Result<InvoiceSourceDto>.Success(new InvoiceSourceDto
        {
            Type = source.Type, Number = header.Number.Trim(), Date = header.Date, CustomerId = header.CustomerId,
            CustomerName = header.CustomerName, SalespersonId = header.SalespersonId, InvoiceKind = header.InvoiceKind == 1 ? 1 : 0,
            Comment = header.Comment, Total = header.Total, IsInvoiceable = reason is null, Reason = reason, Lines = lines
        });
    }

    public async Task<Result<InvoiceCreatedDto>> ConvertAsync(ConvertToInvoiceCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var reference = CreateSourceReference(command.SourceType, command.SourceNumber);
        if (reference.Error is not null) return Result<InvoiceCreatedDto>.Failure(reference.Error);
        if (command.Invoice is null) return Result<InvoiceCreatedDto>.Failure(InvoiceEditErrors.InvoiceRequired);
        return await CreateGeneralCoreAsync(command.Invoice, reference.Value, cancellationToken);
    }

    public async Task<Result<EditableInvoiceDto>> GetEditableAsync(string number, CancellationToken cancellationToken = default)
    {
        if (!IsDocumentNumber(number)) return Result<EditableInvoiceDto>.Failure(InvoiceEditErrors.InvalidNumber);
        number = number.Trim();
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var snapshot = await LoadEditSnapshotAsync(connection, number, cancellationToken);
        if (!snapshot.IsSuccess) return Result<EditableInvoiceDto>.Failure(snapshot.Error);
        var (header, lines, customer, period) = snapshot.Value!;
        var reasons = ModificationBlockers(header, lines, period);
        return Result<EditableInvoiceDto>.Success(new EditableInvoiceDto
        {
            Number = header.Number.Trim(), Date = header.Date, CustomerId = header.CustomerId, CustomerName = header.CustomerName,
            Rnc = header.Rnc, Ncf = header.Ncf, NcfType = NcfTypeFromNumber(header.Ncf), InvoiceKind = header.InvoiceKind,
            SalespersonId = header.SalespersonId, DueDate = header.InvoiceKind == 1 ? header.DueDate : null, Comment = header.Comment,
            Total = header.Total, CustomerTaxExempt = customer.TaxExempt,
            AvailableCredit = Math.Max(0m, Round(customer.CreditLimit - customer.Balance + (header.InvoiceKind == 1 ? header.Total : 0m))),
            IsEditable = reasons.Count == 0, Reasons = reasons,
            Lines = lines.Select(line => new InvoiceDocumentLineDto(line.ProductId, line.Description, line.Unit, line.Taxable,
                line.Stock + line.Quantity, line.Quantity, line.UnitPrice, line.DiscountPercent)).ToArray()
        });
    }

    public async Task<Result<InvoiceCreatedDto>> ModifyAsync(string number, ModifyInvoiceCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!IsDocumentNumber(number)) return Result<InvoiceCreatedDto>.Failure(InvoiceEditErrors.InvalidNumber);
        number = number.Trim();
        var validation = ValidateModifyCommand(command);
        if (validation is not null) return Result<InvoiceCreatedDto>.Failure(validation);
        var context = _contextAccessor.GetContext();
        if (!context.IsSuccess || context.Value is null) return Result<InvoiceCreatedDto>.Failure(context.Error);
        if (!int.TryParse(context.Value.Usuario, out var operatorId) || operatorId <= 0)
            return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.InvalidOperator);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await SqlApplicationLock.AcquireSessionAsync(connection, InvoiceLockResource, cancellationToken);
        var executed = false;
        try
        {
            var snapshot = await LoadEditSnapshotAsync(connection, number, cancellationToken);
            if (!snapshot.IsSuccess) return Result<InvoiceCreatedDto>.Failure(snapshot.Error);
            var (header, original, customer, period) = snapshot.Value!;
            var blockers = ModificationBlockers(header, original, period);
            if (blockers.Count > 0) return Result<InvoiceCreatedDto>.Failure(InvoiceEditErrors.NotEditable(blockers[0]));
            if (header.Total != command.OriginalTotal) return Result<InvoiceCreatedDto>.Failure(InvoiceEditErrors.Changed);
            if (header.InvoiceKind == 1 && command.DueDate!.Value.Date < header.Date.Date)
                return Result<InvoiceCreatedDto>.Failure(InvoiceEditErrors.DueDateBeforeInvoice);

            var salesperson = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
                "SELECT LTRIM(RTRIM(nomemp)) FROM dbo.nomdbfempleados WHERE codemp = @SalespersonId AND nulo = 0;",
                new { command.SalespersonId }, cancellationToken: cancellationToken));
            if (string.IsNullOrWhiteSpace(salesperson)) return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.SalespersonInvalid);

            var productIds = command.Lines.Select(line => line.ProductId).ToArray();
            var products = (await connection.QueryAsync<GeneralProductRow>(new CommandDefinition(
                """
                SELECT codpro AS Id, LTRIM(RTRIM(despro)) AS Description, coduni AS UnitId,
                    itbpro AS IsTaxable, cospro AS Cost, exipro AS Stock
                FROM Duke_Comun.dbo.invdbfproductos
                WHERE codpro IN @ProductIds AND nulo = 0;
                """, new { ProductIds = productIds }, cancellationToken: cancellationToken))).ToDictionary(product => product.Id);
            if (products.Count != productIds.Length) return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.InvalidReference);
            var previous = original.GroupBy(line => line.ProductId).ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity));
            if (command.Lines.Any(line => line.Quantity > products[line.ProductId].Stock + previous.GetValueOrDefault(line.ProductId)))
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.InsufficientStock);

            var ncfType = NcfTypeFromNumber(header.Ncf);
            var calculated = command.Lines.Select((line, index) => CalculateGeneralLine(
                line, products[line.ProductId], customer.TaxExempt, ncfType, index + 1)).ToArray();
            var subtotal = calculated.Sum(line => line.TaxableBase);
            var discount = calculated.Sum(line => line.Discount);
            var tax = calculated.Sum(line => line.Tax);
            var total = Round(subtotal - discount + tax);
            if (total is <= 0 or > 999999999999.99m) return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.InvalidTotal);
            if (header.InvoiceKind == 1)
            {
                // La CxC actual de esta factura se borra y se vuelve a crear por el nuevo total.
                if (total > Math.Max(0m, Round(customer.CreditLimit - customer.Balance + header.Total)))
                    return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.InsufficientCredit);
            }
            else if (command.Payments.Sum(payment => payment.Amount) != total)
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.PaymentsDoNotMatchTotal);
            }

            var xml = BuildModificationXml(header, command, calculated, salesperson, ncfType);
            var parameters = new DynamicParameters();
            parameters.Add("cDetalle_xml", xml.ToString(SaveOptions.DisableFormatting), DbType.Xml);
            parameters.Add("Contabilidad_xml", "<Encabezado />", DbType.Xml);
            var rows = new List<IReadOnlyDictionary<string, object?>>();
            executed = true;
            try
            {
                await ProcedureResultReader.ReadIntoAsync(connection, new CommandDefinition("dbo.pa_inv_factura", parameters,
                    commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken), rows, cancellationToken);
            }
            catch (DbException exception)
            {
                LogModifyFailure(exception.Message, number);
                return Result<InvoiceCreatedDto>.Failure(InvoiceEditErrors.ProcedureFailed);
            }

            var outcome = ClassifyModifyResult(rows, number);
            if (outcome is not null)
            {
                LogModifyFailure(DescribeRows(rows), number);
                return Result<InvoiceCreatedDto>.Failure(outcome);
            }

            var modified = new InvoiceCreatedDto
            {
                Number = number, Ncf = header.Ncf, Total = total, CreditAmount = header.InvoiceKind == 1 ? total : 0m,
                PaidAmount = header.InvoiceKind == 0 ? total : 0m, DetailsPending = true
            };
            try
            {
                var saved = await connection.ExecuteScalarAsync<decimal?>(new CommandDefinition(
                    "SELECT totfac FROM dbo.invdbfventas WHERE numfac = @Number;", new { Number = number }, cancellationToken: cancellationToken));
                modified = modified with { DetailsPending = saved != total };
            }
            catch (Exception ex) when (ex is DbException or OperationCanceledException or InvalidOperationException)
            {
                // El procedimiento ya confirmó la modificación; se informa que el detalle está pendiente de consulta.
            }

            return Result<InvoiceCreatedDto>.Success(modified);
        }
        finally
        {
            try
            {
                await SqlApplicationLock.ReleaseSessionAsync(connection, InvoiceLockResource, CancellationToken.None);
            }
            catch (Exception ex) when (executed && (ex is DbException or InvalidOperationException))
            {
                // El cierre de la conexión libera el bloqueo de sesión.
            }
        }
    }

    internal static Error? ValidateModifyCommand(ModifyInvoiceCommand command)
    {
        if (command.SalespersonId <= 0) return InvoiceErrors.SalespersonRequired;
        if (command.Comment is null || command.Comment.Length > 200) return InvoiceErrors.InvalidComment;
        if (command.Lines is null || command.Lines.Count == 0) return InvoiceErrors.LinesRequired;
        if (command.Lines.Count > 200 || command.Lines.Any(line => line is null || line.ProductId <= 0
            || line.Quantity is <= 0 or > 999999.99m || line.UnitPrice is < 0 or > 99999999.99m
            || line.DiscountPercent is < 0 or > 100
            || Round(line.Quantity) != line.Quantity || Round(line.UnitPrice) != line.UnitPrice || Round(line.DiscountPercent) != line.DiscountPercent)
            || command.Lines.Select(line => line.ProductId).Distinct().Count() != command.Lines.Count) return InvoiceErrors.InvalidLine;
        if (command.Payments is null || command.Payments.Count > 3
            || command.Payments.Any(payment => payment is null || !PaymentMethods.Contains(payment.Method)
                || payment.Amount is < 0 or > 999999999999.99m || Round(payment.Amount) != payment.Amount)
            || command.Payments.Select(payment => payment.Method).Distinct().Count() != command.Payments.Count) return InvoiceErrors.PaymentMethodInvalid;
        return null;
    }

    /// <summary>Motivos por los que una factura no se puede modificar (vacío = editable).</summary>
    internal static IReadOnlyList<string> ModificationBlockers(EditHeaderRow header, IReadOnlyList<EditLineRow> lines, int periodStatus)
    {
        var reasons = new List<string>();
        if (header.Canceled != 0) reasons.Add("La factura está anulada.");
        if (header.Workshop == 1) reasons.Add("Las facturas de taller (prefactura) se gestionan en su propio flujo.");
        if (header.Closed != 0) reasons.Add("La factura ya está incluida en un cuadre de caja.");
        if (!string.IsNullOrWhiteSpace(header.TrackId) || !string.IsNullOrWhiteSpace(header.FiscalStatus))
            reasons.Add("El comprobante electrónico ya fue enviado a la DGII; corríjalo con una nota de crédito.");
        if (header.VoucherNumber != 0 || header.VoucherTotal != 0) reasons.Add("La factura aplicó créditos por devolución (voucher).");
        // Mismas validaciones de dbo.pa_inv_factura (MODIFICAR), comprobadas antes de llamarlo.
        if (lines.Any(line => line.Delivered > 0)) reasons.Add("Esta factura tiene conduces aplicados, no se puede modificar.");
        if (lines.Any(line => line.Returned > 0)) reasons.Add("Esta factura tiene devoluciones aplicadas, no se puede modificar.");
        if (header.PaidRecords > 0) reasons.Add("Esta factura tiene abonos aplicados, no se puede modificar.");
        if (lines.Count == 0) reasons.Add("La factura no tiene detalle.");
        if (lines.GroupBy(line => line.ProductId).Any(group => group.Count() > 1)) reasons.Add("La factura repite productos en varias líneas.");
        if (periodStatus == 1) reasons.Add("El período contable de la factura está cerrado.");
        else if (periodStatus != 0) reasons.Add("La fecha de la factura no pertenece a un período contable registrado.");
        return reasons;
    }

    /// <summary>Tipo de comprobante a partir del NCF guardado (E31… → 31; serie B: B14 → 44, B15 → 45).</summary>
    internal static string NcfTypeFromNumber(string? ncf)
    {
        var value = (ncf ?? string.Empty).Trim().ToUpperInvariant();
        if (value.Length < 3) return string.Empty;
        var code = value.Substring(1, 2);
        return value[0] switch
        {
            'E' => code,
            'B' => code switch { "14" => "44", "15" => "45", "01" => "31", "02" => "32", _ => code },
            _ => string.Empty
        };
    }

    /// <summary>null = éxito confirmado por el SP (Retorno = número); si no, el error a devolver.</summary>
    internal static Error? ClassifyModifyResult(IReadOnlyList<IReadOnlyDictionary<string, object?>> rows, string number)
    {
        if (rows.Any(row => row.ContainsKey("cErrorNumber"))) return InvoiceEditErrors.ProcedureFailed;
        var withReturn = rows.Where(row => row.ContainsKey("Retorno")).ToArray();
        if (withReturn.Length == 1 && string.Equals(ProcedureResultReader.Text(withReturn[0], "Retorno")?.Trim(), number, StringComparison.Ordinal)
            && !withReturn[0].ContainsKey("cErrorMessage"))
        {
            return null;
        }

        var message = withReturn.Select(row => ProcedureResultReader.Text(row, "cErrorMessage")).FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
        return message is null ? InvoiceEditErrors.ProcedureFailed : InvoiceEditErrors.Rejected(message.Replace("Error: ", string.Empty, StringComparison.Ordinal));
    }

    internal static XElement BuildModificationXml(EditHeaderRow header, ModifyInvoiceCommand command,
        IReadOnlyList<DirectLineResult> calculated, string salesperson, string ncfType)
    {
        var subtotal = calculated.Sum(line => line.TaxableBase);
        var discount = calculated.Sum(line => line.Discount);
        var tax = calculated.Sum(line => line.Tax);
        var total = Round(subtotal - discount + tax);
        decimal Paid(string method) => command.Payments.Where(payment => payment.Method == method).Sum(payment => payment.Amount);
        var xmlCommand = new CreateInvoiceCommand
        {
            NcfType = ncfType, InvoiceKind = header.InvoiceKind, SalespersonId = command.SalespersonId,
            DueDate = command.DueDate, Payments = command.Payments
        };
        var preInvoice = new PreInvoiceHeaderRow(0, header.CustomerName, header.Rnc, header.CustomerId, total, discount, tax,
            subtotal, command.Comment.Trim(), string.Empty, string.Empty, 0, null, 0, 0, 0, true);
        var rows = calculated.Select(line => new PreInvoiceDetailRow(line.ProductId, line.Quantity, line.UnitPrice,
            line.Discount, line.UnitId, line.Tax, line.Cost, line.TaxableBase, line.Order, line.DiscountPercent,
            line.IsTaxable, line.Description, 1m)).ToArray();
        var dueDate = header.InvoiceKind == 1 ? command.DueDate!.Value.Date : header.DueDate;
        var xml = BuildDetalleXml(new InvoiceXmlContext(xmlCommand, preInvoice, rows, header.Rnc, salesperson,
            new ClientRow(header.Address, header.Phone), header.Branch, header.UserId,
            calculated.Where(line => line.IsTaxable == 1).Sum(line => line.TaxableBase - line.Discount),
            calculated.Where(line => line.IsTaxable == 0).Sum(line => line.TaxableBase - line.Discount),
            calculated.Sum(line => line.Cost), header.InvoiceKind == 0 ? Paid("Efectivo") : 0m,
            header.InvoiceKind == 0 ? Paid("Tarjeta") : 0m, header.InvoiceKind == 0 ? Paid("Cheque") : 0m,
            header.Date, dueDate, IsWorkshop: false));

        string Money(decimal value) => value.ToString("0.00", Invariant);
        string Stamp(DateTime? value) => value is null || value.Value.Year <= 1900 ? string.Empty : value.Value.ToString("yyyy-MM-ddTHH:mm:ss", Invariant);
        void Set(string name, object value)
        {
            var text = Convert.ToString(value, Invariant) ?? string.Empty;
            var element = xml.Element(name);
            if (element is null) xml.Add(new XElement(name, text));
            else element.Value = text;
        }

        // pa_inv_factura MODIFICAR: no regenera secuencia ni NCF y reescribe estas columnas desde el XML,
        // así que se envían los valores guardados. Tipo_ncf vacío: sus validaciones de RNC sólo aplican al emitir.
        Set("Proceso", "MODIFICAR");
        Set("Numfac", header.Number.Trim());
        Set("Tipo_ncf", string.Empty);
        Set("Codcon", header.ConditionId);
        Set("Codusu", header.UserId);
        Set("Moneda", header.Currency);
        Set("Codalm", header.Warehouse);
        Set("Reffac", header.Reference);
        Set("Tasa", Money(header.Rate));
        Set("Horfac", header.Hour);
        Set("Codtra", header.Transaction);
        Set("Pascos", header.Pascos);
        Set("Numpre", 0);
        Set("Numvou", 0);
        Set("Totvou", Money(0m));
        Set("Faccob", header.Faccob);
        Set("Faccer", header.Closed);
        Set("Factura", header.Factura);
        Set("Codanu", header.Codanu);
        Set("Codrut", header.Route);
        Set("Numorden", header.OrderNumber);
        Set("Numcaj", header.CashRegister);
        Set("Referencia_proceso", header.ProcessReference);
        Set("Fechacobro", Stamp(header.CollectionDate));
        Set("Contraentrega", header.CashOnDelivery);
        Set("Totfle", Money(header.Freight));
        Set("Totret", Money(header.Retention));
        Set("Devuelta", Money(header.Change));
        Set("Totcom", Money(header.Commission));
        Set("Tottra", Money(header.Transfer));
        Set("Totade", Money(header.Advance));
        Set("Medpon", Money(header.Medpon));
        Set("Totdev", Money(header.Returns));
        Set("Numnif", header.Numnif);
        Set("Porley", Money(header.Porley));
        Set("Tototr", Money(header.OtherPayment));
        Set("Tardebito", Money(header.DebitCard));
        Set("Totcar", Money(header.Charges));
        Set("Donacion", Money(header.Donation));
        Set("Propina", Money(header.Tip));
        Set("Totalisrretenido", Money(0m));
        Set("Totalitbisretenido", Money(0m));
        foreach (var detail in xml.Elements("Detalle"))
        {
            detail.Add(new XElement("Montoisrretenido", Money(0m)), new XElement("Montoitbisretenido", Money(0m)));
        }

        return xml;
    }

    private static async Task<Result<EditSnapshot>> LoadEditSnapshotAsync(DbConnection connection, string number, CancellationToken cancellationToken)
    {
        var headers = (await connection.QueryAsync<EditHeaderRow>(new CommandDefinition(EditHeaderSql, new { Number = number },
            cancellationToken: cancellationToken))).AsList();
        if (headers.Count == 0) return Result<EditSnapshot>.Failure(InvoiceErrors.NotFound(number));
        if (headers.Count > 1) return Result<EditSnapshot>.Failure(InvoiceEditErrors.DuplicateNumber);
        var header = headers[0];
        var lines = (await connection.QueryAsync<EditLineRow>(new CommandDefinition(EditLinesSql, new { Number = number },
            cancellationToken: cancellationToken))).AsList();
        var customer = await connection.QuerySingleOrDefaultAsync<EditCustomerRow>(new CommandDefinition(
            """
            SELECT CAST(CASE WHEN noitbi = 1 THEN 1 ELSE 0 END AS bit) AS TaxExempt, limcre AS CreditLimit, balcli AS Balance
            FROM Duke_Comun.dbo.cxcdbfclientes WHERE codcli = @CustomerId;
            """, new { header.CustomerId }, cancellationToken: cancellationToken)) ?? new EditCustomerRow(false, 0m, 0m);
        var period = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
            "SELECT CONVERT(int, dbo.fun_gen_obtener_estatus_periodo_contable(@Date));", new { Date = header.Date.Date },
            cancellationToken: cancellationToken)) ?? -1;
        return Result<EditSnapshot>.Success(new EditSnapshot(header, lines, customer, period));
    }

    private static async Task<Error?> ValidateSourceStateAsync(DbConnection connection, InvoiceSourceReference source, int customerId,
        CancellationToken cancellationToken)
    {
        var headers = (await connection.QueryAsync<SourceHeaderRow>(new CommandDefinition(
            SourceHeaderSql(source.Type), new { source.Number }, cancellationToken: cancellationToken))).AsList();
        if (headers.Count == 0) return InvoiceEditErrors.SourceNotFound(source.Type, source.Number);
        if (headers.Count > 1) return InvoiceEditErrors.DuplicateNumber;
        var blocker = SourceBlocker(source, headers[0]);
        if (blocker is not null) return InvoiceEditErrors.SourceNotInvoiceable(blocker);
        return headers[0].CustomerId == customerId ? null : InvoiceEditErrors.SourceCustomerMismatch;
    }

    internal static string? SourceBlocker(InvoiceSourceReference source, SourceHeaderRow header)
    {
        var label = source.Type == InvoiceSourceTypes.Quote ? "La cotización" : "El pedido";
        if (header.Canceled != 0) return $"{label} {source.Number} está anulad{(source.Type == InvoiceSourceTypes.Quote ? "a" : "o")}.";
        return string.IsNullOrWhiteSpace(header.InvoiceNumber)
            ? null
            : $"{label} {source.Number} ya fue facturad{(source.Type == InvoiceSourceTypes.Quote ? "a" : "o")} ({header.InvoiceNumber.Trim()}).";
    }

    private static (InvoiceSourceReference? Value, Error? Error) CreateSourceReference(string? type, string? number)
    {
        var normalized = (type ?? string.Empty).Trim().ToLowerInvariant();
        if (!InvoiceSourceTypes.IsValid(normalized)) return (null, InvoiceEditErrors.InvalidSourceType);
        return IsDocumentNumber(number) ? (new InvoiceSourceReference(normalized, number!.Trim()), null) : (null, InvoiceEditErrors.InvalidNumber);
    }

    private static bool IsDocumentNumber(string? number) =>
        !string.IsNullOrWhiteSpace(number) && number.Trim().Length <= 10 && number.Trim().All(char.IsLetterOrDigit);

    private static string SourceHeaderSql(string type) => type == InvoiceSourceTypes.Quote
        ? """
          SELECT numcot AS Number, feccot AS Date, codcli AS CustomerId, LTRIM(RTRIM(nomcli)) AS CustomerName, codven AS SalespersonId,
              tipcot AS InvoiceKind, LTRIM(RTRIM(comcot)) AS Comment, totcot AS Total, nulo AS Canceled,
              LTRIM(RTRIM(ISNULL(numfac, ''))) AS InvoiceNumber
          FROM dbo.invdbfcotizaciones WHERE numcot = @Number;
          """
        : """
          SELECT numped AS Number, fecped AS Date, codcli AS CustomerId, LTRIM(RTRIM(nomcli)) AS CustomerName, codven AS SalespersonId,
              tipped AS InvoiceKind, LTRIM(RTRIM(comped)) AS Comment, totped AS Total, nulo AS Canceled,
              LTRIM(RTRIM(ISNULL(estped, ''))) AS InvoiceNumber
          FROM dbo.invdbfpedidos WHERE numped = @Number;
          """;

    private static string SourceLinesSql(string type)
    {
        var (table, key) = type == InvoiceSourceTypes.Quote ? ("dbo.invdbfdetcotizaciones", "numcot") : ("dbo.invdbfdetpedidos", "numped");
        return $"""
            SELECT d.codpro AS ProductId, LTRIM(RTRIM(ISNULL(p.despro, N''))) AS Description, LTRIM(RTRIM(ISNULL(u.abruni, N''))) AS Unit,
                CAST(CASE WHEN p.itbpro = 1 THEN 1 ELSE 0 END AS bit) AS Taxable, CONVERT(decimal(18,2), ISNULL(p.exipro, 0)) AS Stock,
                CONVERT(decimal(18,2), d.canven) AS Quantity, CONVERT(decimal(18,2), d.preven) AS UnitPrice,
                CONVERT(decimal(18,2), d.pordes) AS DiscountPercent
            FROM {table} AS d
            LEFT JOIN Duke_Comun.dbo.InvdbfProductos AS p ON p.codpro = d.codpro
            LEFT JOIN Duke_Comun.dbo.invdbfunidades AS u ON u.coduni = d.coduni
            WHERE d.{key} = @Number
            ORDER BY d.numord;
            """;
    }

    private const string EditHeaderSql = """
        SELECT v.numfac AS Number, v.fecfac AS Date, v.codcli AS CustomerId, LTRIM(RTRIM(v.nomcli)) AS CustomerName,
            LTRIM(RTRIM(v.rnccli)) AS Rnc, LTRIM(RTRIM(v.ncffac)) AS Ncf, v.tipfac AS InvoiceKind, v.codcon AS ConditionId,
            v.codven AS SalespersonId, v.venfac AS DueDate, LTRIM(RTRIM(v.comfac)) AS Comment, v.totfac AS Total,
            v.nulo AS Canceled, ISNULL(v.venlub, 0) AS Workshop, ISNULL(v.faccer, 0) AS Closed,
            LTRIM(RTRIM(ISNULL(v.encf_trackid, ''))) AS TrackId, LTRIM(RTRIM(ISNULL(v.encf_estatus, ''))) AS FiscalStatus,
            v.numvou AS VoucherNumber, v.totvou AS VoucherTotal, v.codusu AS UserId, ISNULL(v.sucursal, 1) AS Branch,
            ISNULL(v.moneda, 1) AS Currency, ISNULL(v.codalm, 1) AS Warehouse, LTRIM(RTRIM(v.reffac)) AS Reference,
            CONVERT(decimal(18,2), ISNULL(v.Tasa, 1)) AS Rate, LTRIM(RTRIM(v.horfac)) AS Hour, LTRIM(RTRIM(v.codtra)) AS [Transaction],
            LTRIM(RTRIM(ISNULL(v.pascos, ''))) AS Pascos, v.faccob AS Faccob, ISNULL(v.factura, 0) AS Factura,
            ISNULL(v.codanu, 0) AS Codanu, ISNULL(v.codrut, 0) AS Route, LTRIM(RTRIM(ISNULL(v.numorden, ''))) AS OrderNumber,
            LTRIM(RTRIM(ISNULL(v.Numcaj, ''))) AS CashRegister, LTRIM(RTRIM(ISNULL(v.referencia_proceso, ''))) AS ProcessReference,
            v.fechacobro AS CollectionDate, ISNULL(v.contraentrega, 0) AS CashOnDelivery, v.totfle AS Freight,
            ISNULL(v.totret, 0) AS Retention, ISNULL(v.devuelta, 0) AS Change, ISNULL(v.totcom, 0) AS Commission,
            ISNULL(v.tottra, 0) AS Transfer, v.totade AS Advance, v.medpon AS Medpon, v.totdev AS Returns,
            LTRIM(RTRIM(ISNULL(v.Numnif, ''))) AS Numnif, ISNULL(v.Porley, 0) AS Porley, ISNULL(v.Tototr, 0) AS OtherPayment,
            ISNULL(v.Tardebito, 0) AS DebitCard, ISNULL(v.Totcar, 0) AS Charges, ISNULL(v.Donacion, 0) AS Donation,
            ISNULL(v.Propina, 0) AS Tip, LTRIM(RTRIM(ISNULL(v.dircli, ''))) AS Address, LTRIM(RTRIM(v.telcli)) AS Phone,
            (SELECT COUNT(1) FROM dbo.cxcdbfregistros AS r WHERE r.numreg = v.numfac AND r.balreg <> r.totreg) AS PaidRecords
        FROM dbo.invdbfventas AS v
        WHERE v.numfac = @Number;
        """;

    private const string EditLinesSql = """
        SELECT d.codpro AS ProductId, LTRIM(RTRIM(d.despro)) AS Description, LTRIM(RTRIM(ISNULL(u.abruni, N''))) AS Unit,
            CAST(CASE WHEN p.itbpro = 1 THEN 1 ELSE 0 END AS bit) AS Taxable, CONVERT(decimal(18,2), ISNULL(p.exipro, 0)) AS Stock,
            CONVERT(decimal(18,2), d.canven) AS Quantity, CONVERT(decimal(18,2), d.preven) AS UnitPrice,
            CONVERT(decimal(18,2), d.pordes) AS DiscountPercent, ISNULL(d.cancon, 0) AS Delivered, ISNULL(d.candev, 0) AS Returned
        FROM dbo.invdbfdetventas AS d
        LEFT JOIN Duke_Comun.dbo.InvdbfProductos AS p ON p.codpro = d.codpro
        LEFT JOIN Duke_Comun.dbo.invdbfunidades AS u ON u.coduni = d.coduni
        WHERE d.numfac = @Number
        ORDER BY d.numord;
        """;

    private static string DescribeRows(IReadOnlyList<IReadOnlyDictionary<string, object?>> rows) =>
        string.Join(" | ", rows.Select(row => string.Join(", ", row.Select(pair => $"{pair.Key}={pair.Value}"))));

    private void LogModifyFailure(string detail, string number)
    {
        if (_logger is not null) LogInvoiceModifyFailed(_logger, number, detail);
    }

    [LoggerMessage(4103, LogLevel.Warning, "dbo.pa_inv_factura MODIFICAR did not confirm invoice {Number}: {Detail}")]
    private static partial void LogInvoiceModifyFailed(ILogger logger, string number, string detail);

    internal sealed record InvoiceSourceReference(string Type, string Number)
    {
        public string LockResource => Type == InvoiceSourceTypes.Quote ? "DukeERP:invdbfcotizaciones:write" : "DukeERP:invdbfpedidos:write";
        public string XmlNode => Type == InvoiceSourceTypes.Quote ? "Numcot" : "Numped";
    }

    internal sealed record SourceHeaderRow(string Number, DateTime Date, int CustomerId, string CustomerName, int SalespersonId,
        int InvoiceKind, string Comment, decimal Total, int Canceled, string InvoiceNumber);

    internal sealed record EditHeaderRow
    {
        public string Number { get; init; } = string.Empty;
        public DateTime Date { get; init; }
        public int CustomerId { get; init; }
        public string CustomerName { get; init; } = string.Empty;
        public string Rnc { get; init; } = string.Empty;
        public string Ncf { get; init; } = string.Empty;
        public int InvoiceKind { get; init; }
        public int ConditionId { get; init; }
        public int SalespersonId { get; init; }
        public DateTime DueDate { get; init; }
        public string Comment { get; init; } = string.Empty;
        public decimal Total { get; init; }
        public int Canceled { get; init; }
        public int Workshop { get; init; }
        public int Closed { get; init; }
        public string TrackId { get; init; } = string.Empty;
        public string FiscalStatus { get; init; } = string.Empty;
        public int VoucherNumber { get; init; }
        public decimal VoucherTotal { get; init; }
        public int UserId { get; init; }
        public int Branch { get; init; } = 1;
        public int Currency { get; init; } = 1;
        public int Warehouse { get; init; } = 1;
        public string Reference { get; init; } = string.Empty;
        public decimal Rate { get; init; } = 1m;
        public string Hour { get; init; } = string.Empty;
        public string Transaction { get; init; } = string.Empty;
        public string Pascos { get; init; } = string.Empty;
        public int Faccob { get; init; }
        public int Factura { get; init; }
        public int Codanu { get; init; }
        public int Route { get; init; }
        public string OrderNumber { get; init; } = string.Empty;
        public string CashRegister { get; init; } = string.Empty;
        public string ProcessReference { get; init; } = string.Empty;
        public DateTime? CollectionDate { get; init; }
        public int CashOnDelivery { get; init; }
        public decimal Freight { get; init; }
        public decimal Retention { get; init; }
        public decimal Change { get; init; }
        public decimal Commission { get; init; }
        public decimal Transfer { get; init; }
        public decimal Advance { get; init; }
        public decimal Medpon { get; init; }
        public decimal Returns { get; init; }
        public string Numnif { get; init; } = string.Empty;
        public decimal Porley { get; init; }
        public decimal OtherPayment { get; init; }
        public decimal DebitCard { get; init; }
        public decimal Charges { get; init; }
        public decimal Donation { get; init; }
        public decimal Tip { get; init; }
        public string Address { get; init; } = string.Empty;
        public string Phone { get; init; } = string.Empty;
        public int PaidRecords { get; init; }
    }

    internal sealed record EditLineRow
    {
        public int ProductId { get; init; }
        public string Description { get; init; } = string.Empty;
        public string Unit { get; init; } = string.Empty;
        public bool Taxable { get; init; }
        public decimal Stock { get; init; }
        public decimal Quantity { get; init; }
        public decimal UnitPrice { get; init; }
        public decimal DiscountPercent { get; init; }
        public decimal Delivered { get; init; }
        public decimal Returned { get; init; }
    }

    internal sealed record EditCustomerRow(bool TaxExempt, decimal CreditLimit, decimal Balance);

    private sealed record EditSnapshot(EditHeaderRow Header, IReadOnlyList<EditLineRow> Lines, EditCustomerRow Customer, int Period);
}
