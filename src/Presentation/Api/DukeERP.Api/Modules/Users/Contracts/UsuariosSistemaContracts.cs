namespace DukeERP.Api.Modules.Users.Contracts;

/// <summary>Alta de usuario del sistema para un empleado. La clave temporal nunca se devuelve ni se registra.</summary>
public sealed record CrearUsuarioSistemaRequest(int Codigo, string? Usuario, string? ClaveTemporal, string? Confirmacion);

public sealed record RestablecerClaveRequest(string? ClaveTemporal, string? Confirmacion);
