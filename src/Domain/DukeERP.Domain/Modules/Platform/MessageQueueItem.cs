namespace DukeERP.Domain.Modules.Platform;

public sealed record MessageQueueItem(
    string Destinatario,
    string Asunto,
    string Estado,
    int Intentos,
    string? Error);
