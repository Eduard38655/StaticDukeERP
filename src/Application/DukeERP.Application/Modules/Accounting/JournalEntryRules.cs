using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Accounting;

namespace DukeERP.Application.Modules.Accounting;

/// <summary>
/// Reglas comunes de los asientos que se envían a pa_con_registros (crear, modificar, posteo de balance inicial).
/// El SP solo valida totales del encabezado; aquí se validan también las líneas antes de construir el XML.
/// </summary>
public static class JournalEntryRules
{
    public const int ReferenceMaxLength = 15;
    public const int ConceptMaxLength = 70;
    public const int ExtraConceptMaxLength = 100;
    public const int NcfMaxLength = 19;
    public const int AccountMaxLength = 25;

    public static Result ValidateLines(IReadOnlyList<JournalEntryLine>? lineas)
    {
        if (lineas is null || lineas.Count == 0)
        {
            return Result.Failure(Error.Validation("Accounting.JournalEntryEmpty",
                "El asiento contable debe tener al menos una línea de detalle."));
        }

        if (lineas.Any(linea => linea is null || string.IsNullOrWhiteSpace(linea.Cuenta)
            || linea.Cuenta.Trim().Length > AccountMaxLength))
        {
            return Result.Failure(Error.Validation("Accounting.JournalEntryAccountRequired",
                "Cada renglón debe indicar una cuenta contable de hasta 25 caracteres."));
        }

        if (lineas.Any(linea => linea.Debito < 0 || linea.Credito < 0 || (linea.Debito > 0 && linea.Credito > 0)))
        {
            return Result.Failure(Error.Validation("Accounting.JournalEntryLineAmount",
                "Cada renglón lleva un débito o un crédito positivo, nunca ambos ni negativos."));
        }

        if (lineas.Any(linea => decimal.Round(linea.Debito, 2) != linea.Debito ||
            decimal.Round(linea.Credito, 2) != linea.Credito))
        {
            return Result.Failure(Error.Validation("Accounting.JournalEntryAmountPrecision",
                "Los débitos y créditos del asiento deben expresarse exactamente en centavos."));
        }

        decimal debitos;
        decimal creditos;
        try
        {
            debitos = lineas.Sum(linea => linea.Debito);
            creditos = lineas.Sum(linea => linea.Credito);
        }
        catch (OverflowException)
        {
            return Result.Failure(Error.Validation("Accounting.JournalEntryAmountOutOfRange",
                "Los importes del asiento exceden el rango permitido."));
        }

        // numeric(18,2) del encabezado.
        if (debitos >= 10_000_000_000_000_000m)
        {
            return Result.Failure(Error.Validation("Accounting.JournalEntryAmountOutOfRange",
                "Los importes del asiento exceden el rango permitido."));
        }

        if (debitos != creditos)
        {
            return Result.Failure(Error.Validation("Accounting.JournalEntryUnbalanced",
                "Los débitos y créditos del asiento contable no cuadran."));
        }

        if (debitos <= 0)
        {
            return Result.Failure(Error.Validation("Accounting.JournalEntryEmptyAmount",
                "El asiento contable no puede tener un monto total igual a cero."));
        }

        if (lineas.GroupBy(linea => linea.Orden).Any(grupo => grupo.Count() > 1) || lineas.Any(linea => linea.Orden <= 0))
        {
            return Result.Failure(Error.Validation("Accounting.JournalEntryLineOrder",
                "El orden de los renglones debe ser positivo y no repetirse."));
        }

        return Result.Success();
    }

    public static Result ValidateHeaderTexts(string? referencia, string? concepto, string? concepto2, string? concepto3, string? ncf)
    {
        if (string.IsNullOrWhiteSpace(concepto))
        {
            return Result.Failure(Error.Validation("Accounting.JournalEntryConceptRequired", "El concepto del asiento es obligatorio."));
        }

        if ((referencia?.Trim().Length ?? 0) > ReferenceMaxLength || concepto.Trim().Length > ConceptMaxLength
            || (concepto2?.Trim().Length ?? 0) > ExtraConceptMaxLength || (concepto3?.Trim().Length ?? 0) > ExtraConceptMaxLength
            || (ncf?.Trim().Length ?? 0) > NcfMaxLength)
        {
            return Result.Failure(Error.Validation("Accounting.JournalEntryFieldLength",
                "Referencia (15), concepto (70), conceptos adicionales (100) o NCF (19) exceden su longitud."));
        }

        return Result.Success();
    }

    public static Error? PeriodError(PeriodLookupStatus status, string momento) => status switch
    {
        PeriodLookupStatus.Activo => null,
        PeriodLookupStatus.NoExiste => Error.Validation("Accounting.PeriodNotFound",
            $"La fecha {momento} no pertenece a ningún período contable registrado."),
        PeriodLookupStatus.Cerrado => Error.Validation("Accounting.PeriodClosed",
            $"El período contable de la fecha {momento} está cerrado."),
        _ => Error.Validation("Accounting.PeriodStatusUnknown",
            $"No se pudo confirmar que el período contable de la fecha {momento} esté abierto.")
    };
}
