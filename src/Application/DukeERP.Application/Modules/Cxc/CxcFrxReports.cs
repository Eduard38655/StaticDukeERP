using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Cxc;

// Tercera ola: formatos FoxPro de C:\Sistema_SPS\Reports\PorCobrar que no tenían equivalente web.
// Cada contrato cita el FRX que reproduce; la correspondencia completa está en specs/migration/cxc-reportes-frx-spec.md.

/// <summary>Encabezado de empresa de los FRX (_NomEmp, _DirEmp, _TelEmp, _RncEmp) desde Duke_Comun.dbo.invdbfempresas.</summary>
public sealed record CxcEmpresa(string Name, string Address, string Phone, string Rnc);

/// <summary>Datos del maestro que algunos FRX imprimen y que pro_cxc_balance_Fecha no devuelve.</summary>
public sealed record CxcCustomerProfile(int CustomerId, string Name, string Reference, string Address, string Phone,
    string Cellphone, string Fax, string Rnc, string Representative, string Email, decimal CreditLimit,
    int CustomerConditionDays, int ConditionDays, string ConditionName, int InterestRate, int RouteSellerId,
    string RouteSellerName, int RouteId, string RouteName, int SellerId, string SellerName, int NcfTypeId,
    string NcfTypeName, decimal CompanyBalance, DateTime? LastInvoiceDate, string City);

/// <summary>Detalle de cobros (cxcdbfdetcobros) de CXCREPCOBROS010/011/012/013/014.</summary>
public sealed record CxcCollectionDetailsFilter : CxcFiltroClientes
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    /// <summary>all | active | cancelled (cxcdbfcobros.nulo).</summary>
    public string Status { get; init; } = "active";
    /// <summary>date | document | customer | seller.</summary>
    public string OrderBy { get; init; } = "date";

    public Error? Validate() => !CxcInvoiceRecordsFilter.RangoValido(From, To) || !ClientesValidos()
        || Status is not ("all" or "active" or "cancelled") || OrderBy is not ("date" or "document" or "customer" or "seller")
        ? Error.Validation("Cxc.InvalidFilter", "Revise el rango (máximo 366 días) y los filtros del reporte.")
        : null;
}

public sealed record CxcCollectionDetailRow(string Collection, DateTime CollectionDate, string Reference, int CustomerId,
    string CustomerName, string Phone, int SellerId, string SellerName, string Invoice, string InvoiceReference,
    DateTime? InvoiceDate, decimal Amount, decimal Discount, decimal Charge, decimal IsrRetention, decimal ItbisRetention,
    decimal Net, decimal Commission, decimal CollectionTotal, int RawStatus, string CurrencyAbbreviation);

public sealed record CxcCollectionDetailLine(string Collection, DateTime CollectionDate, string Reference, int CustomerId,
    string CustomerName, string Phone, int SellerId, string SellerName, string Invoice, string InvoiceReference,
    DateTime? InvoiceDate, int Days, string Period, decimal Amount, decimal Discount, decimal Charge, decimal IsrRetention,
    decimal ItbisRetention, decimal Net, decimal Commission, decimal CollectionTotal, bool Cancelled, string CurrencyAbbreviation);

public sealed record CxcCollectionDetailsReport(DateTime GeneratedAt, DateOnly From, DateOnly To,
    IReadOnlyList<CxcCollectionDetailLine> Lines, int Collections, int ActiveCollections, decimal Amount, decimal Discount,
    decimal Charge, decimal Net);

/// <summary>Historial de un cliente: ventas (HISTORIALCLIENTE003), notas (004) y pedidos (006).</summary>
public sealed record CxcCustomerHistoryFilter
{
    public int CustomerId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly To { get; init; }
    /// <summary>sales | notes | orders.</summary>
    public string Section { get; init; } = "sales";
    /// <summary>all | active | cancelled (nulo).</summary>
    public string Status { get; init; } = "all";

    public Error? Validate() => CustomerId <= 0 || To < new DateOnly(1753, 1, 1) || To >= DateOnly.MaxValue
        || From < new DateOnly(1753, 1, 1) || From > To || Section is not ("sales" or "notes" or "orders")
        || Status is not ("all" or "active" or "cancelled")
        ? Error.Validation("Cxc.InvalidFilter", "Seleccione el cliente, la sección y un rango de fechas válido.") : null;
}

public sealed record CxcCustomerHistoryRow(string Document, DateTime Date, string Reference, string Ncf, int Kind,
    string Related, string Concept, string Branch, decimal Subtotal, decimal Discount, decimal Itbis, decimal Total,
    int RawStatus);

public sealed record CxcCustomerHistoryLine(string Document, DateTime Date, string Reference, string Ncf, string Type,
    string Related, string Concept, string Branch, decimal Subtotal, decimal Discount, decimal Itbis, decimal Total,
    bool Cancelled);

public sealed record CxcCustomerHistoryReport(DateTime GeneratedAt, CxcCustomerProfile Customer, string Section,
    DateOnly? From, DateOnly To, IReadOnlyList<CxcCustomerHistoryLine> Lines, int ActiveCount, decimal Subtotal,
    decimal Discount, decimal Total);

/// <summary>Movimiento aplicado a un documento pendiente (CXCREPBALANCEFECHA013/014): cobro, nota o anticipo.</summary>
public sealed record CxcDocumentMovement(string Invoice, string Document, DateTime Date, int Kind, decimal Amount);

public sealed record CxcBalanceMovementLine(string Invoice, string Document, DateTime Date, string Type, decimal Amount);

public sealed record CxcBalanceMovementsReport(CxcBalanceReport Balance, IReadOnlyList<CxcBalanceMovementLine> Movements);

public sealed record CxcBalanceProfilesReport(CxcBalanceReport Balance, IReadOnlyList<CxcCustomerProfile> Profiles);

public sealed record CxcCustomerCardsReport(CxcCustomerDirectoryReport Directory, IReadOnlyList<CxcCustomerProfile> Profiles);

/// <summary>Resumen del período (CXCREPCXCDETALLE «ESTADO CUENTAS POR COBRAR»: descripción y total).</summary>
public sealed record CxcSummaryFilter
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public int Currency { get; init; } = 1;

    public Error? Validate() => !CxcInvoiceRecordsFilter.RangoValido(From, To) || From <= new DateOnly(1753, 1, 2)
        || Currency is <= 0 or >= 1000
        ? Error.Validation("Cxc.InvalidFilter", "Revise el rango (máximo 366 días) y la moneda.") : null;
}

/// <summary>Flujos del período sobre el mismo universo de documentos de pro_cxc_balance_Fecha.</summary>
public sealed record CxcSummaryFlows(decimal CxcRecords, decimal Sales, decimal ReturnedChecks, decimal OtherRecords,
    decimal DebitNotes, decimal Collections, decimal CreditNotes, decimal AppliedAdvances);

public sealed record CxcSummaryLine(string Description, decimal Total, int Sign);

public sealed record CxcSummaryReport(DateTime GeneratedAt, DateOnly From, DateOnly To, string CurrencyAbbreviation,
    IReadOnlyList<CxcSummaryLine> Lines, decimal Opening, decimal Closing, decimal Difference);

public interface ICxcFrxQueries
{
    Task<Result<CxcEmpresa>> GetCompanyAsync(CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcCustomerProfile>>> GetCustomerProfilesAsync(IReadOnlyList<int> customerIds, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcCollectionDetailRow>>> GetCollectionDetailsAsync(CxcCollectionDetailsFilter filter, int limit, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcCustomerHistoryRow>>> GetCustomerHistoryAsync(CxcCustomerHistoryFilter filter, int limit, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcDocumentMovement>>> GetDocumentMovementsAsync(IReadOnlyList<string> invoices, DateOnly asOf, int currency, CancellationToken cancellationToken = default);
    Task<Result<CxcSummaryFlows>> GetSummaryFlowsAsync(CxcSummaryFilter filter, CancellationToken cancellationToken = default);
}

public interface ICxcFrxReports
{
    Task<Result<CxcCollectionDetailsReport>> GetCollectionDetailsAsync(CxcCollectionDetailsFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcCustomerHistoryReport>> GetCustomerHistoryAsync(CxcCustomerHistoryFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcBalanceMovementsReport>> GetBalanceMovementsAsync(CxcBalanceFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcBalanceProfilesReport>> GetBalanceProfilesAsync(CxcBalanceFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcCustomerCardsReport>> GetCustomerCardsAsync(CxcCustomerDirectoryFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcSummaryReport>> GetSummaryAsync(CxcSummaryFilter filter, CancellationToken cancellationToken = default);
}

public sealed class CxcFrxReportService(ICxcFrxQueries queries, ICxcReports reports, ICxcReportQueries reportQueries,
    TimeProvider timeProvider) : ICxcFrxReports
{
    public async Task<Result<CxcCollectionDetailsReport>> GetCollectionDetailsAsync(CxcCollectionDetailsFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcCollectionDetailsReport>.Failure(validation);
        var rows = await queries.GetCollectionDetailsAsync(filter, CxcReportService.MaximumRows + 1, cancellationToken);
        if (rows.IsFailure) return Result<CxcCollectionDetailsReport>.Failure(rows.Error);
        if (rows.Value!.Count > CxcReportService.MaximumRows) return Result<CxcCollectionDetailsReport>.Failure(TooLarge());
        // CXCREPCOBROS010/014: días = fecha del cobro − fecha de la factura cobrada (cxcdbfdetcobros.fecreg = cxcdbfregistros.fecreg).
        var lines = rows.Value!.Select(row => new CxcCollectionDetailLine(row.Collection, row.CollectionDate, row.Reference,
            row.CustomerId, row.CustomerName, row.Phone, row.SellerId, row.SellerName, row.Invoice, row.InvoiceReference,
            row.InvoiceDate, row.InvoiceDate is { } invoice ? (int)(row.CollectionDate.Date - invoice.Date).TotalDays : 0,
            row.CollectionDate.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture), row.Amount,
            row.Discount, row.Charge, row.IsrRetention, row.ItbisRetention, row.Net, row.Commission, row.CollectionTotal,
            row.RawStatus != 0, row.CurrencyAbbreviation)).ToArray();
        // Los FRX de cobros totalizan IIf(nulo=0, …, 0): los anulados se listan sin sumar.
        var active = lines.Where(line => !line.Cancelled).ToArray();
        return Result<CxcCollectionDetailsReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, filter.From, filter.To,
            lines, lines.Select(line => line.Collection).Distinct(StringComparer.Ordinal).Count(),
            active.Select(line => line.Collection).Distinct(StringComparer.Ordinal).Count(), active.Sum(line => line.Amount),
            active.Sum(line => line.Discount), active.Sum(line => line.Charge), active.Sum(line => line.Net)));
    }

    public async Task<Result<CxcCustomerHistoryReport>> GetCustomerHistoryAsync(CxcCustomerHistoryFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcCustomerHistoryReport>.Failure(validation);
        var profiles = await queries.GetCustomerProfilesAsync([filter.CustomerId], cancellationToken);
        if (profiles.IsFailure) return Result<CxcCustomerHistoryReport>.Failure(profiles.Error);
        if (profiles.Value!.Count == 0)
            return Result<CxcCustomerHistoryReport>.Failure(Error.NotFound("Cxc.CustomerNotFound", "El cliente seleccionado no existe."));
        var rows = await queries.GetCustomerHistoryAsync(filter, CxcReportService.MaximumRows + 1, cancellationToken);
        if (rows.IsFailure) return Result<CxcCustomerHistoryReport>.Failure(rows.Error);
        if (rows.Value!.Count > CxcReportService.MaximumRows) return Result<CxcCustomerHistoryReport>.Failure(TooLarge());
        var lines = rows.Value!.Select(row => new CxcCustomerHistoryLine(row.Document, row.Date, row.Reference, row.Ncf,
            HistoryType(filter.Section, row.Kind), row.Related, row.Concept, row.Branch, row.Subtotal, row.Discount, row.Itbis,
            row.Total, row.RawStatus != 0)).ToArray();
        // HISTORIALCLIENTE003/004/006 totalizan iif(nulo=1, 0, …) y cuentan IIf(Nulo=1, 0, 1).
        var active = lines.Where(line => !line.Cancelled).ToArray();
        return Result<CxcCustomerHistoryReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, profiles.Value![0],
            filter.Section, filter.From, filter.To, lines, active.Length, active.Sum(line => line.Subtotal),
            active.Sum(line => line.Discount), active.Sum(line => line.Total)));
    }

    public async Task<Result<CxcBalanceMovementsReport>> GetBalanceMovementsAsync(CxcBalanceFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var balance = await reports.GetBalanceAsync(filter, cancellationToken);
        if (balance.IsFailure) return Result<CxcBalanceMovementsReport>.Failure(balance.Error);
        var invoices = balance.Value!.Customers.SelectMany(customer => customer.Documents).Select(document => document.Document).ToArray();
        if (invoices.Length == 0) return Result<CxcBalanceMovementsReport>.Success(new(balance.Value!, []));
        var movements = await queries.GetDocumentMovementsAsync(invoices, filter.AsOf, filter.Currency, cancellationToken);
        if (movements.IsFailure) return Result<CxcBalanceMovementsReport>.Failure(movements.Error);
        // Mismas fuentes y signos que pro_cxc_balance_Fecha: total − cobros ± notas − anticipos aplicados = balance.
        var lines = movements.Value!.OrderBy(movement => movement.Invoice, StringComparer.Ordinal).ThenBy(movement => movement.Date)
            .ThenBy(movement => movement.Document, StringComparer.Ordinal)
            .Select(movement => new CxcBalanceMovementLine(movement.Invoice, movement.Document, movement.Date,
                MovementType(movement.Kind), movement.Amount)).ToArray();
        return Result<CxcBalanceMovementsReport>.Success(new(balance.Value!, lines));
    }

    public async Task<Result<CxcBalanceProfilesReport>> GetBalanceProfilesAsync(CxcBalanceFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var balance = await reports.GetBalanceAsync(filter, cancellationToken);
        if (balance.IsFailure) return Result<CxcBalanceProfilesReport>.Failure(balance.Error);
        var profiles = await Profiles(balance.Value!.Customers.Select(customer => customer.CustomerId), cancellationToken);
        return profiles.IsFailure ? Result<CxcBalanceProfilesReport>.Failure(profiles.Error)
            : Result<CxcBalanceProfilesReport>.Success(new(balance.Value!, profiles.Value!));
    }

    public async Task<Result<CxcCustomerCardsReport>> GetCustomerCardsAsync(CxcCustomerDirectoryFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var directory = await reports.GetCustomerDirectoryAsync(filter, cancellationToken);
        if (directory.IsFailure) return Result<CxcCustomerCardsReport>.Failure(directory.Error);
        var profiles = await Profiles(directory.Value!.Lines.Select(line => line.CustomerId), cancellationToken);
        return profiles.IsFailure ? Result<CxcCustomerCardsReport>.Failure(profiles.Error)
            : Result<CxcCustomerCardsReport>.Success(new(directory.Value!, profiles.Value!));
    }

    public async Task<Result<CxcSummaryReport>> GetSummaryAsync(CxcSummaryFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcSummaryReport>.Failure(validation);
        // Balance anterior y final con pro_cxc_balance_Fecha (sin filtros posteriores, como el procedimiento).
        var opening = await reportQueries.GetBalanceAsync(new CxcBalanceFilter { AsOf = filter.From.AddDays(-1), Currency = filter.Currency }, cancellationToken);
        if (opening.IsFailure) return Result<CxcSummaryReport>.Failure(opening.Error);
        var closing = await reportQueries.GetBalanceAsync(new CxcBalanceFilter { AsOf = filter.To, Currency = filter.Currency }, cancellationToken);
        if (closing.IsFailure) return Result<CxcSummaryReport>.Failure(closing.Error);
        var flows = await queries.GetSummaryFlowsAsync(filter, cancellationToken);
        if (flows.IsFailure) return Result<CxcSummaryReport>.Failure(flows.Error);
        var openingTotal = opening.Value!.Sum(row => row.Balance);
        var closingTotal = closing.Value!.Sum(row => row.Balance);
        var value = flows.Value!;
        var lines = new List<CxcSummaryLine>
        {
            new($"Balance anterior al {filter.From.AddDays(-1):dd/MM/yyyy}", openingTotal, 0),
            new("Más registros de facturas CxC", value.CxcRecords, 1),
            new("Más ventas a crédito", value.Sales, 1),
            new("Más cheques devueltos", value.ReturnedChecks, 1),
        };
        if (value.OtherRecords != 0) lines.Add(new("Más otros registros", value.OtherRecords, 1));
        lines.Add(new("Más notas de débito", value.DebitNotes, 1));
        lines.Add(new("Menos cobros", value.Collections, -1));
        lines.Add(new("Menos notas de crédito", value.CreditNotes, -1));
        lines.Add(new("Menos cobros por adelantado aplicados", value.AppliedAdvances, -1));
        lines.Add(new($"Balance al {filter.To:dd/MM/yyyy}", closingTotal, 0));
        var computed = openingTotal + value.CxcRecords + value.Sales + value.ReturnedChecks + value.OtherRecords + value.DebitNotes
            - value.Collections - value.CreditNotes - value.AppliedAdvances;
        var currency = closing.Value!.Concat(opening.Value!).Select(row => row.CurrencyAbbreviation)
            .FirstOrDefault(abbreviation => abbreviation.Length > 0) ?? string.Empty;
        return Result<CxcSummaryReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, filter.From, filter.To, currency,
            lines, openingTotal, closingTotal, closingTotal - computed));
    }

    private async Task<Result<IReadOnlyList<CxcCustomerProfile>>> Profiles(IEnumerable<int> customers, CancellationToken cancellationToken)
    {
        var ids = customers.Distinct().ToArray();
        return ids.Length == 0 ? Result<IReadOnlyList<CxcCustomerProfile>>.Success([])
            : await queries.GetCustomerProfilesAsync(ids, cancellationToken);
    }

    public static string HistoryType(string section, int kind) => section switch
    {
        "notes" => kind == 1 ? "Débito" : "Crédito",
        "orders" => "Pedido",
        _ => "Venta"
    };

    public static string MovementType(int kind) => kind switch
    {
        2 => "Cobro",
        3 => "Nota de débito",
        4 => "Nota de crédito",
        5 => "Cobro adelantado aplicado",
        _ => $"Movimiento {kind}"
    };

    private static Error TooLarge() => Error.Validation("Cxc.ReportTooLarge",
        $"El reporte supera {CxcReportService.MaximumRows} registros. Reduzca el rango o agregue filtros.");
}
