namespace DukeERP.Domain.Entities;

public sealed class ElectronicFiscalDocumentDto
{
    public int IdRegistro { get; init; }
    public string Documento { get; init; } = string.Empty;
    public string? TrackId { get; init; }
    public int IdEncf { get; init; }
    public string Origen { get; init; } = string.Empty;
    public string Estado { get; init; } = string.Empty;
    public string Encf { get; init; } = string.Empty;
    public string Url { get; init; } = string.Empty;
    public string? Mensaje { get; init; }
    public DateTime Fecha { get; init; }
    public DateTime? FechaUltimaActualizacion { get; init; }
    public DateTime? FechaFirma { get; init; }
    public DateTime? FechaRecepcion { get; init; }
}
