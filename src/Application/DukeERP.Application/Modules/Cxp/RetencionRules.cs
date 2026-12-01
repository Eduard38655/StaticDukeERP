using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Entities;

namespace DukeERP.Application.Modules.Cxp;

/// <summary>
/// Reglas de dbo.ncfdbftiposretencion (codtip int, destip nvarchar(150), nulo int): catálogo DGII de tipos de
/// retención de ISR que se asigna al suplidor (cxpdbfsuplidor.codtipret), al registro de facturas
/// (cxpdbfregistros.codtipret) y al detalle 606. El legacy no tiene programa propio: se autoriza con 64 SUPLIDORES,
/// el archivo donde se asigna [inferido]; la consulta también con 68/79 (registro de facturas).
/// </summary>
public static class RetencionRules
{
    public const int ProgramaSuplidores = 64;

    public static Error? Validar(NcfdbftiposretencionDto retencion)
    {
        ArgumentNullException.ThrowIfNull(retencion);
        var descripcion = retencion.destip?.Trim() ?? string.Empty;
        if (descripcion.Length is 0 or > 150)
            return Error.Validation("Retenciones.Descripcion", "La descripción es obligatoria y admite hasta 150 caracteres.");
        if (retencion.nulo is not (0 or 1))
            return Error.Validation("Retenciones.Estado", "El estado debe ser 0 (activa) o 1 (inactiva).");
        if (retencion.codtip < 0)
            return Error.Validation("Retenciones.Codigo", "El código no puede ser negativo.");
        return null;
    }

    public static NcfdbftiposretencionDto Normalizar(NcfdbftiposretencionDto retencion)
    {
        ArgumentNullException.ThrowIfNull(retencion);
        return retencion with { destip = retencion.destip?.Trim() ?? string.Empty };
    }
}
