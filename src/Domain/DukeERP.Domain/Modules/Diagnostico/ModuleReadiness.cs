namespace DukeERP.Domain.Modules.Diagnostico;

public sealed record ModuleReadiness(
    string Modulo,
    IReadOnlyCollection<string> Bloqueos,
    IReadOnlyCollection<string> Dependencias,
    CondicionInicio CondicionInicio);
