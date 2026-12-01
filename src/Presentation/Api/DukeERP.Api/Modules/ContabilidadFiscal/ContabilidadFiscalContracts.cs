using System.Globalization;
using System.Security.Claims;
using DukeERP.Api.Modules.Accounting.Contracts;
using DukeERP.Application.Modules.Accounting;

namespace DukeERP.Api.Modules.ContabilidadFiscal;

public sealed record UpdateJournalEntryRequest(
    DateTime Fecha,
    string? Referencia,
    string Concepto,
    string? Concepto2,
    string? Concepto3,
    string? NumeroNcf,
    IReadOnlyList<JournalEntryLineRequest> Lineas);

public sealed record CancelRequest(string Motivo);

public sealed record AccountRequest(string? Codigo, string? Descripcion, string? CuentaControl, int Tipo, int Naturaleza,
    decimal DebitoInicial, decimal CreditoInicial)
{
    public AccountWriteCommand ToCommand(string? code) => new(code ?? "", Descripcion ?? "", CuentaControl ?? "", Tipo, Naturaleza,
        DebitoInicial, CreditoInicial);
}

public sealed record EntryTypeRequest(string? Codigo, string? Descripcion, bool PermiteModificar, int Orden)
{
    public EntryTypeWriteCommand ToCommand(string? code) => new(code ?? "", Descripcion ?? "", PermiteModificar, Orden);
}

public sealed record GeneratePeriodRequest(int Numero, DateOnly FechaInicial);

public sealed record OpeningBalanceRequest(DateTime Fecha, string? Concepto);

public sealed record FiscalPeriodRequest(string? Periodo);

public sealed record CreateFiscalSequenceRequest(DateTime FechaSolicitud, string? NumeroSolicitud, string? NumeroAutorizacion,
    string? TipoNcf, string? Serie, int Inicio, int Fin, DateTime FechaVencimiento);

public sealed record UpdateFiscalSequenceRequest(string? NumeroSolicitud, string? NumeroAutorizacion, int Fin, DateTime FechaVencimiento);

internal static class ActorClaims
{
    public static int? Actor(ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out var actor)
        && actor > 0 ? actor : null;
}
