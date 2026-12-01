namespace DukeERP.Domain.Entities;

public sealed record InvdbfCompraCompletaDto(
    InvdbfComprasDto Compra,
    IReadOnlyList<InvdbfDetComprasDto> Detalles);
