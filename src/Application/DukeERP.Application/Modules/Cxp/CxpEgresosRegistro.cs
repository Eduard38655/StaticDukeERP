using DukeERP.Domain.Entities;

namespace DukeERP.Application.Modules.Cxp;

public sealed record CxpEgresosRegistro(
    CxpdbfegresosDto Egreso,
    CxpEgresosCalculos Calculos);