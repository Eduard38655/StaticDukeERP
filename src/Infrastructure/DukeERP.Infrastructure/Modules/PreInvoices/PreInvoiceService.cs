using System.Data;
using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Platform;
using DukeERP.Application.Modules.PreInvoices;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.PreInvoices;

public sealed class PreInvoiceService : IPreInvoiceService
{
    private const decimal TaxRate = 0.18m;
    private readonly ISqlConnectionFactory _connectionFactory;
    private readonly IOperationalContextAccessor _contextAccessor;

    public PreInvoiceService(
        ISqlConnectionFactory connectionFactory,
        IOperationalContextAccessor contextAccessor)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        ArgumentNullException.ThrowIfNull(contextAccessor);
        _connectionFactory = connectionFactory;
        _contextAccessor = contextAccessor;
    }

    public Task<Result<PreInvoiceDto>> CreateAsync(
        CreatePreInvoiceCommand command,
        CancellationToken cancellationToken = default) => CreateCoreAsync(command, false, cancellationToken);

    public Task<Result<PreInvoiceDto>> CreateFromWebAsync(
        CreatePreInvoiceCommand command,
        CancellationToken cancellationToken = default) => CreateCoreAsync(command, true, cancellationToken);

    private async Task<Result<PreInvoiceDto>> CreateCoreAsync(
        CreatePreInvoiceCommand command,
        bool trackWebCreation,
        CancellationToken cancellationToken)
    {
        var validationError = Validate(command);
        if (validationError is not null)
        {
            return Result<PreInvoiceDto>.Failure(validationError);
        }

        var contextResult = _contextAccessor.GetContext();
        if (!contextResult.IsSuccess || contextResult.Value is null)
        {
            return Result<PreInvoiceDto>.Failure(contextResult.Error);
        }

        var userId = int.TryParse(
            contextResult.Value.Usuario,
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out var parsedUserId)
            ? parsedUserId
            : 0;

        if (trackWebCreation && userId <= 0)
        {
            return Result<PreInvoiceDto>.Failure(PreInvoiceErrors.InvalidCreator);
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            if (trackWebCreation && !await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                "SELECT CASE WHEN OBJECT_ID(N'dbo.PrefacturasWeb', N'U') IS NULL THEN 0 ELSE 1 END;",
                transaction: transaction,
                cancellationToken: cancellationToken)))
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<PreInvoiceDto>.Failure(PreInvoiceErrors.WebTrackingUnavailable);
            }

            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:invdbfprefactura:write",
                cancellationToken);

            var vehicle = await connection.QuerySingleOrDefaultAsync<VehicleRow>(new CommandDefinition(
                """
                SELECT TOP (1)
                    v.codveh AS VehicleId,
                    LTRIM(RTRIM(v.plaveh)) AS Plate,
                    LEFT(LTRIM(RTRIM(v.desveh)), 80) AS VehicleDescription,
                    v.codcli AS ClientId,
                    LTRIM(RTRIM(c.nomcli)) AS ClientName,
                    LTRIM(RTRIM(c.rnccli)) AS ClientTaxId
                FROM dbo.vehdbfvehiculos AS v
                INNER JOIN Duke_Comun.dbo.cxcdbfclientes AS c ON c.codcli = v.codcli
                WHERE v.codveh = @VehicleId AND v.nulo = 0 AND c.nulo = 0;
                """,
                new { command.VehicleId },
                transaction,
                cancellationToken: cancellationToken));

            if (vehicle is null || !await EmployeesAreValidAsync(connection, transaction, command, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<PreInvoiceDto>.Failure(PreInvoiceErrors.InvalidReference);
            }

            var requestedProductIds = command.Lines.Select(line => line.ProductId).Distinct().ToArray();
            var products = (await connection.QueryAsync<ProductRow>(new CommandDefinition(
                """
                SELECT
                    p.codpro AS ProductId,
                    LTRIM(RTRIM(p.despro)) AS Description,
                    p.coduni AS UnitId,
                    COALESCE(LTRIM(RTRIM(u.abruni)), N'') AS Unit,
                    p.itbpro AS IsTaxable,
                    p.cospro AS Cost
                FROM Duke_Comun.dbo.InvdbfProductos AS p
                LEFT JOIN Duke_Comun.dbo.invdbfunidades AS u ON u.coduni = p.coduni
                WHERE p.codpro IN @ProductIds AND p.nulo = 0;
                """,
                new { ProductIds = requestedProductIds },
                transaction,
                cancellationToken: cancellationToken))).ToDictionary(product => product.ProductId);

            if (products.Count != requestedProductIds.Length)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<PreInvoiceDto>.Failure(PreInvoiceErrors.InvalidReference);
            }

            var lines = command.Lines.Select((line, index) => CalculateLine(line, products[line.ProductId], index + 1)).ToArray();
            var totals = new
            {
                Subtotal = lines.Sum(line => line.Amount - line.Tax),
                Discount = lines.Sum(line => line.Discount),
                Tax = lines.Sum(line => line.Tax),
                Total = lines.Sum(line => line.Amount)
            };
            var now = DateTime.Now;
            var nextChangeMileage = OilChangeSchedule.NextChangeMileage(command.CurrentMileage, command.ChangeIntervalCode);
            var nextChangeDate = command.NextChangeDate?.Date ?? OilChangeSchedule.NextChangeDate(now, command.ChangeTimeCode);
            var number = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT ISNULL(MAX(numfac), 0) + 1 FROM dbo.invdbfprefactura;",
                transaction: transaction,
                cancellationToken: cancellationToken));
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO dbo.invdbfprefactura
                    (numfac, factura, fecfac, reffac, totfac, totdes, codcli, horfac, totitb,
                     nomcli, rnccli, codusu, comfac, subtot, nulo, feccan, notcan, usucan,
                     numpla, desveh, fosa, kmscam, tiecam, emp001, emp002, emp003, cierre, kms_anterior)
                VALUES
                    (@Number, '', @Date, '', @Total, @Discount, @ClientId, @Time, @Tax,
                     @ClientName, @ClientTaxId, @UserId, @Comment, @Subtotal, 0, @EmptyDate, '', 0,
                     @Plate, @VehicleDescription, @ServiceBay, @NextChangeMileage, @NextChangeDate,
                     @Employee1Id, @Employee2Id, @Employee3Id, 0, @CurrentMileage);
                """,
                new
                {
                    Number = number,
                    Date = now.Date,
                    Total = totals.Total,
                    totals.Discount,
                    vehicle.ClientId,
                    Time = now.ToString("HH:mm", CultureInfo.InvariantCulture),
                    totals.Tax,
                    vehicle.ClientName,
                    vehicle.ClientTaxId,
                    UserId = userId,
                    Comment = command.Comment.Trim(),
                    totals.Subtotal,
                    EmptyDate = new DateTime(1900, 1, 1),
                    vehicle.Plate,
                    vehicle.VehicleDescription,
                    ServiceBay = command.ServiceBay.Trim(),
                    NextChangeMileage = FormatLegacyMileage(nextChangeMileage),
                    NextChangeDate = nextChangeDate,
                    Employee1Id = command.EmployeeIds.ElementAtOrDefault(0),
                    Employee2Id = command.EmployeeIds.ElementAtOrDefault(1),
                    Employee3Id = command.EmployeeIds.ElementAtOrDefault(2),
                    command.CurrentMileage
                },
                transaction,
                cancellationToken: cancellationToken));

            foreach (var line in lines)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO dbo.invdbfdetprefactura
                        (numfac, codpro, canven, preven, mondes, coduni, monitb, moncos,
                         monimp, numord, pordes, itbpro, despro, contenido)
                    VALUES
                        (@Number, @ProductId, @Quantity, @UnitPrice, @Discount, @UnitId, @Tax,
                         @Cost, @TaxableBase, @Order, @DiscountPercent, @IsTaxable, @Description, 1);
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
                        Cost = products[line.ProductId].Cost * line.Quantity,
                        TaxableBase = line.Amount - line.Tax,
                        line.Order,
                        line.DiscountPercent,
                        IsTaxable = products[line.ProductId].IsTaxable,
                        line.Description
                    },
                    transaction,
                    cancellationToken: cancellationToken));
            }

            if (trackWebCreation)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO dbo.PrefacturasWeb (Empresa, NumeroPrefactura, UsuarioCreador)
                    VALUES (DB_NAME(), @Number, @UserId);
                    """,
                    new { Number = number, UserId = userId },
                    transaction,
                    cancellationToken: cancellationToken));
            }

            await transaction.CommitAsync(cancellationToken);
            return Result<PreInvoiceDto>.Success(new PreInvoiceDto
            {
                Number = number,
                VehicleId = command.VehicleId,
                Date = now,
                ClientId = vehicle.ClientId,
                ClientName = vehicle.ClientName,
                Plate = vehicle.Plate,
                VehicleDescription = vehicle.VehicleDescription,
                ServiceBay = command.ServiceBay.Trim(),
                CurrentMileage = command.CurrentMileage,
                NextChangeMileage = nextChangeMileage,
                NextChangeDate = nextChangeDate,
                ChangeIntervalCode = command.ChangeIntervalCode,
                ChangeTimeCode = command.ChangeTimeCode,
                Comment = command.Comment.Trim(),
                Subtotal = totals.Subtotal,
                Discount = totals.Discount,
                Tax = totals.Tax,
                Total = totals.Total,
                PrintSticker = command.PrintSticker,
                IsEditable = true,
                EmployeeIds = command.EmployeeIds,
                Lines = lines
            });
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result<PreInvoiceDto>> UpdateAsync(
        int number,
        CreatePreInvoiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var validationError = Validate(command);
        if (validationError is not null)
        {
            return Result<PreInvoiceDto>.Failure(validationError);
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:invdbfprefactura:write",
                cancellationToken);

            var states = (await connection.QueryAsync<PreInvoiceStateRow>(new CommandDefinition(
                """
                SELECT
                    numfac AS Number,
                    fecfac AS Date,
                    CASE WHEN nulo = 0
                              AND LTRIM(RTRIM(factura)) = ''
                              AND cierre = 0
                         THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS IsEditable
                FROM dbo.invdbfprefactura WITH (UPDLOCK, HOLDLOCK)
                WHERE numfac = @Number;
                """,
                new { Number = number },
                transaction,
                cancellationToken: cancellationToken))).AsList();

            if (states.Count > 1)
            {
                return Result<PreInvoiceDto>.Failure(PreInvoiceErrors.DuplicateNumber(number));
            }
            var state = states.SingleOrDefault();
            if (state is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<PreInvoiceDto>.Failure(PreInvoiceErrors.NotFound(number));
            }

            if (!state.IsEditable)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<PreInvoiceDto>.Failure(PreInvoiceErrors.NotEditable(number));
            }

            var vehicle = await connection.QuerySingleOrDefaultAsync<VehicleRow>(new CommandDefinition(
                """
                SELECT TOP (1)
                    v.codveh AS VehicleId,
                    LTRIM(RTRIM(v.plaveh)) AS Plate,
                    LEFT(LTRIM(RTRIM(v.desveh)), 80) AS VehicleDescription,
                    v.codcli AS ClientId,
                    LTRIM(RTRIM(c.nomcli)) AS ClientName,
                    LTRIM(RTRIM(c.rnccli)) AS ClientTaxId
                FROM dbo.vehdbfvehiculos AS v
                INNER JOIN Duke_Comun.dbo.cxcdbfclientes AS c ON c.codcli = v.codcli
                WHERE v.codveh = @VehicleId AND v.nulo = 0 AND c.nulo = 0;
                """,
                new { command.VehicleId },
                transaction,
                cancellationToken: cancellationToken));

            if (vehicle is null || !await EmployeesAreValidAsync(connection, transaction, command, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<PreInvoiceDto>.Failure(PreInvoiceErrors.InvalidReference);
            }

            var requestedProductIds = command.Lines.Select(line => line.ProductId).Distinct().ToArray();
            var products = (await connection.QueryAsync<ProductRow>(new CommandDefinition(
                """
                SELECT
                    p.codpro AS ProductId,
                    LTRIM(RTRIM(p.despro)) AS Description,
                    p.coduni AS UnitId,
                    COALESCE(LTRIM(RTRIM(u.abruni)), N'') AS Unit,
                    p.itbpro AS IsTaxable,
                    p.cospro AS Cost
                FROM Duke_Comun.dbo.InvdbfProductos AS p
                LEFT JOIN Duke_Comun.dbo.invdbfunidades AS u ON u.coduni = p.coduni
                WHERE p.codpro IN @ProductIds AND p.nulo = 0;
                """,
                new { ProductIds = requestedProductIds },
                transaction,
                cancellationToken: cancellationToken))).ToDictionary(product => product.ProductId);

            if (products.Count != requestedProductIds.Length)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<PreInvoiceDto>.Failure(PreInvoiceErrors.InvalidReference);
            }

            var lines = command.Lines.Select((line, index) => CalculateLine(line, products[line.ProductId], index + 1)).ToArray();
            var subtotal = lines.Sum(line => line.Amount - line.Tax);
            var discount = lines.Sum(line => line.Discount);
            var tax = lines.Sum(line => line.Tax);
            var total = lines.Sum(line => line.Amount);
            // Igual que el legacy: el próximo cambio se cuenta desde la fecha de la pre-factura.
            var nextChangeMileage = OilChangeSchedule.NextChangeMileage(command.CurrentMileage, command.ChangeIntervalCode);
            var nextChangeDate = command.NextChangeDate?.Date ?? OilChangeSchedule.NextChangeDate(state.Date, command.ChangeTimeCode);

            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE dbo.invdbfprefactura
                SET totfac = @Total,
                    totdes = @Discount,
                    codcli = @ClientId,
                    totitb = @Tax,
                    nomcli = @ClientName,
                    rnccli = @ClientTaxId,
                    comfac = @Comment,
                    subtot = @Subtotal,
                    numpla = @Plate,
                    desveh = @VehicleDescription,
                    fosa = @ServiceBay,
                    kmscam = @NextChangeMileage,
                    kms_anterior = @CurrentMileage,
                    tiecam = @NextChangeDate,
                    emp001 = @Employee1Id,
                    emp002 = @Employee2Id,
                    emp003 = @Employee3Id
                WHERE numfac = @Number;

                DELETE FROM dbo.invdbfdetprefactura WHERE numfac = @Number;
                """,
                new
                {
                    Number = number,
                    Total = total,
                    Discount = discount,
                    vehicle.ClientId,
                    Tax = tax,
                    vehicle.ClientName,
                    vehicle.ClientTaxId,
                    Comment = command.Comment.Trim(),
                    Subtotal = subtotal,
                    vehicle.Plate,
                    vehicle.VehicleDescription,
                    ServiceBay = command.ServiceBay.Trim(),
                    NextChangeMileage = FormatLegacyMileage(nextChangeMileage),
                    command.CurrentMileage,
                    NextChangeDate = nextChangeDate,
                    Employee1Id = command.EmployeeIds.ElementAtOrDefault(0),
                    Employee2Id = command.EmployeeIds.ElementAtOrDefault(1),
                    Employee3Id = command.EmployeeIds.ElementAtOrDefault(2)
                },
                transaction,
                cancellationToken: cancellationToken));

            foreach (var line in lines)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO dbo.invdbfdetprefactura
                        (numfac, codpro, canven, preven, mondes, coduni, monitb, moncos,
                         monimp, numord, pordes, itbpro, despro, contenido)
                    VALUES
                        (@Number, @ProductId, @Quantity, @UnitPrice, @Discount, @UnitId, @Tax,
                         @Cost, @TaxableBase, @Order, @DiscountPercent, @IsTaxable, @Description, 1);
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
                        Cost = products[line.ProductId].Cost * line.Quantity,
                        TaxableBase = line.Amount - line.Tax,
                        line.Order,
                        line.DiscountPercent,
                        IsTaxable = products[line.ProductId].IsTaxable,
                        line.Description
                    },
                    transaction,
                    cancellationToken: cancellationToken));
            }

            await transaction.CommitAsync(cancellationToken);
            return Result<PreInvoiceDto>.Success(new PreInvoiceDto
            {
                Number = number,
                VehicleId = command.VehicleId,
                Date = DateTime.Now,
                ClientId = vehicle.ClientId,
                ClientName = vehicle.ClientName,
                Plate = vehicle.Plate,
                VehicleDescription = vehicle.VehicleDescription,
                ServiceBay = command.ServiceBay.Trim(),
                CurrentMileage = command.CurrentMileage,
                NextChangeMileage = nextChangeMileage,
                NextChangeDate = nextChangeDate,
                ChangeIntervalCode = command.ChangeIntervalCode,
                ChangeTimeCode = command.ChangeTimeCode,
                Comment = command.Comment.Trim(),
                Subtotal = subtotal,
                Discount = discount,
                Tax = tax,
                Total = total,
                PrintSticker = command.PrintSticker,
                IsEditable = true,
                EmployeeIds = command.EmployeeIds,
                Lines = lines
            });
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }


    public async Task<Result<PreInvoiceDto>> CloseAsync(int number, CancellationToken cancellationToken = default)
    {
        var context = _contextAccessor.GetContext();
        if (!context.IsSuccess || context.Value is null)
            return Result<PreInvoiceDto>.Failure(context.Error);
        if (!int.TryParse(context.Value.Usuario, NumberStyles.Integer, CultureInfo.InvariantCulture, out var userId) || userId <= 0)
            return Result<PreInvoiceDto>.Failure(PreInvoiceErrors.InvalidUser);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await SqlApplicationLock.AcquireAsync(connection, transaction, "DukeERP:invdbfprefactura:write", cancellationToken);
        var rows = (await connection.QueryAsync<CloseStateRow>(new CommandDefinition(
            """
            SELECT CAST(nulo AS bit) AS IsCanceled, LTRIM(RTRIM(factura)) AS InvoiceNumber, cierre AS ClosedBy
            FROM dbo.invdbfprefactura WITH (UPDLOCK, HOLDLOCK)
            WHERE numfac = @Number;
            """, new { Number = number }, transaction, cancellationToken: cancellationToken))).AsList();
        if (rows.Count == 0) return Result<PreInvoiceDto>.Failure(PreInvoiceErrors.NotFound(number));
        if (rows.Count != 1) return Result<PreInvoiceDto>.Failure(PreInvoiceErrors.DuplicateNumber(number));
        var state = rows[0];
        if (state.IsCanceled || !string.IsNullOrEmpty(state.InvoiceNumber))
            return Result<PreInvoiceDto>.Failure(PreInvoiceErrors.CannotClose(number));
        if (state.ClosedBy == 0)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE dbo.invdbfprefactura SET cierre = @UserId WHERE numfac = @Number AND cierre = 0 AND nulo = 0 AND LTRIM(RTRIM(factura)) = '';",
                new { Number = number, UserId = userId }, transaction, cancellationToken: cancellationToken));
        }
        var result = await ReadAsync(connection, transaction, number, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result<PreInvoiceDto>.Success(result!);
    }

    public async Task<PreInvoiceDto?> GetByNumberAsync(int number, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        return await ReadAsync(connection, null, number, cancellationToken);
    }

    private static async Task<PreInvoiceDto?> ReadAsync(
        System.Data.Common.DbConnection connection, System.Data.Common.DbTransaction? transaction,
        int number, CancellationToken cancellationToken)
    {
        var header = await connection.QuerySingleOrDefaultAsync<PreInvoiceDto>(new CommandDefinition(
            """
            SELECT p.numfac AS Number, COALESCE(vehicle.VehicleId, 0) AS VehicleId,
                   p.fecfac AS Date, p.codcli AS ClientId,
                   LTRIM(RTRIM(p.nomcli)) AS ClientName, LTRIM(RTRIM(p.numpla)) AS Plate,
                   LTRIM(RTRIM(p.desveh)) AS VehicleDescription, LTRIM(RTRIM(p.fosa)) AS ServiceBay,
                   CONVERT(decimal(18, 0), COALESCE(p.kms_anterior, 0)) AS CurrentMileage,
                   CASE WHEN LTRIM(RTRIM(p.kmscam)) <> '' AND LTRIM(RTRIM(p.kmscam)) NOT LIKE '%[^0-9]%'
                        THEN CONVERT(decimal(10, 0), LTRIM(RTRIM(p.kmscam))) ELSE 0 END AS NextChangeMileage,
                   NULLIF(p.tiecam, CONVERT(datetime, '19000101', 112)) AS NextChangeDate,
                   LTRIM(RTRIM(p.comfac)) AS Comment, p.subtot AS Subtotal,
                   p.totdes AS Discount, p.totitb AS Tax, p.totfac AS Total,
                   CAST(0 AS bit) AS PrintSticker,
                   CASE WHEN p.nulo = 0 AND LTRIM(RTRIM(p.factura)) = '' AND p.cierre = 0
                        THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS IsEditable,
                   CASE WHEN p.nulo = 0 AND LTRIM(RTRIM(p.factura)) = ''
                        THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS CanInvoice,
                   CASE WHEN p.nulo <> 0 THEN 'canceled'
                        WHEN LTRIM(RTRIM(p.factura)) <> '' THEN 'invoiced'
                        WHEN p.cierre <> 0 THEN 'closed' ELSE 'open' END AS Status,
                   LTRIM(RTRIM(p.factura)) AS InvoiceNumber
            FROM dbo.invdbfprefactura AS p
            OUTER APPLY (
                SELECT TOP (1) v.codveh AS VehicleId FROM dbo.vehdbfvehiculos AS v
                WHERE LTRIM(RTRIM(v.plaveh)) = LTRIM(RTRIM(p.numpla))
                ORDER BY CASE WHEN v.nulo = 0 THEN 0 ELSE 1 END, v.codveh DESC
            ) AS vehicle
            WHERE p.numfac = @Number;
            """,
            new { Number = number },
            transaction,
            cancellationToken: cancellationToken));
        if (header is null)
        {
            return null;
        }


        var employees = await connection.QuerySingleAsync<EmployeeRow>(new CommandDefinition(
            """
            SELECT emp001 AS Employee1Id, emp002 AS Employee2Id, emp003 AS Employee3Id
            FROM dbo.invdbfprefactura
            WHERE numfac = @Number;
            """,
            new { Number = number },
            transaction,
            cancellationToken: cancellationToken));
        var lines = (await connection.QueryAsync<PreInvoiceLineDto>(new CommandDefinition(
            """
            SELECT d.numord AS [Order], d.codpro AS ProductId, LTRIM(RTRIM(d.despro)) AS Description,
                   d.coduni AS UnitId, COALESCE(LTRIM(RTRIM(u.abruni)), N'') AS Unit,
                   d.canven AS Quantity, d.preven AS UnitPrice, d.pordes AS DiscountPercent,
                   d.mondes AS Discount, d.monitb AS Tax,
                   (d.canven * d.preven) - d.mondes AS Amount
            FROM dbo.invdbfdetprefactura AS d
            LEFT JOIN Duke_Comun.dbo.invdbfunidades AS u ON u.coduni = d.coduni
            WHERE d.numfac = @Number
            ORDER BY d.numord;
            """,
            new { Number = number },
            transaction,
            cancellationToken: cancellationToken))).AsList();
        return header with
        {
            ChangeIntervalCode = header.CurrentMileage > 0
                ? OilChangeSchedule.IntervalCodeFor(header.NextChangeMileage - header.CurrentMileage)
                : 0,
            ChangeTimeCode = header.NextChangeDate is { } nextChangeDate
                ? OilChangeSchedule.TimeCodeFor((nextChangeDate.Date - header.Date.Date).Days)
                : 0,
            EmployeeIds = new[] { employees.Employee1Id, employees.Employee2Id, employees.Employee3Id }
                .Where(employeeId => employeeId > 0).ToArray(),
            Lines = lines
        };
    }

    public async Task<PagedResult<PreInvoiceSummaryDto>> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        bool onlyOpen = false,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var searchValue = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        // WITH (NOLOCK): invdbfprefactura es un heap sin índices; esta es una lista de
        // navegación/consulta de historial, no una lectura que exija consistencia
        // transaccional estricta, así que evitamos esperar locks de un Create/UpdateAsync
        // en curso (que sí escribe en esta misma tabla dentro de una transacción).
        const string countSql = """
            SELECT COUNT(*)
            FROM dbo.invdbfprefactura WITH (NOLOCK)
            WHERE
                LTRIM(RTRIM(factura)) = ''
                AND (@OnlyOpen = 0 OR (nulo = 0 AND cierre = 0))
                AND
                (
                    @Search IS NULL
                    OR @Search = ''
                    OR CAST(numfac AS VARCHAR(20)) LIKE '%' + @Search + '%'
                    OR LTRIM(RTRIM(numpla)) LIKE '%' + @Search + '%'
                    OR LTRIM(RTRIM(nomcli)) LIKE '%' + @Search + '%'
                );
            """;

        // Vehículo como "MARCA MODELO - COLOR" desde el maestro de vehículos (por placa);
        // si la placa ya no tiene vehículo se usa la descripción guardada en la pre-factura.
        const string dataSql = """
            SELECT
                p.numfac AS Number,
                p.fecfac AS Date,
                LTRIM(RTRIM(p.numpla)) AS Plate,
                COALESCE(NULLIF(vehicle.Description, N''), LTRIM(RTRIM(COALESCE(p.desveh, N'')))) AS VehicleDescription,
                LTRIM(RTRIM(p.nomcli)) AS ClientName,
                p.totfac AS Total,
                CASE WHEN p.nulo = 0 AND LTRIM(RTRIM(p.factura)) = '' AND p.cierre = 0
                     THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS IsEditable,
                CASE WHEN p.nulo = 0 AND LTRIM(RTRIM(p.factura)) = ''
                     THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS CanInvoice,
                CASE WHEN p.nulo <> 0 THEN 'canceled'
                     WHEN LTRIM(RTRIM(p.factura)) <> '' THEN 'invoiced'
                     WHEN p.cierre <> 0 THEN 'closed' ELSE 'open' END AS Status,
                LTRIM(RTRIM(p.factura)) AS InvoiceNumber
            FROM dbo.invdbfprefactura AS p WITH (NOLOCK)
            OUTER APPLY
            (
                SELECT TOP (1)
                    LTRIM(RTRIM(
                        LTRIM(RTRIM(COALESCE(mk.desmar, N''))) + N' ' + LTRIM(RTRIM(COALESCE(m.desmod, N'')))
                        + CASE WHEN LTRIM(RTRIM(COALESCE(col.descol, N''))) <> N''
                               THEN N' - ' + LTRIM(RTRIM(col.descol)) ELSE N'' END)) AS Description
                FROM dbo.vehdbfvehiculos AS veh WITH (NOLOCK)
                LEFT JOIN dbo.vehdbfmarcas AS mk WITH (NOLOCK) ON mk.codmar = veh.codmar
                LEFT JOIN dbo.vehdbfmodelos AS m WITH (NOLOCK) ON m.codmar = veh.codmar AND m.codmod = veh.codmod
                LEFT JOIN dbo.vehdbfcolor AS col WITH (NOLOCK) ON col.codcol = veh.codcol
                WHERE LTRIM(RTRIM(veh.plaveh)) = LTRIM(RTRIM(p.numpla)) AND LTRIM(RTRIM(p.numpla)) <> ''
                ORDER BY CASE WHEN veh.nulo = 0 THEN 0 ELSE 1 END, veh.codveh DESC
            ) AS vehicle
            WHERE
                LTRIM(RTRIM(p.factura)) = ''
                AND (@OnlyOpen = 0 OR (p.nulo = 0 AND p.cierre = 0))
                AND
                (
                    @Search IS NULL
                    OR @Search = ''
                    OR CAST(p.numfac AS VARCHAR(20)) LIKE '%' + @Search + '%'
                    OR LTRIM(RTRIM(p.numpla)) LIKE '%' + @Search + '%'
                    OR LTRIM(RTRIM(p.nomcli)) LIKE '%' + @Search + '%'
                )
            ORDER BY p.numfac DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var totalItems = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            countSql,
            new { Search = searchValue, OnlyOpen = onlyOpen },
            cancellationToken: cancellationToken));

        var items = (await connection.QueryAsync<PreInvoiceSummaryDto>(new CommandDefinition(
            dataSql,
            new { Search = searchValue, OnlyOpen = onlyOpen, Offset = (page - 1) * pageSize, PageSize = pageSize },
            cancellationToken: cancellationToken))).AsList();

        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);

        return new PagedResult<PreInvoiceSummaryDto>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<PagedResult<PreInvoiceHistorySummaryDto>> GetHistoryAsync(
        PreInvoiceHistoryQuery query,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        if (!query.HasFilters)
        {
            // Igual que la pantalla legacy: sin placa, cliente ni modelo no se lista nada.
            return new PagedResult<PreInvoiceHistorySummaryDto>([], page, pageSize, 0, 0);
        }

        var plate = Normalize(query.Plate);
        var client = Normalize(query.Client);
        var model = Normalize(query.Model);
        var clientId = client is not null && int.TryParse(client, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedClientId)
            ? parsedClientId
            : (int?)null;

        // invdbfventas no tiene índice por placa ni por nombre: una sola lectura con
        // COUNT(*) OVER () evita recorrer la tabla dos veces (conteo + página). NOLOCK por
        // el mismo motivo que la lista de pre-facturas: es consulta de historial.
        // Por modelo/año se resuelven antes las placas en una variable de tabla: como
        // subconsulta correlacionada el plan tardaba ~4 s; así queda por debajo de 0,5 s.
        const string sql = """
            DECLARE @ModelPlates TABLE (plaveh char(15) COLLATE DATABASE_DEFAULT PRIMARY KEY);
            IF @Model IS NOT NULL
                INSERT INTO @ModelPlates (plaveh)
                SELECT DISTINCT veh.plaveh
                FROM dbo.vehdbfvehiculos AS veh WITH (NOLOCK)
                INNER JOIN dbo.vehdbfmodelos AS m WITH (NOLOCK) ON m.codmod = veh.codmod
                LEFT JOIN dbo.vehdbfmarcas AS mk WITH (NOLOCK) ON mk.codmar = m.codmar
                WHERE veh.plaveh <> ''
                  AND (m.desmod LIKE N'%' + @Model + N'%'
                       OR LTRIM(RTRIM(COALESCE(mk.desmar, N''))) + N' ' + LTRIM(RTRIM(m.desmod)) LIKE N'%' + @Model + N'%')
                  AND (@Year IS NULL OR veh.anoveh = @Year);

            SELECT
                LTRIM(RTRIM(v.numfac)) AS InvoiceNumber,
                v.fecfac AS Date,
                LTRIM(RTRIM(COALESCE(v.ncffac, N''))) AS Ncf,
                v.codcli AS ClientId,
                LTRIM(RTRIM(v.nomcli)) AS ClientName,
                LTRIM(RTRIM(v.numpla)) AS Plate,
                LTRIM(RTRIM(v.desveh)) AS VehicleDescription,
                COALESCE(v.kmscam, 0) AS Mileage,
                v.totfac AS Total,
                COUNT(*) OVER () AS TotalItems
            FROM dbo.invdbfventas AS v WITH (NOLOCK)
            WHERE v.nulo = 0
              AND (@Plate IS NULL OR v.numpla LIKE @Plate + '%')
              AND (@Client IS NULL OR v.nomcli LIKE N'%' + @Client + N'%' OR v.codcli = @ClientId)
              AND (@Model IS NULL OR EXISTS (SELECT 1 FROM @ModelPlates AS mp WHERE mp.plaveh = v.numpla))
            ORDER BY v.fecfac DESC, v.numfac DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY
            OPTION (RECOMPILE);
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<HistorySummaryRow>(new CommandDefinition(
            sql,
            new
            {
                Plate = plate,
                Client = client,
                ClientId = clientId,
                Model = model,
                query.Year,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            },
            cancellationToken: cancellationToken))).AsList();

        var totalItems = rows.Count == 0 ? 0 : rows[0].TotalItems;
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        var items = rows.Select(row => new PreInvoiceHistorySummaryDto
        {
            InvoiceNumber = row.InvoiceNumber,
            Date = row.Date,
            Ncf = row.Ncf,
            ClientId = row.ClientId,
            ClientName = row.ClientName,
            Plate = row.Plate,
            VehicleDescription = row.VehicleDescription,
            Mileage = row.Mileage,
            Total = row.Total
        }).ToArray();

        return new PagedResult<PreInvoiceHistorySummaryDto>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<PreInvoiceHistoryDto?> GetHistoryInvoiceAsync(
        string invoiceNumber,
        CancellationToken cancellationToken = default)
    {
        var number = Normalize(invoiceNumber);
        if (number is null || number.Length > 10)
        {
            return null;
        }

        const string sql = """
            SELECT TOP (1)
                LTRIM(RTRIM(v.numfac)) AS InvoiceNumber,
                v.fecfac AS Date,
                LTRIM(RTRIM(COALESCE(v.ncffac, N''))) AS Ncf,
                v.codcli AS ClientId,
                LTRIM(RTRIM(v.nomcli)) AS ClientName,
                LTRIM(RTRIM(v.numpla)) AS Plate,
                LTRIM(RTRIM(v.desveh)) AS VehicleDescription,
                COALESCE(v.kmscam, 0) AS Mileage,
                NULLIF(v.tiecam, CONVERT(datetime, '19000101', 112)) AS NextChangeDate,
                LTRIM(RTRIM(COALESCE(v.comfac, N''))) AS Comment,
                v.subtot AS Subtotal,
                v.totdes AS Discount,
                v.totitb AS Tax,
                v.totfac AS Total,
                COALESCE(v.emp001, 0) AS Employee1Id,
                COALESCE(v.emp002, 0) AS Employee2Id,
                COALESCE(v.emp003, 0) AS Employee3Id
            FROM dbo.invdbfventas AS v WITH (NOLOCK)
            WHERE v.numfac = @Number AND v.nulo = 0;

            SELECT TOP (1)
                veh.codveh AS VehicleId,
                LTRIM(RTRIM(veh.plaveh)) AS Plate,
                LTRIM(RTRIM(COALESCE(veh.desveh, N''))) AS Description,
                veh.codmod AS ModelId,
                LTRIM(RTRIM(COALESCE(mk.desmar, N''))) AS Make,
                LTRIM(RTRIM(COALESCE(m.desmod, N''))) AS Model,
                LTRIM(RTRIM(COALESCE(col.descol, N''))) AS Color,
                COALESCE(veh.anoveh, 0) AS [Year],
                COALESCE(veh.kmscam, 0) AS ChangeEvery,
                COALESCE(veh.tiecam, 0) AS ChangeMonths,
                veh.codcli AS ClientId,
                LTRIM(RTRIM(COALESCE(c.nomcli, N''))) AS ClientName,
                CASE WHEN veh.nulo = 0 THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS IsActive
            FROM dbo.invdbfventas AS v WITH (NOLOCK)
            INNER JOIN dbo.vehdbfvehiculos AS veh WITH (NOLOCK) ON veh.plaveh = v.numpla
            LEFT JOIN dbo.vehdbfmodelos AS m ON m.codmod = veh.codmod
            LEFT JOIN dbo.vehdbfmarcas AS mk ON mk.codmar = veh.codmar
            LEFT JOIN dbo.vehdbfcolor AS col ON col.codcol = veh.codcol
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes AS c ON c.codcli = veh.codcli
            WHERE v.numfac = @Number AND v.nulo = 0 AND LTRIM(RTRIM(v.numpla)) <> ''
            ORDER BY CASE WHEN veh.nulo = 0 THEN 0 ELSE 1 END, veh.codveh DESC;

            -- Lo devuelto (candev) no se usó en el vehículo: se descuenta y se omiten las líneas devueltas por completo.
            SELECT
                d.numord AS [Order],
                d.codpro AS ProductId,
                LTRIM(RTRIM(d.despro)) AS Description,
                COALESCE(LTRIM(RTRIM(u.abruni)), N'') AS Unit,
                d.canven - COALESCE(d.candev, 0) AS Quantity,
                d.preven AS UnitPrice,
                COALESCE(d.pordes, 0) AS DiscountPercent,
                (d.canven * d.preven) - d.mondes AS Amount
            FROM dbo.invdbfdetventas AS d WITH (NOLOCK)
            LEFT JOIN Duke_Comun.dbo.invdbfunidades AS u ON u.coduni = d.coduni
            WHERE d.numfac = @Number AND d.canven - COALESCE(d.candev, 0) > 0
            ORDER BY d.numord;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            new { Number = new DbString { Value = number, IsAnsi = true, IsFixedLength = true, Length = 10 } },
            cancellationToken: cancellationToken));

        var header = await multi.ReadSingleOrDefaultAsync<HistoryHeaderRow>();
        if (header is null)
        {
            return null;
        }

        var vehicle = await multi.ReadSingleOrDefaultAsync<PreInvoiceVehicleSheetDto>();
        var lines = (await multi.ReadAsync<PreInvoiceHistoryLineDto>()).AsList();
        IReadOnlyList<PreInvoiceRequirementDto> requirements = [];
        if (vehicle is not null && vehicle.ModelId > 0)
        {
            // Ficha técnica: lo configurado para el modelo/año en Mantenimiento de vehículos (vehdbfaceites).
            requirements = (await connection.QueryAsync<PreInvoiceRequirementDto>(new CommandDefinition(
                """
                SELECT
                    a.codpro AS ProductId,
                    LTRIM(RTRIM(COALESCE(p.despro, N''))) AS Description,
                    LTRIM(RTRIM(COALESCE(dep.desdep, N''))) AS Department,
                    COALESCE(LTRIM(RTRIM(u.abruni)), N'') AS Unit,
                    a.canpro AS Quantity,
                    COALESCE(p.exipro, 0) AS Stock
                FROM dbo.vehdbfaceites AS a
                LEFT JOIN Duke_Comun.dbo.InvdbfProductos AS p ON p.codpro = a.codpro
                LEFT JOIN Duke_Comun.dbo.invdbfunidades AS u ON u.coduni = p.coduni
                LEFT JOIN Duke_Comun.dbo.invdbfdepartamentos AS dep ON dep.coddep = a.coddep
                WHERE a.codmod = @ModelId AND @Year BETWEEN a.anoveh AND a.anofin
                ORDER BY a.coddep, p.despro;
                """,
                new { vehicle.ModelId, vehicle.Year },
                cancellationToken: cancellationToken))).AsList();
        }

        return new PreInvoiceHistoryDto
        {
            InvoiceNumber = header.InvoiceNumber,
            Date = header.Date,
            Ncf = header.Ncf,
            ClientId = header.ClientId,
            ClientName = header.ClientName,
            Plate = header.Plate,
            VehicleDescription = header.VehicleDescription,
            Mileage = header.Mileage,
            NextChangeDate = header.NextChangeDate,
            Comment = header.Comment,
            Subtotal = header.Subtotal,
            Discount = header.Discount,
            Tax = header.Tax,
            Total = header.Total,
            EmployeeIds = new[] { header.Employee1Id, header.Employee2Id, header.Employee3Id }
                .Where(employeeId => employeeId > 0).Distinct().ToArray(),
            Vehicle = vehicle,
            Lines = lines,
            Requirements = requirements
        };
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // El legacy guarda kmscam (char(10)) alineado a la derecha: '    133100'.
    private static string FormatLegacyMileage(decimal mileage) =>
        mileage.ToString("0", CultureInfo.InvariantCulture).PadLeft(10);

    private static DukeERP.Domain.Common.Errors.Error? Validate(CreatePreInvoiceCommand command)
    {
        if (command.VehicleId <= 0) return PreInvoiceErrors.VehicleRequired;
        // kmscam es char(10): KMS + intervalo debe caber en 10 dígitos.
        if (command.CurrentMileage is < 0 or > 9999989999m) return PreInvoiceErrors.InvalidMileage;
        if (!OilChangeSchedule.IsValidIntervalCode(command.ChangeIntervalCode) || !OilChangeSchedule.IsValidTimeCode(command.ChangeTimeCode))
            return PreInvoiceErrors.InvalidChangeSchedule;
        if (command.Lines.Count == 0) return PreInvoiceErrors.LinesRequired;
        var serviceBay = command.ServiceBay.Trim();
        if (serviceBay.Length > 2 || serviceBay.Any(character => !char.IsDigit(character)) || command.Comment.Trim().Length > 400) return PreInvoiceErrors.InvalidLine;
        if (command.EmployeeIds.Count > 3 || command.EmployeeIds.Any(employeeId => employeeId <= 0) || command.EmployeeIds.Distinct().Count() != command.EmployeeIds.Count) return PreInvoiceErrors.InvalidReference;
        return command.Lines.Select(line => line.ProductId).Distinct().Count() != command.Lines.Count ||
            command.Lines.Any(line => line.ProductId <= 0 || line.Quantity <= 0 || line.UnitPrice < 0 || line.DiscountPercent is < 0 or > 100)
            ? PreInvoiceErrors.InvalidLine
            : null;
    }

    private static async Task<bool> EmployeesAreValidAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction transaction,
        CreatePreInvoiceCommand command,
        CancellationToken cancellationToken)
    {
        if (command.EmployeeIds.Count == 0) return true;
        var count = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.nomdbfempleados WHERE codemp IN @EmployeeIds AND nulo = 0;",
            new { command.EmployeeIds },
            transaction,
            cancellationToken: cancellationToken));
        return count == command.EmployeeIds.Count;
    }

    private static PreInvoiceLineDto CalculateLine(CreatePreInvoiceLineCommand requested, ProductRow product, int order)
    {
        var gross = Round(requested.Quantity * requested.UnitPrice);
        var discount = Round(gross * requested.DiscountPercent / 100m);
        var amount = gross - discount;
        var tax = product.IsTaxable == 1 ? Round(amount - (amount / (1m + TaxRate))) : 0m;
        return new PreInvoiceLineDto
        {
            Order = order,
            ProductId = product.ProductId,
            Description = product.Description,
            UnitId = product.UnitId,
            Unit = product.Unit,
            Quantity = requested.Quantity,
            UnitPrice = requested.UnitPrice,
            DiscountPercent = requested.DiscountPercent,
            Discount = discount,
            Tax = tax,
            Amount = amount
        };
    }

    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private sealed record VehicleRow(int VehicleId, string Plate, string VehicleDescription, int ClientId, string ClientName, string ClientTaxId);
    private sealed record ProductRow(int ProductId, string Description, int UnitId, string Unit, int IsTaxable, decimal Cost);
    private sealed record CloseStateRow(bool IsCanceled, string InvoiceNumber, int ClosedBy);
    private sealed record PreInvoiceStateRow(int Number, DateTime Date, bool IsEditable);
    private sealed record EmployeeRow(int Employee1Id, int Employee2Id, int Employee3Id);

    private sealed record HistorySummaryRow
    {
        public string InvoiceNumber { get; init; } = string.Empty;
        public DateTime Date { get; init; }
        public string Ncf { get; init; } = string.Empty;
        public int ClientId { get; init; }
        public string ClientName { get; init; } = string.Empty;
        public string Plate { get; init; } = string.Empty;
        public string VehicleDescription { get; init; } = string.Empty;
        public decimal Mileage { get; init; }
        public decimal Total { get; init; }
        public int TotalItems { get; init; }
    }

    private sealed record HistoryHeaderRow
    {
        public string InvoiceNumber { get; init; } = string.Empty;
        public DateTime Date { get; init; }
        public string Ncf { get; init; } = string.Empty;
        public int ClientId { get; init; }
        public string ClientName { get; init; } = string.Empty;
        public string Plate { get; init; } = string.Empty;
        public string VehicleDescription { get; init; } = string.Empty;
        public decimal Mileage { get; init; }
        public DateTime? NextChangeDate { get; init; }
        public string Comment { get; init; } = string.Empty;
        public decimal Subtotal { get; init; }
        public decimal Discount { get; init; }
        public decimal Tax { get; init; }
        public decimal Total { get; init; }
        public int Employee1Id { get; init; }
        public int Employee2Id { get; init; }
        public int Employee3Id { get; init; }
    }
}
