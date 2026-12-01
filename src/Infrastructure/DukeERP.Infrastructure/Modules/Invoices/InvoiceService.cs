using System.Data;
using System.Globalization;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Invoices;
using DukeERP.Application.Modules.Platform;
using DukeERP.Application.Modules.PreInvoices;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;

namespace DukeERP.Infrastructure.Modules.Invoices;

/// <summary>
/// Convierte una pre-factura de taller (dbo.invdbfprefactura) en una factura fiscal invocando
/// el procedimiento legacy dbo.pa_inv_ventas_villa_lubri, que es el único proceso del sistema
/// legacy que lee y marca esa tabla. El procedimiento no aborta ante datos inválidos (sus
/// validaciones internas están deshabilitadas), así que este servicio valida todo antes de
/// invocarlo: el proc genera el número de factura, el e-NCF, rebaja inventario, registra CxC
/// si aplica y marca la pre-factura como facturada, todo en una sola transacción.
/// </summary>
public sealed partial class InvoiceService : IInvoiceService
{
    private const int ProvisionalCustomerId = 1;
    private static readonly HashSet<string> SalesNcfTypes = new(StringComparer.Ordinal) { "31", "32", "44", "45", "46", "47" };
    private static readonly HashSet<string> PaymentMethods = new(StringComparer.Ordinal) { "Efectivo", "Tarjeta", "Cheque" };
    private const decimal TaxRate = 0.18m;

    private readonly ISqlConnectionFactory _connectionFactory;
    private readonly IOperationalContextAccessor _contextAccessor;
    private readonly ILogger<InvoiceService>? _logger;

    public InvoiceService(
        ISqlConnectionFactory connectionFactory,
        IOperationalContextAccessor contextAccessor,
        ILogger<InvoiceService>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        ArgumentNullException.ThrowIfNull(contextAccessor);
        _connectionFactory = connectionFactory;
        _contextAccessor = contextAccessor;
        _logger = logger;
    }

    public async Task<Result<InvoiceCreatedDto>> CreateFromPreInvoiceAsync(
        CreateInvoiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateCommand(command);
        if (validationError is not null)
        {
            return Result<InvoiceCreatedDto>.Failure(validationError);
        }

        var contextResult = _contextAccessor.GetContext();
        if (!contextResult.IsSuccess || contextResult.Value is null)
        {
            return Result<InvoiceCreatedDto>.Failure(contextResult.Error);
        }

        var userId = ParseIntOrDefault(contextResult.Value.Usuario, 0);
        var branch = ParseIntOrDefault(contextResult.Value.Sucursal, 1);

        const string lockResource = "DukeERP:invdbfprefactura:write";
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        // Sin transacción .NET ambiente a propósito: dbo.pa_inv_ventas_villa_lubri maneja su propia
        // transacción internamente (BEGIN/COMMIT/ROLLBACK). Envolverlo en una transacción .NET propia
        // rompe con "Transaction count after EXECUTE..." en cuanto el proc hace un ROLLBACK interno
        // (ROLLBACK ignora el anidamiento y deshace también la transacción externa). El lock de
        // aplicación pasa a ser de sesión (no de transacción) para seguir serializando concurrencia
        // sin depender de una transacción. Mismo patrón que FiscalCloseWriter/JournalEntryWriter.
        await SqlApplicationLock.AcquireSessionAsync(connection, lockResource, cancellationToken);
        try
        {
            var stateError = await ValidatePreInvoiceStateAsync(connection, command.PreInvoiceNumber, false, cancellationToken);
            if (stateError is not null) return Result<InvoiceCreatedDto>.Failure(stateError);

            var header = await connection.QuerySingleOrDefaultAsync<PreInvoiceHeaderRow>(new CommandDefinition(
                """
                SELECT TOP (1)
                    numfac AS Number,
                    LTRIM(RTRIM(nomcli)) AS ClientName,
                    LTRIM(RTRIM(rnccli)) AS ClientTaxId,
                    codcli AS ClientId,
                    totfac AS Total,
                    totdes AS Discount,
                    totitb AS Tax,
                    subtot AS Subtotal,
                    LTRIM(RTRIM(comfac)) AS Comment,
                    LTRIM(RTRIM(numpla)) AS Plate,
                    LTRIM(RTRIM(desveh)) AS VehicleDescription,
                    CASE WHEN LTRIM(RTRIM(kmscam)) <> '' AND LTRIM(RTRIM(kmscam)) NOT LIKE '%[^0-9]%'
                         THEN CONVERT(decimal(10, 0), LTRIM(RTRIM(kmscam))) ELSE 0 END AS NextChangeMileage,
                    NULLIF(tiecam, CONVERT(datetime, '19000101', 112)) AS NextChangeDate,
                    emp001 AS Employee1Id, emp002 AS Employee2Id, emp003 AS Employee3Id,
                    CASE WHEN nulo = 0 AND LTRIM(RTRIM(factura)) = ''
                         THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS IsEditable
                FROM dbo.invdbfprefactura
                WHERE numfac = @Number;
                """,
                new { Number = command.PreInvoiceNumber },
                cancellationToken: cancellationToken));

            if (header is null)
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.PreInvoiceNotFound(command.PreInvoiceNumber));
            }

            if (!header.IsEditable)
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.PreInvoiceNotEditable(command.PreInvoiceNumber));
            }

            var salespersonName = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
                "SELECT LTRIM(RTRIM(nomemp)) FROM dbo.nomdbfempleados WHERE codemp = @SalespersonId AND nulo = 0;",
                new { command.SalespersonId },
                cancellationToken: cancellationToken));

            if (string.IsNullOrWhiteSpace(salespersonName))
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.SalespersonInvalid);
            }

            var invoiceCustomer = await connection.QuerySingleOrDefaultAsync<InvoiceCustomerRow>(new CommandDefinition(
                """
                SELECT TOP (1)
                    codcli AS ClientId,
                    LTRIM(RTRIM(nomcli)) AS ClientName,
                    LTRIM(RTRIM(rnccli)) AS ClientTaxId,
                    LTRIM(RTRIM(dircli)) AS ClientAddress,
                    LTRIM(RTRIM(telcli)) AS ClientPhone
                FROM Duke_Comun.dbo.cxcdbfclientes
                WHERE codcli = @ClientId AND nulo = 0;
                """,
                new { ClientId = command.CustomerId is > 0 ? command.CustomerId.Value : header.ClientId },
                cancellationToken: cancellationToken));

            if (invoiceCustomer is null)
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.InvalidReference);
            }

            if (command.InvoiceKind == 1 && invoiceCustomer.ClientId == ProvisionalCustomerId)
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.ProvisionalCustomerCredit);
            }

            header = header with
            {
                ClientId = invoiceCustomer.ClientId,
                ClientName = invoiceCustomer.ClientName,
                ClientTaxId = invoiceCustomer.ClientTaxId
            };
            var client = new ClientRow(invoiceCustomer.ClientAddress, invoiceCustomer.ClientPhone);

            var lines = (await connection.QueryAsync<PreInvoiceDetailRow>(new CommandDefinition(
                """
                SELECT
                    codpro AS ProductId, canven AS Quantity, preven AS UnitPrice, mondes AS Discount,
                    coduni AS UnitId, monitb AS Tax, moncos AS Cost, monimp AS TaxableBase,
                    numord AS [Order], pordes AS DiscountPercent, itbpro AS IsTaxable,
                    LTRIM(RTRIM(despro)) AS Description, contenido AS Content
                FROM dbo.invdbfdetprefactura
                WHERE numfac = @Number
                ORDER BY numord;
                """,
                new { Number = command.PreInvoiceNumber },
                cancellationToken: cancellationToken))).AsList();

            if (lines.Count == 0)
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.PreInvoiceNotFound(command.PreInvoiceNumber));
            }

            if (IsTaxExemptNcf(command.NcfType))
            {
                lines = lines.Select(line => line with
                {
                    Tax = 0m,
                    IsTaxable = 0
                }).ToList();
                header = header with
                {
                    Total = header.Total - header.Tax,
                    Tax = 0m
                };
            }

            var creditAccount = await GetCreditAccountAsync(connection, header.ClientId, cancellationToken);
            var creditSplit = CalculateCreditSplit(command.InvoiceKind, header.Total, creditAccount);
            var paymentsTotalForInvoice = command.Payments.Sum(payment => payment.Amount);
            if (Round(paymentsTotalForInvoice) != Round(creditSplit.PaymentDue))
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.PaymentsDoNotMatchTotal);
            }

            var (rncError, normalizedRnc) = await ResolveAndValidateRncAsync(
                connection, command.NcfType, header.ClientTaxId, header.Total, cancellationToken);
            if (rncError is not null)
            {
                return Result<InvoiceCreatedDto>.Failure(rncError);
            }

            var totalGravado = lines.Where(line => line.IsTaxable == 1).Sum(line => line.TaxableBase);
            var totalExento = lines.Where(line => line.IsTaxable != 1).Sum(line => line.TaxableBase);
            var totalCosto = lines.Sum(line => line.Cost);
            var cashAmount = command.Payments.Where(p => p.Method == "Efectivo").Sum(p => p.Amount);
            var cardAmount = command.Payments.Where(p => p.Method == "Tarjeta").Sum(p => p.Amount);
            var checkAmount = command.Payments.Where(p => p.Method == "Cheque").Sum(p => p.Amount);

            var today = DateTime.Now.Date;
            var dueDate = command.InvoiceKind == 1 ? command.DueDate ?? today : today;

            var detalleXml = BuildDetalleXml(new InvoiceXmlContext(
                command, header, lines, normalizedRnc, salespersonName!, client, branch, userId,
                totalGravado, totalExento, totalCosto, cashAmount, cardAmount, checkAmount, today, dueDate));

            var parameters = new DynamicParameters();
            parameters.Add("cDetalle_xml", detalleXml.ToString(), DbType.Xml);

            var storedProcedure = new CommandDefinition(
                "dbo.pa_inv_ventas_villa_lubri",
                parameters,
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken);

            var resultRows = (await connection.QueryAsync<LegacyProcResult>(storedProcedure)).ToList();
            var procResult = resultRows.FirstOrDefault();
            var invoiceNumber = procResult?.Retorno?.Trim();

            if (string.IsNullOrWhiteSpace(invoiceNumber) || invoiceNumber == "0")
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.ProcedureFailed(DescribeProcedureFailure(procResult)));
            }

            // A partir de aquí el proc ya hizo COMMIT internamente: la factura, el inventario y la
            // pre-factura marcada ya son definitivos. Si la relectura de abajo fallara, ya no hay nada
            // que revertir (no hay transacción .NET propia); se informa el error pero la factura queda
            // creada y recuperable luego desde el listado de facturas.
            var invoice = await connection.QuerySingleOrDefaultAsync<InvoiceHeaderRow>(new CommandDefinition(
                """
                SELECT TOP (1) LTRIM(RTRIM(ncffac)) AS Ncf, fec_ven_ncf AS NcfDueDate
                FROM dbo.invdbfventas
                WHERE numfac = @Number;
                """,
                new { Number = invoiceNumber },
                cancellationToken: cancellationToken));

            if (invoice is null)
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.ProcedureFailed(
                    "La factura se generó pero no se pudo recuperar su detalle."));
            }

            var ownerAssignmentPending = await TryAssignProvisionalVehicleOwnerAsync(
                connection, header.Plate, invoiceCustomer.ClientId, command.CustomerId is > 0, cancellationToken);

            return Result<InvoiceCreatedDto>.Success(new InvoiceCreatedDto
            {
                OwnerAssignmentPending = ownerAssignmentPending,
                Number = invoiceNumber,
                Ncf = invoice.Ncf,
                NcfDueDate = invoice.NcfDueDate,
                Total = header.Total,
                CreditAmount = creditSplit.CreditAmount,
                PaidAmount = paymentsTotalForInvoice
            });
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, lockResource, CancellationToken.None);
        }
    }

    /// <summary>
    /// Factura desde cero (pantalla de Facturación): arma vehículo/cliente/líneas y llama al mismo
    /// procedimiento legacy que <see cref="CreateFromPreInvoiceAsync"/>. Si
    /// <see cref="CreateInvoiceDirectCommand.PreInvoiceNumber"/> es mayor que cero, el propio
    /// procedimiento marca esa pre-factura como facturada (nodo Prefactura del XML); si es 0, la
    /// factura no queda ligada a ninguna pre-factura.
    /// </summary>
    public async Task<Result<InvoiceCreatedDto>> CreateAsync(
        CreateInvoiceDirectCommand command,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateDirectCommand(command);
        if (validationError is not null)
        {
            return Result<InvoiceCreatedDto>.Failure(validationError);
        }

        var contextResult = _contextAccessor.GetContext();
        if (!contextResult.IsSuccess || contextResult.Value is null)
        {
            return Result<InvoiceCreatedDto>.Failure(contextResult.Error);
        }

        var userId = ParseIntOrDefault(contextResult.Value.Usuario, 0);
        var branch = ParseIntOrDefault(contextResult.Value.Sucursal, 1);

        const string lockResource = "DukeERP:invdbfprefactura:write";
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        // Ver comentario equivalente en CreateFromPreInvoiceAsync: sin transacción .NET ambiente a
        // propósito, porque el proc se auto-transacciona y un ROLLBACK interno rompería una transacción
        // .NET envolvente ("Transaction count after EXECUTE..."). Lock de sesión en su lugar.
        await SqlApplicationLock.AcquireSessionAsync(connection, lockResource, cancellationToken);
        try
        {
            if (command.PreInvoiceNumber > 0)
            {
                var stateError = await ValidatePreInvoiceStateAsync(connection, command.PreInvoiceNumber, true, cancellationToken);
                if (stateError is not null) return Result<InvoiceCreatedDto>.Failure(stateError);
            }

            var vehicle = await connection.QuerySingleOrDefaultAsync<DirectVehicleRow>(new CommandDefinition(
                """
                SELECT TOP (1)
                    v.codveh AS VehicleId,
                    LTRIM(RTRIM(v.plaveh)) AS Plate,
                    LEFT(LTRIM(RTRIM(v.desveh)), 80) AS VehicleDescription,
                    v.codcli AS ClientId,
                    LTRIM(RTRIM(c.nomcli)) AS ClientName,
                    LTRIM(RTRIM(c.rnccli)) AS ClientTaxId,
                    LTRIM(RTRIM(c.dircli)) AS ClientAddress,
                    LTRIM(RTRIM(c.telcli)) AS ClientPhone
                FROM dbo.vehdbfvehiculos AS v
                INNER JOIN Duke_Comun.dbo.cxcdbfclientes AS c ON c.codcli = v.codcli
                WHERE v.codveh = @VehicleId AND v.nulo = 0 AND c.nulo = 0;
                """,
                new { command.VehicleId },
                cancellationToken: cancellationToken));

            if (vehicle is null)
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.InvalidReference);
            }

            var invoiceCustomer = vehicle;
            if (command.CustomerId is > 0)
            {
                var selectedCustomer = await connection.QuerySingleOrDefaultAsync<InvoiceCustomerRow>(new CommandDefinition(
                    """
                    SELECT
                        codcli AS ClientId,
                        LTRIM(RTRIM(nomcli)) AS ClientName,
                        LTRIM(RTRIM(rnccli)) AS ClientTaxId,
                        LTRIM(RTRIM(dircli)) AS ClientAddress,
                        LTRIM(RTRIM(telcli)) AS ClientPhone
                    FROM Duke_Comun.dbo.cxcdbfclientes
                    WHERE codcli = @CustomerId AND nulo = 0;
                    """,
                    new { command.CustomerId },
                    cancellationToken: cancellationToken));

                if (selectedCustomer is null)
                {
                    return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.InvalidReference);
                }

                invoiceCustomer = vehicle with
                {
                    ClientId = selectedCustomer.ClientId,
                    ClientName = selectedCustomer.ClientName,
                    ClientTaxId = selectedCustomer.ClientTaxId,
                    ClientAddress = selectedCustomer.ClientAddress,
                    ClientPhone = selectedCustomer.ClientPhone
                };
            }

            if (command.InvoiceKind == 1 && invoiceCustomer.ClientId == ProvisionalCustomerId)
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.ProvisionalCustomerCredit);
            }

            var salespersonName = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
                "SELECT LTRIM(RTRIM(nomemp)) FROM dbo.nomdbfempleados WHERE codemp = @SalespersonId AND nulo = 0;",
                new { command.SalespersonId },
                cancellationToken: cancellationToken));

            if (string.IsNullOrWhiteSpace(salespersonName))
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.SalespersonInvalid);
            }

            if (!await EmployeesAreValidAsync(connection, command.EmployeeIds, cancellationToken))
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.InvalidReference);
            }

            var requestedProductIds = command.Lines.Select(line => line.ProductId).Distinct().ToArray();
            var products = (await connection.QueryAsync<DirectProductRow>(new CommandDefinition(
                """
                SELECT
                    p.codpro AS ProductId,
                    LTRIM(RTRIM(p.despro)) AS Description,
                    p.coduni AS UnitId,
                    p.itbpro AS IsTaxable,
                    p.cospro AS Cost
                FROM Duke_Comun.dbo.InvdbfProductos AS p
                WHERE p.codpro IN @ProductIds AND p.nulo = 0;
                """,
                new { ProductIds = requestedProductIds },
                cancellationToken: cancellationToken))).ToDictionary(product => product.ProductId);

            if (products.Count != requestedProductIds.Length)
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.InvalidReference);
            }

            var lines = command.Lines
                .Select((line, index) => CalculateDirectLine(line, products[line.ProductId], index + 1, IsTaxExemptNcf(command.NcfType)))
                .ToList();

            var subtotal = lines.Sum(line => line.TaxableBase);
            var discount = lines.Sum(line => line.Discount);
            var tax = lines.Sum(line => line.Tax);
            var total = lines.Sum(line => line.TaxableBase + line.Tax);

            var creditAccount = await GetCreditAccountAsync(connection, invoiceCustomer.ClientId, cancellationToken);
            var creditSplit = CalculateCreditSplit(command.InvoiceKind, total, creditAccount);
            var paymentsTotalForInvoice = command.Payments.Sum(payment => payment.Amount);
            if (Round(paymentsTotalForInvoice) != Round(creditSplit.PaymentDue))
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.PaymentsDoNotMatchTotal);
            }

            var (rncError, normalizedRnc) = await ResolveAndValidateRncAsync(
                connection,
                command.NcfType,
                string.IsNullOrWhiteSpace(command.Rnc) ? invoiceCustomer.ClientTaxId : command.Rnc,
                total,
                cancellationToken);
            if (rncError is not null)
            {
                return Result<InvoiceCreatedDto>.Failure(rncError);
            }

            var totalGravado = lines.Where(line => line.IsTaxable == 1).Sum(line => line.TaxableBase);
            var totalExento = lines.Where(line => line.IsTaxable != 1).Sum(line => line.TaxableBase);
            var totalCosto = lines.Sum(line => line.Cost);
            var cashAmount = command.Payments.Where(p => p.Method == "Efectivo").Sum(p => p.Amount);
            var cardAmount = command.Payments.Where(p => p.Method == "Tarjeta").Sum(p => p.Amount);
            var checkAmount = command.Payments.Where(p => p.Method == "Cheque").Sum(p => p.Amount);

            var today = DateTime.Now.Date;
            var dueDate = command.InvoiceKind == 1 ? command.DueDate ?? today : today;

            // Como el legacy: Próx. Cambio = KMS + «Cambios cada»; la fecha se cuenta desde la
            // pre-factura de origen (o desde hoy si se factura desde cero) + «Tiempo».
            var changeBaseDate = command.PreInvoiceNumber > 0
                ? await connection.ExecuteScalarAsync<DateTime?>(new CommandDefinition(
                    "SELECT fecfac FROM dbo.invdbfprefactura WHERE numfac = @Number;",
                    new { Number = command.PreInvoiceNumber },
                    cancellationToken: cancellationToken)) ?? today
                : today;
            var nextChangeMileage = OilChangeSchedule.NextChangeMileage(command.CurrentMileage, command.ChangeIntervalCode);
            var nextChangeDate = OilChangeSchedule.NextChangeDate(changeBaseDate, command.ChangeTimeCode);

            // Se reutiliza el mismo tipo de comando/encabezado que la conversión desde pre-factura
            // (CreateInvoiceCommand / PreInvoiceHeaderRow) para poder llamar a BuildDetalleXml sin
            // duplicar el contrato XML: Number=0 en el encabezado produce <Prefactura>0</Prefactura>,
            // que es exactamente lo que el proc espera cuando se factura desde cero.
            var xmlCommand = new CreateInvoiceCommand
            {
                PreInvoiceNumber = command.PreInvoiceNumber,
                NcfType = command.NcfType,
                InvoiceKind = command.InvoiceKind,
                SalespersonId = command.SalespersonId,
                DueDate = command.DueDate,
                Payments = command.Payments
            };

            var headerShim = new PreInvoiceHeaderRow(
                Number: command.PreInvoiceNumber,
                ClientName: invoiceCustomer.ClientName,
                ClientTaxId: invoiceCustomer.ClientTaxId,
                ClientId: invoiceCustomer.ClientId,
                Total: total,
                Discount: discount,
                Tax: tax,
                Subtotal: subtotal,
                Comment: command.Comment.Trim(),
                Plate: vehicle.Plate,
                VehicleDescription: vehicle.VehicleDescription,
                NextChangeMileage: nextChangeMileage,
                NextChangeDate: nextChangeDate,
                Employee1Id: command.EmployeeIds.ElementAtOrDefault(0),
                Employee2Id: command.EmployeeIds.ElementAtOrDefault(1),
                Employee3Id: command.EmployeeIds.ElementAtOrDefault(2),
                IsEditable: true);

            var clientShim = new ClientRow(invoiceCustomer.ClientAddress, invoiceCustomer.ClientPhone);

            var detailRows = lines.Select(line => new PreInvoiceDetailRow(
                ProductId: line.ProductId,
                Quantity: line.Quantity,
                UnitPrice: line.UnitPrice,
                Discount: line.Discount,
                UnitId: line.UnitId,
                Tax: line.Tax,
                Cost: line.Cost,
                TaxableBase: line.TaxableBase,
                Order: line.Order,
                DiscountPercent: line.DiscountPercent,
                IsTaxable: line.IsTaxable,
                Description: line.Description,
                Content: 1m)).ToList();

            var detalleXml = BuildDetalleXml(new InvoiceXmlContext(
                xmlCommand, headerShim, detailRows, normalizedRnc, salespersonName!, clientShim, branch, userId,
                totalGravado, totalExento, totalCosto, cashAmount, cardAmount, checkAmount, today, dueDate));

            var parameters = new DynamicParameters();
            parameters.Add("cDetalle_xml", detalleXml.ToString(), DbType.Xml);

            var storedProcedure = new CommandDefinition(
                "dbo.pa_inv_ventas_villa_lubri",
                parameters,
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken);

            var resultRows = (await connection.QueryAsync<LegacyProcResult>(storedProcedure)).ToList();
            var procResult = resultRows.FirstOrDefault();
            var invoiceNumber = procResult?.Retorno?.Trim();

            if (string.IsNullOrWhiteSpace(invoiceNumber) || invoiceNumber == "0")
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.ProcedureFailed(DescribeProcedureFailure(procResult)));
            }

            // El proc ya hizo COMMIT internamente en este punto; ver nota equivalente en
            // CreateFromPreInvoiceAsync sobre por qué ya no se puede "deshacer" desde aquí.
            var invoice = await connection.QuerySingleOrDefaultAsync<InvoiceHeaderRow>(new CommandDefinition(
                """
                SELECT TOP (1) LTRIM(RTRIM(ncffac)) AS Ncf, fec_ven_ncf AS NcfDueDate
                FROM dbo.invdbfventas
                WHERE numfac = @Number;
                """,
                new { Number = invoiceNumber },
                cancellationToken: cancellationToken));

            if (invoice is null)
            {
                return Result<InvoiceCreatedDto>.Failure(InvoiceErrors.ProcedureFailed(
                    "La factura se generó pero no se pudo recuperar su detalle."));
            }

            var ownerAssignmentPending = await TryAssignProvisionalVehicleOwnerAsync(
                connection, vehicle.VehicleId, invoiceCustomer.ClientId, command.CustomerId is > 0, cancellationToken);

            return Result<InvoiceCreatedDto>.Success(new InvoiceCreatedDto
            {
                OwnerAssignmentPending = ownerAssignmentPending,
                Number = invoiceNumber,
                Ncf = invoice.Ncf,
                NcfDueDate = invoice.NcfDueDate,
                Total = total,
                CreditAmount = creditSplit.CreditAmount,
                PaidAmount = paymentsTotalForInvoice
            });
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, lockResource, CancellationToken.None);
        }
    }

    public async Task<PagedResult<InvoiceSummaryDto>> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var searchValue = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        // WITH (NOLOCK): view_inv_ventas se usa aquí solo para navegación/reimpresión, no requiere
        // consistencia transaccional estricta; evita esperar locks de un CreateAsync en curso.
        // Los LIKE '%…%' van sobre la columna sin LTRIM/RTRIM ni CAST: @Search llega recortado, así que
        // "contiene" da el mismo resultado y se ahorra evaluar 5 expresiones por cada una de ~530 000 filas
        // (medido en local: 1,1 s → 0,76 s con búsqueda). Ningún índice sirve a un LIKE con % inicial;
        // el recorrido completo de la vista sigue (QA-UI-001, 2026-11-06).
        const string countSql = """
            SELECT COUNT(*)
            FROM dbo.view_inv_ventas WITH (NOLOCK)
            WHERE
                nulo = 0
                AND
                (
                    @Search IS NULL
                    OR @Search = ''
                    OR numfac LIKE '%' + @Search + '%'
                    OR nomcli LIKE '%' + @Search + '%'
                    OR rnccli LIKE '%' + @Search + '%'
                    OR numpla LIKE '%' + @Search + '%'
                    OR ncffac LIKE '%' + @Search + '%'
                );
            """;

        const string dataSql = """
            WITH RankedInvoices AS
            (
                SELECT
                    LTRIM(RTRIM(numfac)) AS Number,
                    fecfac AS Date,
                    LTRIM(RTRIM(ncffac)) AS Ncf,
                    LTRIM(RTRIM(nomcli)) AS ClientName,
                    LTRIM(RTRIM(rnccli)) AS ClientTaxId,
                    LTRIM(RTRIM(numpla)) AS Plate,
                    tipfac AS InvoiceKind,
                    totfac AS Total,
                    ROW_NUMBER() OVER
                    (
                        ORDER BY
                            fecfac DESC,
                            LTRIM(RTRIM(horfac)) DESC,
                            numfac DESC
                    ) AS RowNumber
                FROM dbo.view_inv_ventas WITH (NOLOCK)
                WHERE
                    nulo = 0
                    AND
                    (
                        @Search IS NULL
                        OR @Search = ''
                        OR numfac LIKE '%' + @Search + '%'
                        OR nomcli LIKE '%' + @Search + '%'
                        OR rnccli LIKE '%' + @Search + '%'
                        OR numpla LIKE '%' + @Search + '%'
                        OR ncffac LIKE '%' + @Search + '%'
                    )
            )
            SELECT
                Number,
                Date,
                Ncf,
                ClientName,
                ClientTaxId,
                Plate,
                InvoiceKind,
                Total
            FROM RankedInvoices
            WHERE RowNumber > @Offset
                AND RowNumber <= @Offset + @PageSize
            ORDER BY RowNumber;
            """;

        var totalItems = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            countSql,
            new { Search = searchValue },
            cancellationToken: cancellationToken));

        var items = (await connection.QueryAsync<InvoiceSummaryDto>(new CommandDefinition(
            dataSql,
            new { Search = searchValue, Offset = (page - 1) * pageSize, PageSize = pageSize },
            cancellationToken: cancellationToken))).AsList();

        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);

        return new PagedResult<InvoiceSummaryDto>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<InvoicePrintDto?> GetForPrintAsync(string number, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        // view_inv_ventas no expone fec_ven_ncf (verificado contra sys.columns), así que la
        // fecha de vencimiento del e-NCF se lee aparte, directo de la tabla base.
        var header = await connection.QuerySingleOrDefaultAsync<InvoicePrintHeaderRow>(new CommandDefinition(
            """
            SELECT
                numfac AS Number, fecfac AS Date, LTRIM(RTRIM(ncffac)) AS Ncf,
                tipfac AS InvoiceKind, LTRIM(RTRIM(nomcli)) AS ClientName, LTRIM(RTRIM(rnccli)) AS ClientTaxId,
                LTRIM(RTRIM(dircli)) AS ClientAddress, LTRIM(RTRIM(nomemp)) AS SalespersonName,
                LTRIM(RTRIM(numpla)) AS Plate, LTRIM(RTRIM(desveh)) AS VehicleDescription,
                kmscam AS Mileage, NULLIF(tiecam, CONVERT(datetime, '19000101', 112)) AS NextChangeDate,
                LTRIM(RTRIM(comfac)) AS Comment,
                subtot AS Subtotal, totdes AS Discount, totitb AS Tax, totfac AS Total,
                totefe AS CashAmount, tottar AS CardAmount, totche AS CheckAmount
            FROM dbo.view_inv_ventas
            WHERE numfac = @Number;
            """,
            new { Number = number },
            cancellationToken: cancellationToken));

        if (header is null)
        {
            return null;
        }

        var metadata = await connection.QuerySingleOrDefaultAsync<InvoicePrintMetadata>(new CommandDefinition(
            "SELECT fec_ven_ncf AS NcfDueDate, CAST(CASE WHEN venlub = 1 THEN 1 ELSE 0 END AS bit) AS IsWorkshop, CAST(CASE WHEN referencia_proceso = 'WEBGEN' THEN 1 ELSE 0 END AS bit) AS IsGeneralWeb FROM dbo.invdbfventas WHERE numfac = @Number;",
            new { Number = number },
            cancellationToken: cancellationToken));

        var issuers = (await connection.QueryAsync<InvoiceIssuerDto>(new CommandDefinition(
            """
            SELECT TOP (2) LTRIM(RTRIM(nomemp)) AS Name, LTRIM(RTRIM(rncemp)) AS TaxId,
                LTRIM(RTRIM(diremp)) AS Address, LTRIM(RTRIM(telemp)) AS Phone
            FROM Duke_Comun.dbo.invdbfempresas WHERE nulo = 0;
            """, cancellationToken: cancellationToken))).AsList();
        var company = issuers.Count == 1 ? issuers[0] : null;
        var lineAmount = metadata?.IsGeneralWeb == true ? "monimp - mondes + monitb" : "(canven * preven) - mondes";

        var lines = (await connection.QueryAsync<InvoicePrintLineDto>(new CommandDefinition(
            $"""
            SELECT
                ISNULL(codpro, 0) AS ProductCode, LTRIM(RTRIM(despro)) AS Description, canven AS Quantity,
                COALESCE(LTRIM(RTRIM(abruni)), N'') AS Unit, preven AS UnitPrice,
                pordes AS DiscountPercent, mondes AS Discount, monitb AS Tax,
                {lineAmount} AS Amount
            FROM dbo.view_Inv_detalle_Ventas
            WHERE numfac = @Number
            ORDER BY numord;
            """,
            new { Number = number },
            cancellationToken: cancellationToken))).AsList();

        // INVREPVENTAS01: datos de cabecera que la vista no expone (lectura directa de invdbfventas).
        var legacy = await connection.QuerySingleOrDefaultAsync<InvoicePrintLegacyDto>(new CommandDefinition(
            """
            SELECT TOP (1) LTRIM(RTRIM(ISNULL(v.horfac, ''))) AS Time,
                CASE WHEN v.tipfac = 1 AND YEAR(v.venfac) > 1900 THEN v.venfac END AS DueDate,
                LTRIM(RTRIM(ISNULL(v.reffac, ''))) AS OrderReference, LTRIM(RTRIM(ISNULL(v.telcli, ''))) AS ClientPhone,
                LTRIM(RTRIM(ISNULL(m.desmon, ''))) AS CurrencyName, LTRIM(RTRIM(ISNULL(m.abrmon, ''))) AS CurrencyAbbreviation,
                CONVERT(decimal(18, 4), ISNULL(v.Tasa, 1)) AS ExchangeRate, CAST(CASE WHEN v.nulo = 1 THEN 1 ELSE 0 END AS bit) AS Cancelled,
                CONVERT(decimal(18, 2), ISNULL(v.totgra, 0) + ISNULL(v.totgraesp, 0)) AS Taxed, CONVERT(decimal(18, 2), ISNULL(v.totexe, 0)) AS Exempt,
                LTRIM(RTRIM(ISNULL(v.encf_codigo_seguridad, ''))) AS SecurityCode,
                CASE WHEN LTRIM(RTRIM(ISNULL(v.encf_codigo_seguridad, ''))) <> '' AND YEAR(v.encf_fecha_firma) > 1900 THEN v.encf_fecha_firma END AS SignedAt,
                LTRIM(RTRIM(ISNULL(e.nomemp, ''))) AS UserName
            FROM dbo.invdbfventas v
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = v.moneda
            LEFT JOIN dbo.nomdbfempleados e ON e.codemp = v.codusu
            WHERE v.numfac = @Number;
            """,
            new { Number = number },
            cancellationToken: cancellationToken));

        return new InvoicePrintDto
        {
            Legacy = legacy,
            Company = company,
            IsWorkshop = metadata?.IsWorkshop == true,
            Number = header.Number.Trim(),
            Date = header.Date,
            Ncf = header.Ncf,
            NcfDueDate = string.IsNullOrWhiteSpace(header.Ncf) || metadata?.NcfDueDate?.Year is null or <= 1900 ? null : metadata.NcfDueDate,
            InvoiceKind = header.InvoiceKind,
            ClientName = header.ClientName,
            ClientTaxId = header.ClientTaxId,
            ClientAddress = header.ClientAddress,
            SalespersonName = header.SalespersonName,
            Plate = header.Plate,
            VehicleDescription = header.VehicleDescription,
            Mileage = header.Mileage,
            NextChangeDate = header.NextChangeDate,
            Comment = header.Comment,
            Subtotal = header.Subtotal,
            Discount = header.Discount,
            Tax = header.Tax,
            Total = header.Total,
            CashAmount = header.CashAmount,
            CardAmount = header.CardAmount,
            CheckAmount = header.CheckAmount,
            Lines = lines
        };
    }

    private static async Task<Error?> ValidatePreInvoiceStateAsync(
        System.Data.Common.DbConnection connection, int number, bool direct, CancellationToken cancellationToken)
    {
        var states = (await connection.QueryAsync<InvoicePreInvoiceState>(new CommandDefinition(
            """
            SELECT CAST(nulo AS bit) AS IsCanceled, LTRIM(RTRIM(factura)) AS InvoiceNumber, cierre AS ClosedBy
            FROM dbo.invdbfprefactura WHERE numfac = @Number;
            """, new { Number = number }, cancellationToken: cancellationToken))).AsList();
        if (states.Count == 0) return InvoiceErrors.PreInvoiceNotFound(number);
        if (states.Count != 1) return PreInvoiceErrors.DuplicateNumber(number);
        var state = states[0];
        if (state.IsCanceled || !string.IsNullOrEmpty(state.InvoiceNumber)) return InvoiceErrors.PreInvoiceNotEditable(number);
        return direct && state.ClosedBy != 0 ? InvoiceErrors.PreInvoiceRequiresConversion(number) : null;
    }

    private sealed record InvoicePreInvoiceState(bool IsCanceled, string InvoiceNumber, int ClosedBy);

    private async Task<bool> TryAssignProvisionalVehicleOwnerAsync(
        System.Data.Common.DbConnection connection,
        string plate,
        int customerId,
        bool customerWasSelected,
        CancellationToken cancellationToken)
    {
        if (!customerWasSelected || customerId == ProvisionalCustomerId) return false;

        try
        {
            var affected = await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE dbo.vehdbfvehiculos
                SET codcli = @CustomerId
                WHERE codveh = (
                    SELECT TOP (1) codveh FROM dbo.vehdbfvehiculos
                    WHERE UPPER(LTRIM(RTRIM(plaveh))) = UPPER(LTRIM(RTRIM(@Plate))) AND nulo = 0
                    ORDER BY codveh
                )
                  AND codcli = @ProvisionalCustomerId
                  AND nulo = 0;
                """,
                new { CustomerId = customerId, ProvisionalCustomerId, Plate = plate },
                cancellationToken: cancellationToken));

            if (affected > 0) return false;

            var stillProvisional = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                """
                SELECT CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.vehdbfvehiculos
                    WHERE codveh = (
                        SELECT TOP (1) codveh FROM dbo.vehdbfvehiculos
                        WHERE UPPER(LTRIM(RTRIM(plaveh))) = UPPER(LTRIM(RTRIM(@Plate))) AND nulo = 0
                        ORDER BY codveh
                    )
                      AND codcli = @ProvisionalCustomerId AND nulo = 0
                ) OR NOT EXISTS (
                    SELECT 1 FROM dbo.vehdbfvehiculos
                    WHERE UPPER(LTRIM(RTRIM(plaveh))) = UPPER(LTRIM(RTRIM(@Plate))) AND nulo = 0
                ) THEN 1 ELSE 0 END;
                """,
                new { ProvisionalCustomerId, Plate = plate },
                cancellationToken: cancellationToken));
            return stillProvisional == 1;
        }
        catch (Exception exception)
        {
            if (_logger is not null)
            {
                LogPlateOwnerAssignmentFailed(_logger, exception, plate, ProvisionalCustomerId, customerId);
            }
            return true;
        }
    }

    private async Task<bool> TryAssignProvisionalVehicleOwnerAsync(
        System.Data.Common.DbConnection connection,
        int vehicleId,
        int customerId,
        bool customerWasSelected,
        CancellationToken cancellationToken)
    {
        if (!customerWasSelected || customerId == ProvisionalCustomerId) return false;

        try
        {
            var affected = await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE dbo.vehdbfvehiculos
                SET codcli = @CustomerId
                WHERE codveh = @VehicleId AND codcli = @ProvisionalCustomerId AND nulo = 0;
                """,
                new { CustomerId = customerId, ProvisionalCustomerId, VehicleId = vehicleId },
                cancellationToken: cancellationToken));
            if (affected > 0) return false;

            return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                """
                SELECT CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.vehdbfvehiculos
                    WHERE codveh = @VehicleId AND codcli = @ProvisionalCustomerId AND nulo = 0
                ) THEN 1 ELSE 0 END;
                """,
                new { ProvisionalCustomerId, VehicleId = vehicleId },
                cancellationToken: cancellationToken)) == 1;
        }
        catch (Exception exception)
        {
            if (_logger is not null)
            {
                LogVehicleOwnerAssignmentFailed(_logger, exception, vehicleId, ProvisionalCustomerId, customerId);
            }
            return true;
        }
    }

    [LoggerMessage(4101, LogLevel.Error, "Invoice was committed but vehicle {Plate} could not be reassigned from provisional customer {ProvisionalCustomerId} to customer {CustomerId}.")]
    private static partial void LogPlateOwnerAssignmentFailed(ILogger logger, Exception exception, string plate, int provisionalCustomerId, int customerId);

    [LoggerMessage(4102, LogLevel.Error, "Invoice was committed but vehicle {VehicleId} could not be reassigned from provisional customer {ProvisionalCustomerId} to customer {CustomerId}.")]
    private static partial void LogVehicleOwnerAssignmentFailed(ILogger logger, Exception exception, int vehicleId, int provisionalCustomerId, int customerId);

    private static Error? ValidateCommand(CreateInvoiceCommand command)
    {
        if (command.PreInvoiceNumber <= 0) return InvoiceErrors.PreInvoiceRequired;
        if (command.CustomerId is < 0) return InvoiceErrors.InvalidReference;
        if (string.IsNullOrWhiteSpace(command.NcfType)) return InvoiceErrors.NcfTypeRequired;
        if (!SalesNcfTypes.Contains(command.NcfType)) return InvoiceErrors.NcfTypeInvalid;
        if (command.InvoiceKind is not (0 or 1)) return InvoiceErrors.InvalidInvoiceKind;
        if (command.NcfType == "45" && command.InvoiceKind != 1) return InvoiceErrors.CreditTypeMustBeCredit;
        if (command.SalespersonId <= 0) return InvoiceErrors.SalespersonRequired;
        if (command.InvoiceKind == 1 && command.DueDate is null) return InvoiceErrors.DueDateRequired;
        if (command.Payments.Any(payment => !PaymentMethods.Contains(payment.Method) || payment.Amount < 0))
        {
            return InvoiceErrors.PaymentMethodInvalid;
        }

        if (command.InvoiceKind == 0 && command.Payments.Count == 0)
        {
            return InvoiceErrors.PaymentsRequired;
        }

        return null;
    }

    private static Error? ValidateDirectCommand(CreateInvoiceDirectCommand command)
    {
        if (command.VehicleId <= 0) return InvoiceErrors.VehicleRequired;
        if (command.CustomerId is < 0) return InvoiceErrors.InvalidReference;
        if (command.CurrentMileage is < 0 or > 9999989999m) return InvoiceErrors.InvalidMileage;
        if (!OilChangeSchedule.IsValidIntervalCode(command.ChangeIntervalCode) || !OilChangeSchedule.IsValidTimeCode(command.ChangeTimeCode))
            return InvoiceErrors.InvalidChangeSchedule;
        if (string.IsNullOrWhiteSpace(command.NcfType)) return InvoiceErrors.NcfTypeRequired;
        if (!SalesNcfTypes.Contains(command.NcfType)) return InvoiceErrors.NcfTypeInvalid;
        if (command.InvoiceKind is not (0 or 1)) return InvoiceErrors.InvalidInvoiceKind;
        if (command.NcfType == "45" && command.InvoiceKind != 1) return InvoiceErrors.CreditTypeMustBeCredit;
        if (command.SalespersonId <= 0) return InvoiceErrors.SalespersonRequired;
        if (command.InvoiceKind == 1 && command.DueDate is null) return InvoiceErrors.DueDateRequired;
        if (command.Payments.Any(payment => !PaymentMethods.Contains(payment.Method) || payment.Amount < 0))
        {
            return InvoiceErrors.PaymentMethodInvalid;
        }

        if (command.InvoiceKind == 0 && command.Payments.Count == 0)
        {
            return InvoiceErrors.PaymentsRequired;
        }

        if (command.Lines.Count == 0) return InvoiceErrors.LinesRequired;
        if (command.EmployeeIds.Count > 3
            || command.EmployeeIds.Any(employeeId => employeeId <= 0)
            || command.EmployeeIds.Distinct().Count() != command.EmployeeIds.Count)
        {
            return InvoiceErrors.InvalidReference;
        }

        return command.Lines.Select(line => line.ProductId).Distinct().Count() != command.Lines.Count
            || command.Lines.Any(line => line.ProductId <= 0 || line.Quantity <= 0 || line.UnitPrice < 0 || line.DiscountPercent is < 0 or > 100)
            ? InvoiceErrors.InvalidLine
            : null;
    }

    private static async Task<bool> EmployeesAreValidAsync(
        System.Data.Common.DbConnection connection,
        IReadOnlyList<int> employeeIds,
        CancellationToken cancellationToken)
    {
        if (employeeIds.Count == 0) return true;
        var count = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.nomdbfempleados WHERE codemp IN @EmployeeIds AND nulo = 0;",
            new { EmployeeIds = employeeIds },
            cancellationToken: cancellationToken));
        return count == employeeIds.Count;
    }

    private static DirectLineResult CalculateDirectLine(CreateInvoiceLineInput requested, DirectProductRow product, int order, bool taxExempt)
    {
        var gross = Round(requested.Quantity * requested.UnitPrice);
        var discount = Round(gross * requested.DiscountPercent / 100m);
        var amount = gross - discount;
        var productIsTaxable = product.IsTaxable == 1;
        var includedTax = productIsTaxable ? Round(amount - (amount / (1m + TaxRate))) : 0m;
        var isTaxable = !taxExempt && productIsTaxable;
        var tax = isTaxable ? includedTax : 0m;
        return new DirectLineResult(
            ProductId: product.ProductId,
            Description: product.Description,
            UnitId: product.UnitId,
            Quantity: requested.Quantity,
            UnitPrice: requested.UnitPrice,
            DiscountPercent: requested.DiscountPercent,
            Discount: discount,
            Tax: tax,
            TaxableBase: amount - includedTax,
            Cost: product.Cost * requested.Quantity,
            IsTaxable: isTaxable ? 1 : 0,
            Order: order);
    }

    private static bool IsTaxExemptNcf(string ncfType) => ncfType is "44" or "46";

    private static CreditSplit CalculateCreditSplit(int invoiceKind, decimal total, CreditAccountRow creditAccount)
    {
        var availableCredit = Math.Max(0m, Round(creditAccount.CreditLimit - creditAccount.Balance));
        var creditAmount = invoiceKind == 1 ? Math.Min(total, availableCredit) : 0m;
        return new CreditSplit(creditAmount, Math.Max(0m, Round(total - creditAmount)));
    }

    private static async Task<CreditAccountRow> GetCreditAccountAsync(
        System.Data.Common.DbConnection connection,
        int clientId,
        CancellationToken cancellationToken)
    {
        return await connection.QuerySingleOrDefaultAsync<CreditAccountRow>(new CommandDefinition(
            "SELECT limcre AS CreditLimit, balcli AS Balance FROM Duke_Comun.dbo.cxcdbfclientes WHERE codcli = @ClientId AND nulo = 0;",
            new { ClientId = clientId },
            cancellationToken: cancellationToken)) ?? new CreditAccountRow(0m, 0m);
    }

    private static async Task<(Error? Error, string Rnc)> ResolveAndValidateRncAsync(
        System.Data.Common.DbConnection connection,
        string ncfType,
        string? clientTaxId,
        decimal total,
        CancellationToken cancellationToken)
    {
        var rnc = NormalizeRncValue(clientTaxId);

        if (ncfType == "32")
        {
            var threshold = await connection.ExecuteScalarAsync<decimal?>(new CommandDefinition(
                "SELECT valor1 FROM dbo.invdbfconfiguracion WHERE numero = 13053;",
                cancellationToken: cancellationToken)) ?? 0m;

            if (total >= threshold)
            {
                if (string.IsNullOrEmpty(rnc))
                {
                    return (InvoiceErrors.RncRequiredForCreditFiscal, rnc);
                }
            }
            else
            {
                // Igual que el proc legacy: para consumo por debajo del umbral, el RNC no se exige.
                rnc = string.Empty;
            }
        }
        else if (string.IsNullOrEmpty(rnc))
        {
            return (InvoiceErrors.RncRequiredForCreditFiscal, rnc);
        }

        if (!string.IsNullOrEmpty(rnc))
        {
            var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM Utilitarios..dgii_rnc WHERE rnc = @Rnc;",
                new { Rnc = rnc },
                cancellationToken: cancellationToken));

            if (exists == 0)
            {
                return (InvoiceErrors.RncNotFoundInDgii, rnc);
            }
        }

        return (null, rnc);
    }

    /// <summary>
    /// Arma el mensaje de error a partir de lo que devolvió dbo.pa_inv_ventas_villa_lubri, incluyendo
    /// el procedimiento y la línea exactos cuando el proc los reporta (BEGIN CATCH interno), para poder
    /// ubicar la causa real de un fallo sin tener que revisar procedimiento por procedimiento a ciegas.
    /// </summary>
    private static string DescribeProcedureFailure(LegacyProcResult? procResult)
    {
        var message = string.IsNullOrWhiteSpace(procResult?.CErrorMessage)
            ? "No se pudo generar la factura."
            : procResult!.CErrorMessage!;

        if (!string.IsNullOrWhiteSpace(procResult?.CErrorProcedure) || procResult?.CErrorLine is > 0)
        {
            message += $" (procedimiento {procResult?.CErrorProcedure}, línea {procResult?.CErrorLine})";
        }

        return message;
    }

    private static string NormalizeRncValue(string? rnc) =>
        (rnc ?? string.Empty).Replace("-", string.Empty).Replace(" ", string.Empty);

    private static int ParseIntOrDefault(string? value, int fallback) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0
            ? parsed
            : fallback;

    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Construye el XML que espera dbo.pa_inv_ventas_villa_lubri: un nodo Encabezado con todos
    /// los campos que el procedimiento lee vía T.Item.query(...), más un nodo Detalle por línea.
    /// Todo nodo que el proc consulta debe estar presente aunque sea vacío/cero, porque el
    /// procedimiento no valida su ausencia (ver pa_villa_lubri.txt en el scratchpad de análisis).
    /// </summary>
    internal static XElement BuildDetalleXml(InvoiceXmlContext ctx)
    {
        var codcon = ctx.Command.InvoiceKind == 0 ? 1 : 3;
        var culture = CultureInfo.InvariantCulture;

        string Money(decimal value) => value.ToString("0.00", culture);
        string Cost(decimal value) => value.ToString("0.0000", culture);
        string Qty(decimal value) => value.ToString("0.000000", culture);
        string DateOnly(DateTime value) => value.ToString("yyyy-MM-dd", culture);

        var encabezado = new XElement(
            "Encabezado",
            new XElement("Numfac", string.Empty),
            new XElement("Fecfac", DateOnly(ctx.InvoiceDate)),
            new XElement("Reffac", string.Empty),
            new XElement("Tipo_ncf", ctx.Command.NcfType),
            new XElement("Proceso", "INSERTAR"),
            new XElement("Nomcli", ctx.PreInvoice.ClientName),
            new XElement("Rnccli", ctx.NormalizedRnc),
            new XElement("Numcot", string.Empty),
            new XElement("Numped", string.Empty),
            new XElement("Codcli", ctx.PreInvoice.ClientId),
            new XElement("Codusu", ctx.UserId),
            new XElement("Codven", ctx.Command.SalespersonId),
            new XElement("Sucursal", ctx.Branch),
            new XElement("Moneda", 1),
            new XElement("Codalm", 1),
            new XElement("Tipfac", ctx.Command.InvoiceKind),
            new XElement("Numvou", 0),
            new XElement("Prefactura", ctx.PreInvoice.Number),
            new XElement("Totfac", Money(ctx.PreInvoice.Total)),
            new XElement("Totvou", Money(0m)),
            new XElement("Totdes", Money(ctx.PreInvoice.Discount)),
            new XElement("Codcon", codcon),
            new XElement("Venfac", DateOnly(ctx.DueDate)),
            new XElement("Totitb", Money(ctx.PreInvoice.Tax)),
            new XElement("Totefe", Money(ctx.CashAmount)),
            new XElement("Totche", Money(ctx.CheckAmount)),
            new XElement("Tottar", Money(ctx.CardAmount)),
            new XElement("Totfle", Money(0m)),
            new XElement("Totcos", Money(ctx.TotalCost)),
            new XElement("Comfac", ctx.PreInvoice.Comment),
            new XElement("Subtot", Money(ctx.PreInvoice.Subtotal)),
            new XElement("Notpag", string.Empty),
            new XElement("Faccob", 0),
            new XElement("Medpon", Money(0m)),
            new XElement("Totdev", Money(0m)),
            new XElement("Totade", Money(0m)),
            new XElement("Venlub", ctx.IsWorkshop ? 1 : 0),
            new XElement("Numpla", ctx.PreInvoice.Plate),
            new XElement("Totcam", Money(0m)),
            new XElement("Emacli", string.Empty),
            new XElement("Telcli", ctx.Client.Phone),
            new XElement("Desveh", ctx.PreInvoice.VehicleDescription),
            // invdbfventas.kmscam guarda el km del próximo cambio, igual que el legacy.
            new XElement("Kmscam", Money(ctx.PreInvoice.NextChangeMileage)),
            new XElement("Tiecam", DateOnly(ctx.PreInvoice.NextChangeDate ?? ctx.InvoiceDate)),
            new XElement("Emp001", ctx.PreInvoice.Employee1Id),
            new XElement("Emp002", ctx.PreInvoice.Employee2Id),
            new XElement("Emp003", ctx.PreInvoice.Employee3Id),
            new XElement("Codanu", 0),
            new XElement("Concepto", 0),
            new XElement("Factura", 0),
            new XElement("Creaut", Money(0m)),
            new XElement("Cerrado", string.Empty),
            new XElement("Cancuo", Money(0m)),
            new XElement("Devuelta", Money(0m)),
            new XElement("Totret", Money(0m)),
            new XElement("Faccer", 0),
            new XElement("Codrut", 0),
            new XElement("Codtrans", 0),
            new XElement("Dircli", ctx.Client.Address),
            new XElement("Numorden", string.Empty),
            new XElement("Pascos", string.Empty),
            new XElement("Totgra2", Money(0m)),
            new XElement("Totgraesp", Money(0m)),
            new XElement("Totgra", Money(ctx.TotalGravado)),
            new XElement("Totexe", Money(ctx.TotalExento)),
            new XElement("Tottra", Money(0m)),
            new XElement("Fechacobro", DateOnly(ctx.InvoiceDate)),
            new XElement("Contraentrega", 0),
            new XElement("Tasa", Money(1m)),
            new XElement("Referencia_proceso", string.Empty),
            new XElement("Numdep", 0),
            new XElement("Totcom", Money(0m)),
            new XElement("Numcaj", string.Empty),
            new XElement("Producto_despacho", 0),
            new XElement("Notre1", string.Empty),
            new XElement("Notre2", string.Empty),
            new XElement("Notre3", string.Empty));

        foreach (var line in ctx.Lines)
        {
            encabezado.Add(new XElement(
                "Detalle",
                new XElement("Codpro", line.ProductId),
                new XElement("Canven", Qty(line.Quantity)),
                new XElement("Preven", Qty(line.UnitPrice)),
                new XElement("Mondes", Money(line.Discount)),
                new XElement("Coduni", line.UnitId),
                new XElement("Monitb", Money(line.Tax)),
                new XElement("Moncos", Money(line.Cost)),
                new XElement("Monimp", Money(line.TaxableBase)),
                new XElement("Numord", line.Order),
                new XElement("Pordes", Money(line.DiscountPercent)),
                new XElement("Candev", Qty(0m)),
                new XElement("Itbpro", line.IsTaxable),
                new XElement("Despro", line.Description),
                new XElement("Codven", ctx.Command.SalespersonId),
                new XElement("Contenido", Qty(line.Content)),
                new XElement("Cosdev", Cost(0m)),
                new XElement("Mongraesp", Money(0m)),
                new XElement("Conuni", Qty(0m)),
                new XElement("Moncom", Money(0m)),
                new XElement("Tasitb", line.IsTaxable == 1 ? Money(18m) : Money(0m)),
                // dbo.pa_inv_ventas_villa_lubri le pasa este mismo XML completo a dbo.pa_inv_registros
                // para rebajar inventario, pero ese proc lee las líneas con OTROS nombres de nodo
                // (Cantidad/Precio/Tasa_itbis en vez de Canven/Preven/Tasitb) — sin estos nodos
                // duplicados, pa_inv_registros recibía NULL para cada línea y corrompía
                // Duke_comun.dbo.invdbfregistros silenciosamente.
                new XElement("Cantidad", Qty(line.Quantity)),
                new XElement("Precio", Qty(line.UnitPrice)),
                new XElement("Tasa_itbis", line.IsTaxable == 1 ? Money(18m) : Money(0m)),
                new XElement("Nota1", string.Empty),
                new XElement("Nota2", string.Empty),
                new XElement("Nota3", string.Empty),
                new XElement("Nota4", string.Empty),
                new XElement("Nota5", string.Empty),
                new XElement("Nota6", string.Empty),
                new XElement("Moncar", Money(0m)),
                new XElement("Cancon", Money(0m))));
        }

        return encabezado;
    }

    internal sealed record InvoiceXmlContext(
        CreateInvoiceCommand Command,
        PreInvoiceHeaderRow PreInvoice,
        IReadOnlyList<PreInvoiceDetailRow> Lines,
        string NormalizedRnc,
        string SalespersonName,
        ClientRow Client,
        int Branch,
        int UserId,
        decimal TotalGravado,
        decimal TotalExento,
        decimal TotalCost,
        decimal CashAmount,
        decimal CardAmount,
        decimal CheckAmount,
        DateTime InvoiceDate,
        DateTime DueDate,
        bool IsWorkshop = true);

    internal sealed record PreInvoiceHeaderRow(
        int Number,
        string ClientName,
        string ClientTaxId,
        int ClientId,
        decimal Total,
        decimal Discount,
        decimal Tax,
        decimal Subtotal,
        string Comment,
        string Plate,
        string VehicleDescription,
        decimal NextChangeMileage,
        DateTime? NextChangeDate,
        int Employee1Id,
        int Employee2Id,
        int Employee3Id,
        bool IsEditable);

    internal sealed record PreInvoiceDetailRow(
        int ProductId,
        decimal Quantity,
        decimal UnitPrice,
        decimal Discount,
        int UnitId,
        decimal Tax,
        decimal Cost,
        decimal TaxableBase,
        int Order,
        decimal DiscountPercent,
        int IsTaxable,
        string Description,
        decimal Content);

    internal sealed record ClientRow(string Address, string Phone);

    private sealed record CreditAccountRow(decimal CreditLimit, decimal Balance);

    private sealed record CreditSplit(decimal CreditAmount, decimal PaymentDue);

    private sealed record DirectVehicleRow(
        int VehicleId,
        string Plate,
        string VehicleDescription,
        int ClientId,
        string ClientName,
        string ClientTaxId,
        string ClientAddress,
        string ClientPhone);

    private sealed record InvoiceCustomerRow(
        int ClientId,
        string ClientName,
        string ClientTaxId,
        string ClientAddress,
        string ClientPhone);

    private sealed record DirectProductRow(int ProductId, string Description, int UnitId, int IsTaxable, decimal Cost);

    internal sealed record DirectLineResult(
        int ProductId,
        string Description,
        int UnitId,
        decimal Quantity,
        decimal UnitPrice,
        decimal DiscountPercent,
        decimal Discount,
        decimal Tax,
        decimal TaxableBase,
        decimal Cost,
        int IsTaxable,
        int Order);

    private sealed record InvoiceHeaderRow(string Ncf, DateTime NcfDueDate);
    private sealed record InvoicePrintMetadata(DateTime? NcfDueDate, bool IsWorkshop, bool IsGeneralWeb);

    private sealed record InvoicePrintHeaderRow(
        string Number,
        DateTime Date,
        string Ncf,
        int InvoiceKind,
        string ClientName,
        string ClientTaxId,
        string ClientAddress,
        string SalespersonName,
        string Plate,
        string VehicleDescription,
        decimal Mileage,
        DateTime? NextChangeDate,
        string Comment,
        decimal Subtotal,
        decimal Discount,
        decimal Tax,
        decimal Total,
        decimal CashAmount,
        decimal CardAmount,
        decimal CheckAmount);
}
