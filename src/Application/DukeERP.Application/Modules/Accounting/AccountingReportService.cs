using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Accounting;

public sealed record AccountingJournalReport(DateTime GeneratedAt, DateOnly From, DateOnly To,
    IReadOnlyList<AccountingJournalDetail> Documents, decimal TotalDebits, decimal TotalCredits);

public interface IAccountingReports
{
    Task<Result<AccountingJournalReport>> GetJournalAsync(AccountingHistoryFilter filter, CancellationToken cancellationToken = default);
}

public sealed class AccountingReportService(IAccountingReadQueries queries) : IAccountingReports
{
    private const int MaximumDocuments = 50;

    public async Task<Result<AccountingJournalReport>> GetJournalAsync(
        AccountingHistoryFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } validation) return Result<AccountingJournalReport>.Failure(validation);
        var bounded = filter with { Page = 1, PageSize = MaximumDocuments + 1 };
        var selection = await queries.GetHistoryAsync(bounded, cancellationToken);
        if (selection.IsFailure) return Result<AccountingJournalReport>.Failure(selection.Error);
        if (selection.Value!.TotalItems > MaximumDocuments)
            return Result<AccountingJournalReport>.Failure(Error.Validation("Accounting.ReportTooLarge",
                "El reporte admite hasta 50 asientos. Reduzca el rango o los filtros para imprimirlo completo."));
        var documents = new List<AccountingJournalDetail>();
        foreach (var header in selection.Value.Items)
        {
            var detail = await queries.GetDetailAsync(header.Number, cancellationToken);
            if (detail.IsFailure) return Result<AccountingJournalReport>.Failure(detail.Error);
            if (detail.Value!.Header != header) return Result<AccountingJournalReport>.Failure(Changed());
            documents.Add(detail.Value);
        }
        var latest = await queries.GetHistoryAsync(bounded, cancellationToken);
        if (latest.IsFailure) return Result<AccountingJournalReport>.Failure(latest.Error);
        if (latest.Value!.TotalItems != selection.Value.TotalItems || !latest.Value.Items.SequenceEqual(selection.Value.Items))
            return Result<AccountingJournalReport>.Failure(Changed());
        // These totals reproduce the report expression IIf(Nulo=0,MonDeb/MonCre,0).
        var active = documents.Where(document => document.Header.RawCancellationStatus == 0).ToArray();
        return Result<AccountingJournalReport>.Success(new(DateTime.UtcNow, filter.From, filter.To,
            documents.OrderBy(document => document.Header.Date).ThenBy(document => document.Header.Number, StringComparer.Ordinal).ToArray(),
            active.Sum(document => document.DetailDebits), active.Sum(document => document.DetailCredits)));
    }

    private static Error Changed() => Error.Conflict("Accounting.ChangedDuringRead",
        "Los asientos cambiaron durante la preparación del reporte. Vuelva a consultarlo.");
}
