using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.NCF;

/// <summary>800 Secuencia NCF: alta de un rango e-CF autorizado por la DGII.</summary>
public sealed record CreateFiscalSequenceCommand(DateTime FechaSolicitud, string NumeroSolicitud, string NumeroAutorizacion,
    string TipoNcf, string Serie, int Inicio, int Fin, DateTime FechaVencimiento, int Usuario);

/// <summary>Modificación de datos administrativos de un rango existente (sin SP: escritura Dapper con bloqueo).</summary>
public sealed record UpdateFiscalSequenceCommand(int IdRegistro, string NumeroSolicitud, string NumeroAutorizacion,
    int Fin, DateTime FechaVencimiento, int Usuario);

/// <summary>Estado de un rango releído bajo bloqueo.</summary>
public sealed record FiscalSequenceState(int IdRegistro, string TipoNcf, string Serie, int Inicio, int Fin, int Secuencia,
    int Nulo, DateTime Fecha, int Coincidencias);

public interface IFiscalSequenceStore
{
    /// <summary>Bloquea, comprueba solapamientos con <paramref name="guard"/> y llama a pa_ncf_encf_registro_secuencia.</summary>
    Task<Result<int>> CreateAsync(CreateFiscalSequenceCommand command, Func<IReadOnlyList<FiscalSequenceState>, Result> guard,
        CancellationToken cancellationToken = default);

    Task<Result> UpdateAsync(UpdateFiscalSequenceCommand command, Func<FiscalSequenceState?, IReadOnlyList<FiscalSequenceState>, Result> guard,
        CancellationToken cancellationToken = default);
}

public interface IFiscalSequenceService
{
    Task<Result<int>> CreateAsync(CreateFiscalSequenceCommand command, CancellationToken cancellationToken = default);
    Task<Result> UpdateAsync(UpdateFiscalSequenceCommand command, CancellationToken cancellationToken = default);
}

public sealed class FiscalSequenceService(IFiscalSequenceStore store) : IFiscalSequenceService
{
    public async Task<Result<int>> CreateAsync(CreateFiscalSequenceCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Usuario <= 0) return Result<int>.Failure(Error.Unauthorized("Fiscal.ActorRequired", "No se pudo identificar al usuario."));
        if (string.IsNullOrWhiteSpace(command.TipoNcf) || command.TipoNcf.Trim().Length != 2 || !command.TipoNcf.Trim().All(char.IsDigit))
            return Result<int>.Failure(Invalid("El tipo de comprobante debe tener dos dígitos (p. ej. 31)."));
        if (string.IsNullOrWhiteSpace(command.Serie) || command.Serie.Trim().Length != 1)
            return Result<int>.Failure(Invalid("La serie debe ser una letra (p. ej. E)."));
        // pa_ncf_encf_registro_secuencia lee número de solicitud/autorización como varchar(10) aunque la tabla admite 15:
        // se rechaza más de 10 para no truncar en silencio (defecto heredado documentado).
        if (command.NumeroSolicitud?.Trim().Length > 10 || command.NumeroAutorizacion?.Trim().Length > 10)
            return Result<int>.Failure(Invalid("Los números de solicitud y autorización admiten hasta 10 caracteres."));
        if (RangeError(command.Inicio, command.Fin) is { } range) return Result<int>.Failure(range);
        if (command.FechaSolicitud.Year < 1753 || command.FechaVencimiento.Date < command.FechaSolicitud.Date)
            return Result<int>.Failure(Invalid("La fecha de vencimiento no puede ser anterior a la fecha de solicitud."));
        var normalized = command with
        {
            TipoNcf = command.TipoNcf.Trim(), Serie = command.Serie.Trim().ToUpperInvariant(),
            NumeroSolicitud = command.NumeroSolicitud?.Trim() ?? "", NumeroAutorizacion = command.NumeroAutorizacion?.Trim() ?? ""
        };
        return await store.CreateAsync(normalized, existing => NoOverlap(existing, null, normalized.Inicio, normalized.Fin), cancellationToken);
    }

    public async Task<Result> UpdateAsync(UpdateFiscalSequenceCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Usuario <= 0) return Result.Failure(Error.Unauthorized("Fiscal.ActorRequired", "No se pudo identificar al usuario."));
        if (command.NumeroSolicitud?.Trim().Length > 15 || command.NumeroAutorizacion?.Trim().Length > 15)
            return Result.Failure(Invalid("Los números de solicitud y autorización admiten hasta 15 caracteres."));
        var normalized = command with { NumeroSolicitud = command.NumeroSolicitud?.Trim() ?? "", NumeroAutorizacion = command.NumeroAutorizacion?.Trim() ?? "" };
        return await store.UpdateAsync(normalized, (current, existing) =>
        {
            if (current is null) return Result.Failure(Error.NotFound("Fiscal.SequenceNotFound", "No se encontró el rango de comprobantes."));
            if (current.Coincidencias > 1) return Result.Failure(Error.Conflict("Fiscal.AmbiguousIdentity", "El identificador del rango está repetido."));
            if (current.Nulo != 0) return Result.Failure(Error.Conflict("Fiscal.SequenceCancelled", "El rango está anulado."));
            if (RangeError(current.Inicio, normalized.Fin) is { } range) return Result.Failure(range);
            if (normalized.Fin < current.Secuencia)
                return Result.Failure(Invalid($"El final no puede ser menor que el último comprobante usado ({current.Secuencia})."));
            if (normalized.FechaVencimiento.Date < current.Fecha.Date)
                return Result.Failure(Invalid("La fecha de vencimiento no puede ser anterior a la fecha de solicitud."));
            return NoOverlap(existing.Where(item => item.TipoNcf == current.TipoNcf && item.Serie == current.Serie).ToArray(),
                current.IdRegistro, current.Inicio, normalized.Fin);
        }, cancellationToken);
    }

    public static Result NoOverlap(IReadOnlyList<FiscalSequenceState> existing, int? excluding, int inicio, int fin) =>
        existing.Any(item => item.Nulo == 0 && item.IdRegistro != excluding && item.Inicio <= fin && inicio <= item.Fin)
            ? Result.Failure(Error.Conflict("Fiscal.SequenceOverlap", "El rango se solapa con otro rango activo del mismo tipo y serie."))
            : Result.Success();

    private static Error? RangeError(int inicio, int fin) => inicio < 1 || fin < inicio
        ? Invalid("El rango debe iniciar en 1 o más y el final no puede ser menor que el inicio.")
        : null;

    private static Error Invalid(string message) => Error.Validation("Fiscal.InvalidSequence", message);
}
