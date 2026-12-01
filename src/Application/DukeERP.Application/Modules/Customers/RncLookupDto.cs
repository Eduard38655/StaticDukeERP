namespace DukeERP.Application.Modules.Customers;

public sealed record RncLookupDto
{
    public string RncNormalizado { get; init; } = string.Empty;
    public ClienteExistenteDto? ClienteExistente { get; init; }
    public IReadOnlyList<ClienteExistenteDto> ClientesEncontrados { get; init; } = [];
    public DgiiRncDto? Dgii { get; init; }
}

public sealed record ClienteExistenteDto
{
    public int Codcli { get; init; }
    public string Nomcli { get; init; } = string.Empty;
    public string Rnccli { get; init; } = string.Empty;
    public decimal Limcre { get; init; }
    public string Fuente { get; init; } = string.Empty;
}

public sealed record DgiiRncDto
{
    public string NombreEmpresa { get; init; } = string.Empty;
    public string? Estatus { get; init; }
}
