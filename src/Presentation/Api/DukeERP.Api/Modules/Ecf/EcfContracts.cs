namespace DukeERP.Api.Modules.Ecf;

/// <summary>Aprobación (true) o rechazo comercial de un e-CF recibido; el rechazo exige motivo.</summary>
public sealed record EcfAprobacionRequest(bool Aprobado, string? Motivo);
