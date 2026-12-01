namespace DukeERP.Application.Modules.Cxp;

public sealed record CxpEgresosPagina(
    IReadOnlyList<CxpEgresosRegistro> Items,
    int Page,
    int PageSize,
    int TotalItems,
    int TotalPages,
    CxpEgresosCalculos Calculos);
