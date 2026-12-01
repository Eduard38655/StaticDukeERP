namespace DukeERP.Domain.Modules.Platform;

public sealed record OperationalContext(
    string Usuario,
    string Sucursal,
    string Terminal,
    string? Moneda,
    bool Validado);
