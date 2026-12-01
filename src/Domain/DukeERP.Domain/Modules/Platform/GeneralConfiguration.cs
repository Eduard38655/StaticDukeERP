namespace DukeERP.Domain.Modules.Platform;

public sealed record GeneralConfiguration(
    string Empresa,
    string MonedaBase,
    decimal TasaDolar);
