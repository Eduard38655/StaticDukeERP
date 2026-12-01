using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Accounting;

namespace DukeERP.Application.Modules.Accounting;

public sealed class AccountingCommandService : IAccountingCommands
{
    private readonly IAccountingQueries _queries;
    private readonly IJournalEntryWriter _writer;
    private readonly IFiscalCloseWriter _fiscalCloseWriter;

    public AccountingCommandService(
        IAccountingQueries queries,
        IJournalEntryWriter writer,
        IFiscalCloseWriter fiscalCloseWriter)
    {
        ArgumentNullException.ThrowIfNull(queries);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(fiscalCloseWriter);
        _queries = queries;
        _writer = writer;
        _fiscalCloseWriter = fiscalCloseWriter;
    }

    public async Task<Result<string>> CreateJournalEntryAsync(
        CreateJournalEntryCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var balanceCheck = ValidateBalance(command.Lineas);
        if (balanceCheck.IsFailure)
        {
            return Result<string>.Failure(balanceCheck.Error);
        }

        var periodStatus = await _queries.GetPeriodStatusAsync(command.Fecha, cancellationToken);
        switch (periodStatus)
        {
            case PeriodLookupStatus.NoExiste:
                return Result<string>.Failure(Error.Validation(
                    "Accounting.PeriodNotFound",
                    "La fecha del asiento no pertenece a ningún período contable registrado."));
            case PeriodLookupStatus.Cerrado:
                return Result<string>.Failure(Error.Validation(
                    "Accounting.PeriodClosed",
                    "El período contable de la fecha indicada está cerrado y no acepta nuevos asientos."));
            case PeriodLookupStatus.Activo:
                break;
            default:
                return Result<string>.Failure(Error.Validation(
                    "Accounting.PeriodStatusUnknown",
                    "No se pudo confirmar que el período contable esté abierto."));
        }

        return await _writer.ExecuteAsync(command, cancellationToken);
    }

    public async Task<Result<FiscalClose>> CreateFiscalCloseAsync(
        CreateFiscalCloseCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var existePeriodo = await _queries.PeriodExistsAsync(command.Periodo, cancellationToken);
        if (!existePeriodo)
        {
            return Result<FiscalClose>.Failure(Error.Validation(
                "Accounting.PeriodNotFound",
                "El período fiscal indicado no existe."));
        }

        var yaCerrado = await _queries.HasFiscalCloseAsync(command.Periodo, cancellationToken);
        if (yaCerrado)
        {
            return Result<FiscalClose>.Failure(Error.Conflict(
                "Accounting.FiscalCloseAlreadyExists",
                "Ya existe un cierre fiscal registrado para este período."));
        }

        return await _fiscalCloseWriter.ExecuteAsync(command, cancellationToken);
    }

    private static Result ValidateBalance(IReadOnlyList<JournalEntryLine>? lineas)
    {
        if (lineas is null || lineas.Count == 0)
        {
            return Result.Failure(Error.Validation(
                "Accounting.JournalEntryEmpty",
                "El asiento contable debe tener al menos una línea de detalle."));
        }

        if (lineas.Any(linea => decimal.Round(linea.Debito, 2) != linea.Debito ||
            decimal.Round(linea.Credito, 2) != linea.Credito))
        {
            return Result.Failure(Error.Validation(
                "Accounting.JournalEntryAmountPrecision",
                "Los débitos y créditos del asiento deben expresarse exactamente en centavos."));
        }

        decimal totalDebitos;
        decimal totalCreditos;
        try
        {
            totalDebitos = lineas.Sum(linea => linea.Debito);
            totalCreditos = lineas.Sum(linea => linea.Credito);
        }
        catch (OverflowException)
        {
            return Result.Failure(Error.Validation(
                "Accounting.JournalEntryAmountOutOfRange",
                "Los importes del asiento exceden el rango permitido."));
        }

        if (totalDebitos != totalCreditos)
        {
            return Result.Failure(Error.Validation(
                "Accounting.JournalEntryUnbalanced",
                "Los débitos y créditos del asiento contable no cuadran."));
        }

        if (totalDebitos <= 0)
        {
            return Result.Failure(Error.Validation(
                "Accounting.JournalEntryEmptyAmount",
                "El asiento contable no puede tener un monto total igual a cero."));
        }

        return Result.Success();
    }
}
