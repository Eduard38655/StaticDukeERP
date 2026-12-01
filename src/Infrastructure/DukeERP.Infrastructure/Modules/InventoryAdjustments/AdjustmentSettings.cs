namespace DukeERP.Infrastructure.Modules.InventoryAdjustments;

public sealed record AdjustmentSettings
{
    // Decisión del propietario (2026-11-05): la anulación usa dbo.pa_inv_ajustes_cancelacion tal cual, con sus
    // defectos documentados (Candev en vez de Canven, dirección no invertida). Activada por defecto; se puede
    // desactivar con InventoryAdjustments:CancellationEnabled=false. No se ejecuta 01-fix-cancellation.sql.
    public bool CancellationEnabled { get; init; } = true;
}
