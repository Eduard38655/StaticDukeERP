using System.Globalization;
using System.Xml.Linq;
using DukeERP.Application.Modules.InventoryAdjustments;
using DukeERP.Domain.Modules.InventoryAdjustments;

namespace DukeERP.Infrastructure.Modules.InventoryAdjustments;

public static class AdjustmentXml
{
    public static string Build(CreateAdjustmentCommand command, int userId, int branch, int direction)
    {
        ArgumentNullException.ThrowIfNull(command);
        var total = command.Lines.Sum(line => AdjustmentRules.Round(line.Quantity * line.UnitPrice));
        return new XElement("Encabezado",
            new XElement("Fecaju", command.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new XElement("Nomcli", string.Empty),
            new XElement("Comaju", command.Comment.Trim()),
            new XElement("Refaju", command.Reference.Trim()),
            new XElement("Tipo_ajuste", direction == 1 ? "Ajuste Entrada" : "Ajuste Salida"),
            new XElement("Codaju", command.TypeId),
            new XElement("Codusu", userId),
            new XElement("Sucursal", branch),
            new XElement("Codalm", command.WarehouseId),
            new XElement("EntradaSalida", direction),
            new XElement("Totaju", total), new XElement("Subtot", total),
            new XElement("Totcos", total), new XElement("Totitb", 0),
            new XElement("Codtra", string.Empty), new XElement("Sistema", 1),
            command.Lines.Select((line, index) => new XElement("Detalle",
                new XElement("Codpro", line.ProductId), new XElement("Coduni", line.UnitId),
                new XElement("Canven", line.Quantity), new XElement("Cantidad", line.Quantity),
                new XElement("Preven", line.UnitPrice), new XElement("Precio", line.UnitPrice),
                new XElement("Moncos", line.UnitPrice),
                new XElement("Monimp", AdjustmentRules.Round(line.Quantity * line.UnitPrice)),
                new XElement("Numord", index + 1), new XElement("Contenido", line.Quantity),
                new XElement("Conuni", 1), new XElement("Tasa_itbis", 0),
                new XElement("Mondes", 0), new XElement("Monitb", 0),
                new XElement("Pordes", 0), new XElement("Candev", 0))))
            .ToString(SaveOptions.DisableFormatting);
    }
}
