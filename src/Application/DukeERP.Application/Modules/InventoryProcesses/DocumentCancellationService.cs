using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.InventoryProcesses;

/// <summary>
/// Anulación de compras, devoluciones de compras, facturas y conduces mediante sus procedimientos *_cancelacion
/// existentes, sin corregir sus defectos (ver spec). El actor procede del usuario autenticado, nunca del cuerpo.
/// </summary>
public sealed class DocumentCancellationService(
    IPurchasingProcessStore store,
    IProcedureExecutor executor,
    IOperationalContextAccessor contextAccessor)
{
    public async Task<Result<DocumentCanceled>> CancelAsync(CancellableDocument document, string number, CancelDocumentCommand command,
        CancellationToken cancellationToken = default)
    {
        var prefix = Prefix(document);
        if (!ProcessRules.ValidCancellation(number, command))
            return Result<DocumentCanceled>.Failure(Error.Validation($"{prefix}.InvalidCancellation",
                "Revise número, fecha y motivo obligatorio (máximo 100 caracteres)."));
        var actor = ProcessRules.ResolveActor(contextAccessor);
        if (!actor.IsSuccess) return Result<DocumentCanceled>.Failure(actor.Error);
        number = number.Trim();
        var header = await store.GetCancellationHeaderAsync(document, number, cancellationToken);
        if (PurchasingProcessService.IdentityError(header?.Count ?? 0, prefix, "el documento") is { } identity)
            return Result<DocumentCanceled>.Failure(identity);
        if (header!.RawStatus != 0)
            return Result<DocumentCanceled>.Failure(Error.Conflict($"{prefix}.AlreadyCanceled", "El documento ya está anulado."));
        var branch = header.BranchId is > 0 and <= 255 ? header.BranchId.Value : actor.Value!.Branch;
        var reason = command.Reason.Trim();
        var parameters = new List<ProcedureParameter>
        {
            ProcedureParameter.Text(NumberParameter(document), number, 10),
        };
        if (document == CancellableDocument.DeliveryNote)
            parameters.Add(ProcedureParameter.Text("Numfac", header.Reference, 10));
        parameters.Add(ProcedureParameter.Text("Notcan", reason, 100));
        parameters.Add(ProcedureParameter.Date("Feccan", command.Date));
        parameters.Add(ProcedureParameter.WholeNumber("Usucan", actor.Value!.UserId));
        if (document != CancellableDocument.PurchaseReturn)
            parameters.Add(ProcedureParameter.TinyInt("Codanu", command.CancellationTypeId));
        parameters.Add(ProcedureParameter.TinyInt("Sucursal", branch));
        if (document == CancellableDocument.PurchaseReturn)
            parameters.Add(ProcedureParameter.Text("Refdev", header.Reference, 10));

        var outcome = await executor.ExecuteAsync(new ProcedureCall(Procedure(document), parameters, $"DukeERP:cancel:{prefix}",
            $"SELECT COUNT(*) FROM {Table(document)} WHERE {NumberColumn(document)} = @Number AND nulo = 1;", null), cancellationToken);
        var result = ProcessRules.Interpret(outcome, prefix, number);
        return result.IsSuccess
            ? Result<DocumentCanceled>.Success(new(number, command.Date, reason))
            : Result<DocumentCanceled>.Failure(result.Error);
    }

    public static string Procedure(CancellableDocument document) => document switch
    {
        CancellableDocument.Purchase => "dbo.pa_Inv_compras_cancelacion",
        CancellableDocument.PurchaseReturn => "dbo.pa_Inv_devoluciones_compras_cancelacion",
        CancellableDocument.Invoice => "dbo.pa_inv_factura_cancelacion",
        _ => "dbo.pa_inv_conduces_cancelacion",
    };

    private static string Prefix(CancellableDocument document) => document switch
    {
        CancellableDocument.Purchase => "Purchases",
        CancellableDocument.PurchaseReturn => "PurchaseReturns",
        CancellableDocument.Invoice => "Invoices",
        _ => "DeliveryNotes",
    };

    private static string NumberParameter(CancellableDocument document) => document switch
    {
        CancellableDocument.PurchaseReturn => "Numdev",
        CancellableDocument.DeliveryNote => "Numcon",
        _ => "Numfac",
    };

    private static string Table(CancellableDocument document) => document switch
    {
        CancellableDocument.Purchase => "dbo.invdbfcompras",
        CancellableDocument.PurchaseReturn => "dbo.invdbfdevcompras",
        CancellableDocument.Invoice => "dbo.invdbfventas",
        _ => "dbo.invdbfconduces",
    };

    private static string NumberColumn(CancellableDocument document) => document switch
    {
        CancellableDocument.PurchaseReturn => "numdev",
        CancellableDocument.DeliveryNote => "numcon",
        _ => "numfac",
    };
}
