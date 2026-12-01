using System.Data;
using System.Data.Common;
using Dapper;
using DukeERP.Application.Modules.Invoices;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Invoices;

public sealed partial class InvoiceService
{
    // Reutiliza el procedimiento ya utilizado por la web, sin modificar objetos SQL.
    // Venlub=0 y Prefactura=0 distinguen la venta general de una venta de taller.
    public Task<Result<InvoiceCreatedDto>> CreateGeneralAsync(
        CreateGeneralInvoiceCommand command,
        CancellationToken cancellationToken = default) =>
        CreateGeneralCoreAsync(command, null, cancellationToken);

    // source: cotización/pedido de origen. El mismo procedimiento lo marca (Numcot/Numped) en su transacción.
    private async Task<Result<InvoiceCreatedDto>> CreateGeneralCoreAsync(
        CreateGeneralInvoiceCommand command,
        InvoiceSourceReference? source,
        CancellationToken cancellationToken)
    {
        var error = ValidateGeneralCommand(command);
        if (error is not null) return Result<InvoiceCreatedDto>.Failure(error);
        var context = _contextAccessor.GetContext();
        if (!context.IsSuccess || context.Value is null) return Result<InvoiceCreatedDto>.Failure(context.Error);
        if (!int.TryParse(context.Value.Usuario, out var userId) || userId <= 0
            || !int.TryParse(context.Value.Sucursal, out var branch) || branch is <= 0 or > short.MaxValue)
        {
            return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.InvalidOperator);
        }

        const string lockResource = "DukeERP:invdbfprefactura:write";
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await SqlApplicationLock.AcquireSessionAsync(connection, lockResource, cancellationToken);
        var confirmed = false;
        var sourceLocked = false;
        try
        {
            if (source is not null)
            {
                await SqlApplicationLock.AcquireSessionAsync(connection, source.LockResource, cancellationToken);
                sourceLocked = true;
                var sourceError = await ValidateSourceStateAsync(connection, source, command.CustomerId, cancellationToken);
                if (sourceError is not null) return Result<InvoiceCreatedDto>.Failure(sourceError);
            }

            var customer = await connection.QuerySingleOrDefaultAsync<GeneralCustomerRow>(new CommandDefinition(
                """
                SELECT codcli AS Id, LTRIM(RTRIM(nomcli)) AS Name, LTRIM(RTRIM(rnccli)) AS TaxId,
                    LTRIM(RTRIM(dircli)) AS Address, LTRIM(RTRIM(telcli)) AS Phone,
                    CAST(CASE WHEN noitbi = 1 THEN 1 ELSE 0 END AS bit) AS TaxExempt,
                    limcre AS CreditLimit, balcli AS Balance
                FROM Duke_Comun.dbo.cxcdbfclientes
                WHERE codcli = @CustomerId AND nulo = 0;
                """, new { command.CustomerId }, cancellationToken: cancellationToken));
            if (customer is null) return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.InvalidReference);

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
            if (command.Lines.Any(line => line.Quantity > products[line.ProductId].Stock))
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.InsufficientStock);
            }

            var calculated = command.Lines.Select((line, index) => CalculateGeneralLine(
                line, products[line.ProductId], customer.TaxExempt, command.NcfType, index + 1)).ToArray();
            var subtotal = calculated.Sum(line => line.TaxableBase);
            var discount = calculated.Sum(line => line.Discount);
            var tax = calculated.Sum(line => line.Tax);
            var total = Round(subtotal - discount + tax);
            if (total is <= 0 or > 999999999999.99m) return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.InvalidTotal);
            var creditError = ValidateGeneralCredit(command, total, customer.CreditLimit, customer.Balance);
            if (creditError is not null) return Result<InvoiceCreatedDto>.Failure(creditError);

            var rnc = NormalizeRncValue(command.Rnc ?? customer.TaxId);
            if (command.NcfType.Length > 0)
            {
                var resolved = await ResolveAndValidateRncAsync(connection, command.NcfType, rnc, total, cancellationToken);
                if (resolved.Error is not null) return Result<InvoiceCreatedDto>.Failure(resolved.Error);
                rnc = resolved.Rnc;
            }

            var today = DateTime.Now.Date;
            var cash = command.Payments.Where(payment => payment.Method == "Efectivo").Sum(payment => payment.Amount);
            var card = command.Payments.Where(payment => payment.Method == "Tarjeta").Sum(payment => payment.Amount);
            var check = command.Payments.Where(payment => payment.Method == "Cheque").Sum(payment => payment.Amount);
            var xmlCommand = new CreateInvoiceCommand
            {
                NcfType = command.NcfType, InvoiceKind = command.InvoiceKind,
                SalespersonId = command.SalespersonId, DueDate = command.DueDate, Payments = command.Payments
            };
            var header = new PreInvoiceHeaderRow(0, customer.Name, rnc, customer.Id, total, discount, tax,
                subtotal, command.Comment.Trim(), string.Empty, string.Empty, 0, null, 0, 0, 0, true);
            var rows = calculated.Select(line => new PreInvoiceDetailRow(line.ProductId, line.Quantity, line.UnitPrice,
                line.Discount, line.UnitId, line.Tax, line.Cost, line.TaxableBase, line.Order, line.DiscountPercent,
                line.IsTaxable, line.Description, 1m)).ToArray();
            var xml = BuildDetalleXml(new InvoiceXmlContext(xmlCommand, header, rows, rnc, salesperson,
                new ClientRow(customer.Address, customer.Phone), branch, userId,
                calculated.Where(line => line.IsTaxable == 1).Sum(line => line.TaxableBase - line.Discount),
                calculated.Where(line => line.IsTaxable == 0).Sum(line => line.TaxableBase - line.Discount),
                calculated.Sum(line => line.Cost), cash, card, check, today,
                command.InvoiceKind == 1 ? command.DueDate!.Value.Date : today, IsWorkshop: false));
            xml.Element("Tiecam")!.Value = "1900-01-01";
            xml.Element("Referencia_proceso")!.Value = "WEBGEN";
            if (source is not null) xml.Element(source.XmlNode)!.Value = source.Number;
            var parameters = new DynamicParameters();
            parameters.Add("cDetalle_xml", xml.ToString(), DbType.Xml);
            var result = (await connection.QueryAsync<LegacyProcResult>(new CommandDefinition(
                "dbo.pa_inv_ventas_villa_lubri", parameters, commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken))).FirstOrDefault();
            var number = result?.Retorno?.Trim();
            if (string.IsNullOrWhiteSpace(number) || number == "0")
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.ProcedureFailed(DescribeProcedureFailure(result)));
            }
            confirmed = true;

            // El procedimiento ya confirmó su transacción. Nunca presentar un fallo de relectura
            // como si la factura no existiese: conservar el número para consulta, sin reintentar.
            var created = new InvoiceCreatedDto
            {
                Number = number, Total = total, CreditAmount = command.InvoiceKind == 1 ? total : 0m,
                PaidAmount = command.InvoiceKind == 0 ? total : 0m, DetailsPending = true
            };
            try
            {
                var fiscal = await connection.QuerySingleOrDefaultAsync<InvoiceHeaderRow>(new CommandDefinition(
                    "SELECT LTRIM(RTRIM(ncffac)) AS Ncf, fec_ven_ncf AS NcfDueDate FROM dbo.invdbfventas WHERE numfac = @Number;",
                    new { Number = number }, cancellationToken: cancellationToken));
                if (fiscal is not null)
                {
                    created = created with
                    {
                        Ncf = fiscal.Ncf, DetailsPending = false,
                        NcfDueDate = string.IsNullOrEmpty(fiscal.Ncf) || fiscal.NcfDueDate.Year <= 1900 ? null : fiscal.NcfDueDate
                    };
                }
            }
            catch (Exception ex) when (ex is DbException or OperationCanceledException or InvalidOperationException)
            {
                // La respuesta conserva el número confirmado por el procedimiento.
            }

            return Result<InvoiceCreatedDto>.Success(created);
        }
        finally
        {
            try
            {
                if (sourceLocked) await SqlApplicationLock.ReleaseSessionAsync(connection, source!.LockResource, CancellationToken.None);
                await SqlApplicationLock.ReleaseSessionAsync(connection, lockResource, CancellationToken.None);
            }
            catch (Exception ex) when (confirmed && (ex is DbException or InvalidOperationException))
            {
                // No ocultar el número confirmado si se perdió la conexión. Su cierre también
                // libera el bloqueo de sesión; no quedan escrituras pendientes de la aplicación.
            }
        }
    }

    internal static Error? ValidateGeneralCommand(CreateGeneralInvoiceCommand command)
    {
        if (command.CustomerId <= 0) return InvoiceErrors.CustomerRequired;
        if (command.NcfType is null || command.NcfType.Length > 0 && !SalesNcfTypes.Contains(command.NcfType)) return InvoiceErrors.NcfTypeInvalid;
        if (command.InvoiceKind is not (0 or 1)) return InvoiceErrors.InvalidInvoiceKind;
        if (command.NcfType == "45" && command.InvoiceKind != 1) return InvoiceErrors.CreditTypeMustBeCredit;
        if (command.SalespersonId <= 0) return InvoiceErrors.SalespersonRequired;
        if (command.InvoiceKind == 1 && command.DueDate is null) return InvoiceErrors.DueDateRequired;
        if (command.Comment is null || command.Comment.Length > 200) return InvoiceErrors.InvalidComment;
        if (command.Rnc?.Length > 15) return InvoiceErrors.RncRequiredForCreditFiscal;
        if (command.Lines is null || command.Lines.Count == 0) return InvoiceErrors.LinesRequired;
        if (command.Lines.Count > 200 || command.Lines.Any(line => line is null || line.ProductId <= 0
            || line.Quantity is <= 0 or > 999999.99m || line.UnitPrice is < 0 or > 99999999.99m
            || line.DiscountPercent is < 0 or > 100)
            || command.Lines.Select(line => line.ProductId).Distinct().Count() != command.Lines.Count) return InvoiceErrors.InvalidLine;
        if (command.Payments is null || command.Payments.Count > 3
            || command.Payments.Any(payment => payment is null || !PaymentMethods.Contains(payment.Method)
                || payment.Amount is < 0 or > 999999999999.99m || Round(payment.Amount) != payment.Amount)
            || command.Payments.Select(payment => payment.Method).Distinct().Count() != command.Payments.Count) return InvoiceErrors.PaymentMethodInvalid;
        if (command.InvoiceKind == 1 && command.Payments.Any(payment => payment.Amount != 0)) return InvoiceErrors.PartialCreditPayment;
        return command.InvoiceKind == 0 && command.Payments.Count == 0 ? InvoiceErrors.PaymentsRequired : null;
    }

    internal static Error? ValidateGeneralCredit(CreateGeneralInvoiceCommand command, decimal total, decimal limit, decimal balance)
    {
        if (command.InvoiceKind == 1)
        {
            return total > Math.Max(0m, Round(limit - balance)) ? InvoiceErrors.InsufficientCredit : null;
        }

        return command.Payments.Sum(payment => payment.Amount) == total ? null : InvoiceErrors.PaymentsDoNotMatchTotal;
    }

    internal static DirectLineResult CalculateGeneralLine(CreateInvoiceLineInput requested, GeneralProductRow product,
        bool customerTaxExempt, string ncfType, int order)
    {
        var gross = Round(requested.Quantity * requested.UnitPrice);
        var priceIncludesTax = product.IsTaxable == 1 && !customerTaxExempt;
        var amount = priceIncludesTax ? Round(gross / (1m + TaxRate)) : gross;
        var discount = Round(amount * requested.DiscountPercent / 100m);
        var discountedGross = Round(gross * (1m - requested.DiscountPercent / 100m));
        var taxable = priceIncludesTax && !IsTaxExemptNcf(ncfType);
        var tax = taxable ? Math.Max(0m, Round(discountedGross - (amount - discount))) : 0m;
        return new DirectLineResult(product.Id, product.Description, product.UnitId, requested.Quantity,
            requested.UnitPrice, requested.DiscountPercent, discount, tax, amount,
            product.Cost * requested.Quantity, taxable ? 1 : 0, order);
    }

    private sealed record GeneralCustomerRow(int Id, string Name, string TaxId, string Address, string Phone,
        bool TaxExempt, decimal CreditLimit, decimal Balance);
    internal sealed record GeneralProductRow(int Id, string Description, int UnitId, int IsTaxable, decimal Cost, decimal Stock);
}
