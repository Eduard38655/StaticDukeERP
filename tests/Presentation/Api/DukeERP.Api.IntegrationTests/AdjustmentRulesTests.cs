using System.Globalization;
using System.Xml.Linq;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.InventoryAdjustments;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.InventoryAdjustments;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.InventoryAdjustments;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class AdjustmentRulesTests
{
    [Theory]
    [InlineData(0, 12, false)]
    [InlineData(-1, 12, false)]
    [InlineData(1.001, 12, false)]
    [InlineData(1, -1, false)]
    [InlineData(1, 1.001, false)]
    [InlineData(0.01, 0, true)]
    [InlineData(2.5, 13.45, true)]
    public void LineValidationProtectsLegacyPrecision(decimal quantity, decimal price, bool expected) =>
        Assert.Equal(expected, AdjustmentRules.IsValidLine(quantity, price));

    [Fact]
    public void LineValidationRejectsAmountsOutsideSqlPrecision()
    {
        Assert.False(AdjustmentRules.IsValidLine(AdjustmentRules.MaximumValue, 2));
        Assert.False(AdjustmentRules.IsValidLine(decimal.MaxValue, 1));
        Assert.False(AdjustmentRules.IsValidLine(1, decimal.MaxValue));
    }

    [Theory]
    [InlineData(2, 3, false, false)]
    [InlineData(2, 2, false, true)]
    [InlineData(-2, 1, true, true)]
    [InlineData(0, 1, false, false)]
    public void StockRuleSupportsEntriesAndBlocksInsufficientExits(decimal balance, decimal quantity, bool entry, bool expected) =>
        Assert.Equal(expected, AdjustmentRules.HasStock(balance, quantity, entry));

    [Theory]
    [InlineData(1, "Ajuste Entrada")]
    [InlineData(2, "Ajuste Salida")]
    public void XmlSuppliesBothDetailAndMovementContracts(int direction, string type)
    {
        var command = ValidCommand() with
        {
            Comment = " Revisión & <conteo> ",
            Lines = [new(10, 1, 1.5m, 0.03m), new(10, 1, 2m, 0.01m)]
        };
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-DO");
            var xml = XElement.Parse(AdjustmentXml.Build(command, 7, 1, direction));
            Assert.Equal("2026-10-02", xml.Element("Fecaju")?.Value);
            Assert.Equal("Revisión & <conteo>", xml.Element("Comaju")?.Value);
            Assert.Equal(type, xml.Element("Tipo_ajuste")?.Value);
            Assert.Equal("0.07", xml.Element("Totaju")?.Value);
            Assert.Equal("0", xml.Element("Totitb")?.Value);
            Assert.Equal("7", xml.Element("Codusu")?.Value);
            var rows = xml.Elements("Detalle").ToArray();
            Assert.Equal(2, rows.Length);
            Assert.Equal("0.05", rows[0].Element("Monimp")?.Value);
            for (var i = 0; i < rows.Length; i++)
            {
                Assert.Equal(rows[i].Element("Canven")?.Value, rows[i].Element("Cantidad")?.Value);
                Assert.Equal(rows[i].Element("Preven")?.Value, rows[i].Element("Precio")?.Value);
                Assert.Equal((i + 1).ToString(CultureInfo.InvariantCulture), rows[i].Element("Numord")?.Value);
                Assert.Equal("1", rows[i].Element("Conuni")?.Value);
                Assert.Equal("0", rows[i].Element("Tasa_itbis")?.Value);
            }
        }
        finally { CultureInfo.CurrentCulture = originalCulture; }
    }

    [Fact]
    public async Task InvalidRequestsDoNotOpenDatabase()
    {
        var service = new AdjustmentService(new NeverOpenConnection(), new ValidContext(), new AdjustmentSettings { CancellationEnabled = false });
        var valid = ValidCommand();
        CreateAdjustmentCommand[] invalid =
        [
            valid with { Date = default }, valid with { Comment = " " }, valid with { Comment = new string('a', 101) },
            valid with { Reference = new string('a', 16) }, valid with { WarehouseId = 0 },
            valid with { TypeId = 99 }, valid with { Lines = [] },
            valid with { Lines = [new(1, 1, 1.001m, 2)] }, valid with { Lines = [new(1, 1, 1, 0)] },
            valid with { Lines = null! }, valid with { Lines = [null!] }
        ];
        foreach (var request in invalid)
            Assert.Equal(AdjustmentErrors.InvalidRequest, (await service.CreateAsync(request)).Error);
        Assert.Equal(AdjustmentErrors.CancellationDisabled,
            (await service.CancelAsync("H000003762", new() { Date = valid.Date, Reason = "Error de captura" })).Error);
    }

    [Fact]
    public async Task InvalidContextDoesNotOpenDatabase()
    {
        var service = new AdjustmentService(new NeverOpenConnection(), new InvalidContext(), new AdjustmentSettings());
        Assert.Equal(AdjustmentErrors.InvalidContext, (await service.CreateAsync(ValidCommand())).Error);
    }

    private static CreateAdjustmentCommand ValidCommand() => new()
    {
        Date = new DateTime(2026, 10, 2), TypeId = 2, WarehouseId = 1, Comment = "Conteo físico",
        Reference = "REF-1", Lines = [new(1, 1, 2, 10)]
    };

    private sealed class NeverOpenConnection : ISqlConnectionFactory
    {
        public Task<System.Data.Common.DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("La validación no debe acceder a la base.");
    }
    private sealed class ValidContext : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new("1", "1", "TEST", "1", true));
    }
    private sealed class InvalidContext : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new("0", "1", "TEST", "1", true));
    }
}
