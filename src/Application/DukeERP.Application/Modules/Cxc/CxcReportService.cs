using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Cxc;

/// <summary>Tramos de antigüedad de CXCREPBALANCEFECHA001/002: días desde la fecha del documento hasta la fecha de corte.</summary>
public sealed record CxcAging(decimal UpTo30, decimal Days31To45, decimal Days46To60, decimal Days61To90,
    decimal Days91To120, decimal Over120)
{
    public static CxcAging Of(IEnumerable<(int Days, decimal Balance)> items)
    {
        decimal a = 0, b = 0, c = 0, d = 0, e = 0, f = 0;
        foreach (var (days, balance) in items)
        {
            if (days <= 30) a += balance;
            else if (days <= 45) b += balance;
            else if (days <= 60) c += balance;
            else if (days <= 90) d += balance;
            else if (days <= 120) e += balance;
            else f += balance;
        }
        return new(a, b, c, d, e, f);
    }
}

public sealed record CxcBalanceDocument(string Document, DateTime Date, DateTime? DueDate, string Reference, string Ncf,
    int RecordType, string RecordTypeDescription, int Days, decimal Total, decimal Balance, decimal FutureCheck, bool Overdue);

public sealed record CxcBalanceCustomer(int CustomerId, string Name, string Phone, string Cellphone, string Address,
    string Rnc, string SellerName, string RouteName, string LastPaymentNumber, DateTime? LastPaymentDate,
    decimal LastPaymentAmount, IReadOnlyList<CxcBalanceDocument> Documents, decimal Balance, decimal Overdue,
    decimal NotOverdue, CxcAging Aging, int SellerId = 0, int RouteId = 0);

public sealed record CxcBalanceReport(DateTime GeneratedAt, DateOnly AsOf, string CurrencyAbbreviation,
    IReadOnlyList<CxcBalanceCustomer> Customers, int DocumentCount, decimal Balance, decimal Overdue,
    decimal NotOverdue, CxcAging Aging);

public sealed record CxcStatementLine(string Document, DateTime Date, string Reference, DateTime? DueDate, int Days,
    string Ncf, string RecordTypeDescription, decimal Balance, decimal Total, decimal Running, decimal FutureCheck);

public sealed record CxcStatementReport(DateTime GeneratedAt, DateOnly AsOf, CxcClienteOpcion Customer,
    IReadOnlyList<CxcStatementLine> Lines, decimal Balance, decimal FutureCheck);

public sealed record CxcMovementLine(string Document, DateTime Date, string TypeDescription, string PaymentMethod,
    string Reference, decimal Debit, decimal Credit, decimal Pending, decimal FutureCheck, decimal Running);

public sealed record CxcMovementsReport(DateTime GeneratedAt, CxcClienteOpcion Customer, DateOnly? From, DateOnly To,
    decimal OpeningBalance, IReadOnlyList<CxcMovementLine> Lines, decimal TotalDebits, decimal TotalCredits,
    decimal TotalPending, decimal ClosingBalance);

public sealed record CxcInvoiceRecordLine(string Document, DateTime Date, string Reference, string Ncf, int CustomerId,
    string CustomerName, string RecordTypeDescription, decimal Exempt, decimal Taxed, decimal Itbis, decimal Total,
    decimal Balance, bool Cancelled, string SellerName, string CurrencyAbbreviation, DateTime? DueDate = null);

public sealed record CxcInvoiceRecordsReport(DateTime GeneratedAt, DateOnly From, DateOnly To,
    IReadOnlyList<CxcInvoiceRecordLine> Lines, int ActiveCount, decimal Exempt, decimal Taxed, decimal Itbis, decimal Total);

public sealed record CxcCollectionLine(string Document, DateTime Date, string Reference, int CustomerId,
    string CustomerName, int SellerId, string SellerName, string CurrencyAbbreviation, string PaymentMethod,
    decimal Subtotal, decimal Discount, decimal IsrRetention, decimal ItbisRetention, decimal Net, bool ReturnedCheck,
    bool Cancelled, string PaymentNote = "", decimal Charge = 0m);

public sealed record CxcCollectionsReport(DateTime GeneratedAt, DateOnly From, DateOnly To,
    IReadOnlyList<CxcCollectionLine> Lines, int ActiveCount, decimal Subtotal, decimal Discount, decimal IsrRetention,
    decimal ItbisRetention, decimal Net, decimal Cash, decimal Check, decimal Card, decimal Transfer);

public sealed record CxcNoteLine(string Document, DateTime Date, string InvoiceNumber, int Days, int CustomerId,
    string CustomerName, string Rnc, string Ncf, string ModifiedNcf, string Concept, decimal Taxed, decimal Exempt,
    decimal Itbis, decimal Total, bool IsReturn, bool Cancelled, string SellerName, string CurrencyAbbreviation);

public sealed record CxcNotesReport(DateTime GeneratedAt, DateOnly From, DateOnly To, string NoteType,
    IReadOnlyList<CxcNoteLine> Lines, int ActiveCount, decimal Taxed, decimal Exempt, decimal Itbis, decimal Total);

public sealed record CxcOtherIncomeLine(string Document, DateTime Date, string Reference, string Name, string Concept,
    string TypeDescription, string PaymentMethod, decimal Total, bool Cancelled, string CurrencyAbbreviation);

public sealed record CxcOtherIncomeType(string TypeDescription, int ActiveCount, decimal Total);

public sealed record CxcOtherIncomeReport(DateTime GeneratedAt, DateOnly From, DateOnly To,
    IReadOnlyList<CxcOtherIncomeLine> Lines, IReadOnlyList<CxcOtherIncomeType> Types, int ActiveCount, decimal Total,
    decimal Cash, decimal Check, decimal Card, decimal Transfer);

public sealed record CxcReturnedCheckLine(string Document, DateTime Date, string CheckNumber, int CustomerId,
    string CustomerName, string BankName, string AccountNumber, string Concept, decimal CheckAmount, decimal Charge,
    decimal Total, decimal Balance, bool Cancelled, string CurrencyAbbreviation);

public sealed record CxcReturnedChecksReport(DateTime GeneratedAt, DateOnly? From, DateOnly To,
    IReadOnlyList<CxcReturnedCheckLine> Lines, int ActiveCount, decimal CheckAmount, decimal Charge, decimal Total,
    decimal Balance);

public sealed record CxcAdvanceApplication(string Document, DateTime Date, string InvoiceNumber, decimal Amount);

public sealed record CxcAdvanceLine(string Document, DateTime Date, string Reference, int CustomerId, string Name,
    string Concept, string PaymentMethod, decimal Total, decimal Applied, decimal Balance, bool Cancelled,
    string CurrencyAbbreviation, IReadOnlyList<CxcAdvanceApplication> Applications);

public sealed record CxcAdvancesReport(DateTime GeneratedAt, DateOnly From, DateOnly To, IReadOnlyList<CxcAdvanceLine> Lines,
    int ActiveCount, decimal Total, decimal Applied, decimal Balance);

public sealed record CxcDepositLine(int Number, DateTime Date, string AccountNumber, string BankName, int Count,
    decimal Cash, decimal Check, decimal Total, bool Cancelled, string CurrencyAbbreviation);

public sealed record CxcDepositsReport(DateTime GeneratedAt, DateOnly From, DateOnly To, IReadOnlyList<CxcDepositLine> Lines,
    int ActiveCount, decimal Cash, decimal Check, decimal Total);

public sealed record CxcFutureCheckLine(string Document, DateTime Date, DateTime DepositDate, int CustomerId,
    string CustomerName, string CheckNumber, string BankName, string CashedBy, decimal Total, bool Cancelled,
    string CurrencyAbbreviation);

public sealed record CxcFutureChecksReport(DateTime GeneratedAt, DateOnly From, DateOnly To, string DateField,
    IReadOnlyList<CxcFutureCheckLine> Lines, int ActiveCount, decimal Pending, decimal Cashed, decimal Total);

public sealed record CxcCustomerDirectoryLine(int CustomerId, string Name, string Rnc, string Address, string Phone,
    string Cellphone, string Email, string CustomerType, string City, string Route, string Sector, string Condition,
    string SellerName, decimal CreditLimit, DateTime JoinedDate, int PriceLevel, int NcfTypeId, bool ChargesItbis,
    bool Uncollectible, bool Cancelled, DateTime? LastInvoiceDate, string Group);

public sealed record CxcCustomerDirectoryReport(DateTime GeneratedAt, string GroupBy,
    IReadOnlyList<CxcCustomerDirectoryLine> Lines, int ActiveCount, decimal CreditLimit);

public sealed record CxcPaymentAgreementLine(int Number, int CustomerId, string CustomerName, DateTime Date,
    string Note, string Shift, decimal Amount, bool Cancelled, int? RawSituation);

public sealed record CxcPaymentAgreementsReport(DateTime GeneratedAt, DateOnly From, DateOnly To,
    IReadOnlyList<CxcPaymentAgreementLine> Lines, int ActiveCount, decimal Amount);

public interface ICxcReports
{
    Task<Result<CxcBalanceReport>> GetBalanceAsync(CxcBalanceFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcStatementReport>> GetStatementAsync(CxcStatementFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcMovementsReport>> GetMovementsAsync(CxcMovementsFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcInvoiceRecordsReport>> GetInvoiceRecordsAsync(CxcInvoiceRecordsFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcCollectionsReport>> GetCollectionsAsync(CxcCollectionsFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcNotesReport>> GetNotesAsync(CxcNotesFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcOtherIncomeReport>> GetOtherIncomeAsync(CxcOtherIncomeFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcReturnedChecksReport>> GetReturnedChecksAsync(CxcReturnedChecksFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcAdvancesReport>> GetAdvancesAsync(CxcAdvancesFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcDepositsReport>> GetDepositsAsync(CxcDepositsFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcFutureChecksReport>> GetFutureChecksAsync(CxcFutureChecksFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcCustomerDirectoryReport>> GetCustomerDirectoryAsync(CxcCustomerDirectoryFilter filter, CancellationToken cancellationToken = default);
    Task<Result<CxcPaymentAgreementsReport>> GetPaymentAgreementsAsync(CxcPaymentAgreementsFilter filter, CancellationToken cancellationToken = default);
}

public sealed class CxcReportService(ICxcReportQueries queries, TimeProvider timeProvider) : ICxcReports
{
    public const int MaximumRows = 5000;

    public async Task<Result<CxcBalanceReport>> GetBalanceAsync(CxcBalanceFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcBalanceReport>.Failure(validation);
        var rows = await queries.GetBalanceAsync(filter, cancellationToken);
        if (rows.IsFailure) return Result<CxcBalanceReport>.Failure(rows.Error);
        var asOf = filter.AsOf.ToDateTime(TimeOnly.MinValue);
        // pro_cxc_balance_Fecha declara estos filtros pero no los aplica; el legacy los resolvía sobre el cursor devuelto.
        var types = new HashSet<int>();
        if (filter.IncludeCxcRecords) types.Add(CxcTiposRegistro.RegistroCxc);
        if (filter.IncludeSales) types.Add(CxcTiposRegistro.Venta);
        if (filter.IncludeReturnedChecks) types.Add(CxcTiposRegistro.ChequeDevuelto);
        var dueFrom = filter.DueFrom?.ToDateTime(TimeOnly.MinValue);
        var dueTo = filter.DueTo?.ToDateTime(TimeOnly.MinValue);
        var selected = rows.Value!.Where(row => types.Contains(row.RecordType)
            && (filter.Uncollectible == "all" || (row.Uncollectible != 0) == (filter.Uncollectible == "yes"))
            && (dueFrom is null || row.DueDate >= dueFrom) && (dueTo is null || row.DueDate <= dueTo)
            && (filter.Maturity == "all" || IsOverdue(row.DueDate, asOf) == (filter.Maturity == "overdue")));
        var customers = selected.GroupBy(row => row.CustomerId).Select(group => Customer(group.ToArray(), asOf))
            .Where(customer => filter.Balance switch
            {
                "positive" => customer.Balance > 0,
                "negative" => customer.Balance < 0,
                "zero" => customer.Balance == 0,
                "nonzero" => customer.Balance != 0,
                _ => true
            });
        var ordered = (filter.OrderBy == "code"
            ? customers.OrderBy(customer => customer.CustomerId)
            : customers.OrderBy(customer => customer.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(customer => customer.CustomerId))
            .ToArray();
        var documents = ordered.SelectMany(customer => customer.Documents).ToArray();
        if (documents.Length > MaximumRows) return Result<CxcBalanceReport>.Failure(TooLarge());
        var currency = rows.Value!.Select(row => row.CurrencyAbbreviation).FirstOrDefault(abbreviation => abbreviation.Length > 0) ?? string.Empty;
        return Result<CxcBalanceReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, filter.AsOf, currency, ordered,
            documents.Length, ordered.Sum(customer => customer.Balance), ordered.Sum(customer => customer.Overdue),
            ordered.Sum(customer => customer.NotOverdue), CxcAging.Of(documents.Select(document => (document.Days, document.Balance)))));
    }

    public async Task<Result<CxcStatementReport>> GetStatementAsync(CxcStatementFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcStatementReport>.Failure(validation);
        var customer = await queries.GetCustomerAsync(filter.CustomerId, cancellationToken);
        if (customer.IsFailure) return Result<CxcStatementReport>.Failure(customer.Error);
        var today = DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
        var rows = await queries.GetBalanceAsync(new CxcBalanceFilter
        {
            AsOf = today, CustomerId = filter.CustomerId, Currency = filter.Currency
        }, cancellationToken);
        if (rows.IsFailure) return Result<CxcStatementReport>.Failure(rows.Error);
        var running = 0m;
        var lines = rows.Value!.OrderBy(row => row.Date).ThenBy(row => row.Document, StringComparer.Ordinal).Select(row =>
        {
            running += row.Balance;
            return new CxcStatementLine(row.Document, row.Date, row.Reference, row.DueDate, Math.Max(row.Days, 0), row.Ncf,
                CxcTiposRegistro.Describir(row.RecordType), row.Balance, row.Total, running, row.FutureCheck);
        }).ToArray();
        if (lines.Length > MaximumRows) return Result<CxcStatementReport>.Failure(TooLarge());
        return Result<CxcStatementReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, today, customer.Value!, lines,
            running, lines.Sum(line => line.FutureCheck)));
    }

    public async Task<Result<CxcMovementsReport>> GetMovementsAsync(CxcMovementsFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcMovementsReport>.Failure(validation);
        var customer = await queries.GetCustomerAsync(filter.CustomerId, cancellationToken);
        if (customer.IsFailure) return Result<CxcMovementsReport>.Failure(customer.Error);
        var rows = await queries.GetMovementsAsync(filter, cancellationToken);
        if (rows.IsFailure) return Result<CxcMovementsReport>.Failure(rows.Error);
        var from = filter.From?.ToDateTime(TimeOnly.MinValue);
        var opening = rows.Value!.Where(row => from is not null && row.Date < from).Sum(row => row.Debit - row.Credit);
        var running = opening;
        var lines = rows.Value!.Where(row => from is null || row.Date >= from)
            .OrderBy(row => row.Date).ThenBy(row => row.Kind).ThenBy(row => row.Document, StringComparer.Ordinal)
            .Select(row =>
            {
                running += row.Debit - row.Credit;
                return new CxcMovementLine(row.Document, row.Date, MovementType(row), PaymentMethod(row.Cash, row.Check, row.Card, row.Transfer),
                    row.Reference, row.Debit, row.Credit, row.Pending, row.FutureCheck, running);
            }).ToArray();
        if (lines.Length > MaximumRows) return Result<CxcMovementsReport>.Failure(TooLarge());
        return Result<CxcMovementsReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, customer.Value!, filter.From, filter.To,
            opening, lines, lines.Sum(line => line.Debit), lines.Sum(line => line.Credit), lines.Sum(line => line.Pending), running));
    }

    public async Task<Result<CxcInvoiceRecordsReport>> GetInvoiceRecordsAsync(CxcInvoiceRecordsFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcInvoiceRecordsReport>.Failure(validation);
        var rows = await queries.GetInvoiceRecordsAsync(filter, MaximumRows + 1, cancellationToken);
        if (rows.IsFailure) return Result<CxcInvoiceRecordsReport>.Failure(rows.Error);
        if (rows.Value!.Count > MaximumRows) return Result<CxcInvoiceRecordsReport>.Failure(TooLarge());
        var lines = rows.Value!.Select(row => new CxcInvoiceRecordLine(row.Document, row.Date, row.Reference, row.Ncf,
            row.CustomerId, row.CustomerName, CxcTiposRegistro.Describir(row.RecordType), row.Exempt, row.Taxed, row.Itbis,
            row.Total, row.Balance, row.RawStatus != 0, row.SellerName, row.CurrencyAbbreviation, row.DueDate)).ToArray();
        // CXCREPREGISTROS001 totaliza IIf(Nulo=0, ..., 0): los anulados se listan sin sumar.
        var active = lines.Where(line => !line.Cancelled).ToArray();
        return Result<CxcInvoiceRecordsReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, filter.From, filter.To, lines,
            active.Length, active.Sum(line => line.Exempt), active.Sum(line => line.Taxed), active.Sum(line => line.Itbis),
            active.Sum(line => line.Total)));
    }

    public async Task<Result<CxcCollectionsReport>> GetCollectionsAsync(CxcCollectionsFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcCollectionsReport>.Failure(validation);
        var rows = await queries.GetCollectionsAsync(filter, MaximumRows + 1, cancellationToken);
        if (rows.IsFailure) return Result<CxcCollectionsReport>.Failure(rows.Error);
        if (rows.Value!.Count > MaximumRows) return Result<CxcCollectionsReport>.Failure(TooLarge());
        var lines = rows.Value!.Select(row => new CxcCollectionLine(row.Document, row.Date, row.Reference, row.CustomerId,
            row.CustomerName, row.SellerId, row.SellerName, row.CurrencyAbbreviation,
            PaymentMethod(row.Cash, row.Check, row.Card, row.Transfer), row.Subtotal, row.Discount, row.IsrRetention,
            row.ItbisRetention, row.Net, row.ReturnedCheck != 0, row.RawStatus != 0, row.PaymentNote, row.Charge)).ToArray();
        // CXCREPCOBROS001 totaliza con iif(nulo=0, ..., 0).
        var active = rows.Value!.Where(row => row.RawStatus == 0).ToArray();
        return Result<CxcCollectionsReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, filter.From, filter.To, lines,
            active.Length, active.Sum(row => row.Subtotal), active.Sum(row => row.Discount), active.Sum(row => row.IsrRetention),
            active.Sum(row => row.ItbisRetention), active.Sum(row => row.Net), active.Sum(row => row.Cash),
            active.Sum(row => row.Check), active.Sum(row => row.Card), active.Sum(row => row.Transfer)));
    }

    public async Task<Result<CxcNotesReport>> GetNotesAsync(CxcNotesFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcNotesReport>.Failure(validation);
        var rows = await queries.GetNotesAsync(filter, MaximumRows + 1, cancellationToken);
        if (rows.IsFailure) return Result<CxcNotesReport>.Failure(rows.Error);
        if (rows.Value!.Count > MaximumRows) return Result<CxcNotesReport>.Failure(TooLarge());
        var lines = rows.Value!.Select(row => new CxcNoteLine(row.Document, row.Date, row.InvoiceNumber, row.Days, row.CustomerId,
            row.CustomerName, row.Rnc, row.Ncf, row.ModifiedNcf, row.Concept, row.Taxed, row.Exempt, row.Itbis, row.Total,
            row.IsReturn, row.RawStatus != 0, row.SellerName, row.CurrencyAbbreviation)).ToArray();
        // CXCREPDEBCRE001 totaliza IIf(Nulo=0, ..., 0).
        var active = lines.Where(line => !line.Cancelled).ToArray();
        return Result<CxcNotesReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, filter.From, filter.To, filter.NoteType,
            lines, active.Length, active.Sum(line => line.Taxed), active.Sum(line => line.Exempt),
            active.Sum(line => line.Itbis), active.Sum(line => line.Total)));
    }

    public async Task<Result<CxcOtherIncomeReport>> GetOtherIncomeAsync(CxcOtherIncomeFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcOtherIncomeReport>.Failure(validation);
        var rows = await queries.GetOtherIncomeAsync(filter, MaximumRows + 1, cancellationToken);
        if (rows.IsFailure) return Result<CxcOtherIncomeReport>.Failure(rows.Error);
        if (rows.Value!.Count > MaximumRows) return Result<CxcOtherIncomeReport>.Failure(TooLarge());
        var lines = rows.Value!.Select(row => new CxcOtherIncomeLine(row.Document, row.Date, row.Reference, row.Name, row.Concept,
            row.TypeDescription, PaymentMethod(row.Cash, row.Check, row.Card, row.Transfer), row.Total, row.RawStatus != 0,
            row.CurrencyAbbreviation)).ToArray();
        // CXCREPINGRESOS001/002 totalizan IIf(Nulo=1, 0, TotReg); el 002 agrupa por tipo de ingreso.
        var active = rows.Value!.Where(row => row.RawStatus == 0).ToArray();
        var types = active.GroupBy(row => row.TypeDescription)
            .Select(group => new CxcOtherIncomeType(group.Key, group.Count(), group.Sum(row => row.Total)))
            .OrderBy(type => type.TypeDescription, StringComparer.CurrentCultureIgnoreCase).ToArray();
        return Result<CxcOtherIncomeReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, filter.From, filter.To, lines, types,
            active.Length, active.Sum(row => row.Total), active.Sum(row => row.Cash), active.Sum(row => row.Check),
            active.Sum(row => row.Card), active.Sum(row => row.Transfer)));
    }

    public async Task<Result<CxcReturnedChecksReport>> GetReturnedChecksAsync(CxcReturnedChecksFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcReturnedChecksReport>.Failure(validation);
        var rows = await queries.GetReturnedChecksAsync(filter, MaximumRows + 1, cancellationToken);
        if (rows.IsFailure) return Result<CxcReturnedChecksReport>.Failure(rows.Error);
        if (rows.Value!.Count > MaximumRows) return Result<CxcReturnedChecksReport>.Failure(TooLarge());
        var lines = rows.Value!.Select(row => new CxcReturnedCheckLine(row.Document, row.Date, row.CheckNumber, row.CustomerId,
            row.CustomerName, row.BankName, row.AccountNumber, row.Concept, row.CheckAmount, row.Charge, row.Total, row.Balance,
            row.RawStatus != 0, row.CurrencyAbbreviation)).ToArray();
        var active = lines.Where(line => !line.Cancelled).ToArray();
        return Result<CxcReturnedChecksReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, filter.From, filter.To, lines,
            active.Length, active.Sum(line => line.CheckAmount), active.Sum(line => line.Charge), active.Sum(line => line.Total),
            active.Sum(line => line.Balance)));
    }

    public async Task<Result<CxcAdvancesReport>> GetAdvancesAsync(CxcAdvancesFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcAdvancesReport>.Failure(validation);
        var rows = await queries.GetAdvancesAsync(filter, MaximumRows + 1, cancellationToken);
        if (rows.IsFailure) return Result<CxcAdvancesReport>.Failure(rows.Error);
        if (rows.Value!.Count > MaximumRows) return Result<CxcAdvancesReport>.Failure(TooLarge());
        var applications = rows.Value!.Count == 0 ? [] : await queries.GetAdvanceApplicationsAsync(
            rows.Value!.Select(row => row.Document).ToArray(), cancellationToken) switch
        {
            { IsSuccess: true } found => found.Value!,
            _ => null
        };
        if (applications is null) return Result<CxcAdvancesReport>.Failure(Error.Failure("Cxc.ApplicationsUnavailable",
            "No se pudieron leer las aplicaciones de los cobros por adelantado."));
        var byAdvance = applications.ToLookup(application => application.AdvanceDocument, StringComparer.Ordinal);
        // CXCREPCOBROADELANTADO001: Monto y Balance; el balance es cxcdbfingresos.balreg, que pa_cxc_aplicar_depositos rebaja.
        var lines = rows.Value!.Select(row => new CxcAdvanceLine(row.Document, row.Date, row.Reference, row.CustomerId, row.Name,
            row.Concept, PaymentMethod(row.Cash, row.Check, row.Card, row.Transfer), row.Total, row.Total - row.Balance,
            row.Balance, row.RawStatus != 0, row.CurrencyAbbreviation,
            byAdvance[row.Document].OrderBy(application => application.Date).ThenBy(application => application.Document, StringComparer.Ordinal)
                .Select(application => new CxcAdvanceApplication(application.Document, application.Date, application.InvoiceNumber, application.Amount))
                .ToArray())).ToArray();
        var active = lines.Where(line => !line.Cancelled).ToArray();
        return Result<CxcAdvancesReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, filter.From, filter.To, lines,
            active.Length, active.Sum(line => line.Total), active.Sum(line => line.Applied), active.Sum(line => line.Balance)));
    }

    public async Task<Result<CxcDepositsReport>> GetDepositsAsync(CxcDepositsFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcDepositsReport>.Failure(validation);
        var rows = await queries.GetDepositsAsync(filter, MaximumRows + 1, cancellationToken);
        if (rows.IsFailure) return Result<CxcDepositsReport>.Failure(rows.Error);
        if (rows.Value!.Count > MaximumRows) return Result<CxcDepositsReport>.Failure(TooLarge());
        var lines = rows.Value!.Select(row => new CxcDepositLine(row.Number, row.Date, row.AccountNumber, row.BankName, row.Count,
            row.Cash, row.Check, row.Total, row.RawStatus != 0, row.CurrencyAbbreviation)).ToArray();
        var active = lines.Where(line => !line.Cancelled).ToArray();
        return Result<CxcDepositsReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, filter.From, filter.To, lines,
            active.Length, active.Sum(line => line.Cash), active.Sum(line => line.Check), active.Sum(line => line.Total)));
    }

    public async Task<Result<CxcFutureChecksReport>> GetFutureChecksAsync(CxcFutureChecksFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcFutureChecksReport>.Failure(validation);
        var rows = await queries.GetFutureChecksAsync(filter, MaximumRows + 1, cancellationToken);
        if (rows.IsFailure) return Result<CxcFutureChecksReport>.Failure(rows.Error);
        if (rows.Value!.Count > MaximumRows) return Result<CxcFutureChecksReport>.Failure(TooLarge());
        var lines = rows.Value!.Select(row => new CxcFutureCheckLine(row.Document, row.Date, row.DepositDate, row.CustomerId,
            row.CustomerName, row.CheckNumber, row.BankName, row.CashedBy, row.Total, row.RawStatus != 0, row.CurrencyAbbreviation)).ToArray();
        // CXCREPCHEQUESFUTUROS002 totaliza IIf(Nulo=1, 0, TotCob).
        var active = lines.Where(line => !line.Cancelled).ToArray();
        return Result<CxcFutureChecksReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, filter.From, filter.To, filter.DateField,
            lines, active.Length, active.Where(line => line.CashedBy.Length == 0).Sum(line => line.Total),
            active.Where(line => line.CashedBy.Length > 0).Sum(line => line.Total), active.Sum(line => line.Total)));
    }

    public async Task<Result<CxcCustomerDirectoryReport>> GetCustomerDirectoryAsync(CxcCustomerDirectoryFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcCustomerDirectoryReport>.Failure(validation);
        var rows = await queries.GetCustomerDirectoryAsync(filter, MaximumRows + 1, cancellationToken);
        if (rows.IsFailure) return Result<CxcCustomerDirectoryReport>.Failure(rows.Error);
        if (rows.Value!.Count > MaximumRows) return Result<CxcCustomerDirectoryReport>.Failure(TooLarge());
        var lines = rows.Value!.Select(row => new CxcCustomerDirectoryLine(row.CustomerId, row.Name, row.Rnc, row.Address,
            row.Phone, row.Cellphone, row.Email, row.CustomerType, row.City, row.Route, row.Sector, row.Condition,
            row.SellerName, row.CreditLimit, row.JoinedDate, row.PriceLevel, row.NcfTypeId, row.NoItbis == 0,
            row.Uncollectible != 0, row.RawStatus != 0, row.LastInvoiceDate, filter.GroupBy switch
            {
                "city" => row.City,
                "type" => row.CustomerType,
                "seller" => row.SellerName,
                "route" => row.Route,
                "priceLevel" => row.PriceLevel.ToString(System.Globalization.CultureInfo.InvariantCulture),
                _ => string.Empty
            })).ToArray();
        // CXCREPCLIENTES001 imprime el límite sólo cuando nulo=0; los anulados permanecen en el listado.
        var active = lines.Where(line => !line.Cancelled).ToArray();
        return Result<CxcCustomerDirectoryReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, filter.GroupBy, lines,
            active.Length, active.Sum(line => line.CreditLimit)));
    }

    public async Task<Result<CxcPaymentAgreementsReport>> GetPaymentAgreementsAsync(CxcPaymentAgreementsFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<CxcPaymentAgreementsReport>.Failure(validation);
        var rows = await queries.GetPaymentAgreementsAsync(filter, MaximumRows + 1, cancellationToken);
        if (rows.IsFailure) return Result<CxcPaymentAgreementsReport>.Failure(rows.Error);
        if (rows.Value!.Count > MaximumRows) return Result<CxcPaymentAgreementsReport>.Failure(TooLarge());
        var lines = rows.Value!.Select(row => new CxcPaymentAgreementLine(row.Number, row.CustomerId, row.CustomerName,
            row.Date, row.Note, row.Shift switch { 1 => "Día", 2 => "Mañana", _ => "Tarde" }, row.Amount,
            row.RawStatus != 0, row.RawSituation)).ToArray();
        var active = lines.Where(line => !line.Cancelled).ToArray();
        return Result<CxcPaymentAgreementsReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime, filter.From, filter.To,
            lines, active.Length, active.Sum(line => line.Amount)));
    }

    private static CxcBalanceCustomer Customer(CxcBalanceRow[] rows, DateTime asOf)
    {
        var first = rows[0];
        var documents = rows.OrderBy(row => row.Date).ThenBy(row => row.Document, StringComparer.Ordinal)
            .Select(row => new CxcBalanceDocument(row.Document, row.Date, row.DueDate, row.Reference, row.Ncf, row.RecordType,
                CxcTiposRegistro.Describir(row.RecordType), row.Days, row.Total, row.Balance, row.FutureCheck,
                IsOverdue(row.DueDate, asOf)))
            .ToArray();
        var balance = documents.Sum(document => document.Balance);
        var overdue = documents.Where(document => document.Overdue).Sum(document => document.Balance);
        return new(first.CustomerId, first.CustomerName, first.Phone, first.Cellphone, first.Address, first.Rnc,
            first.SellerName, first.RouteName, first.LastPaymentNumber, first.LastPaymentDate, first.LastPaymentAmount,
            documents, balance, overdue, balance - overdue,
            CxcAging.Of(documents.Select(document => (document.Days, document.Balance))), first.SellerId, first.RouteId);
    }

    private static bool IsOverdue(DateTime? dueDate, DateTime asOf) => dueDate is { } due && due.Date < asOf;

    private static string MovementType(CxcMovementRow row) => row.Kind switch
    {
        1 => CxcTiposRegistro.Describir(row.RecordType ?? 0),
        2 => "Cobro",
        3 => "Nota de débito",
        4 => "Nota de crédito",
        5 => "Cobro adelantado aplicado",
        _ => $"Movimiento {row.Kind}"
    };

    private static string PaymentMethod(decimal cash, decimal check, decimal card, decimal transfer)
    {
        var methods = new List<string>(4);
        if (cash != 0) methods.Add("Efectivo");
        if (check != 0) methods.Add("Cheque");
        if (card != 0) methods.Add("Tarjeta");
        if (transfer != 0) methods.Add("Transferencia");
        return string.Join(" / ", methods);
    }

    private static Error TooLarge() => Error.Validation("Cxc.ReportTooLarge",
        $"El reporte supera {MaximumRows} registros. Reduzca el rango o agregue filtros.");
}
