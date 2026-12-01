namespace DukeERP.Domain.Modules.Accounting;

public sealed record Account(
    string Codigo,
    string Descripcion,
    int Tipo,
    int Naturaleza,
    int Grupo,
    int Nivel);
