using System.Data.Common;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Platform;
using DukeERP.Application.Modules.SalesReturns;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.SalesReturns;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class SalesReturnValidationTests
{
    private readonly SalesReturnService _service = new(new NoDatabase(), new Context());

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("12345678901")]
    public async Task CancellationRejectsInvalidNumbersBeforeAccessingSql(string number)
    {
        var result = await _service.CancelAsync(number, new() { Date = new DateTime(2026, 10, 2), Reason = "Error" });
        Assert.Equal(SalesReturnErrors.InvalidCancellation, result.Error);
    }

    [Fact]
    public async Task CancellationRequiresDateAndReasonWithinStorageLimit()
    {
        var missingDate = await _service.CancelAsync("D000000001", new() { Reason = "Error" });
        var missingReason = await _service.CancelAsync("D000000001", new() { Date = new DateTime(2026, 10, 2) });
        var longReason = await _service.CancelAsync("D000000001", new() { Date = new DateTime(2026, 10, 2), Reason = new string('x', 71) });
        Assert.Equal(SalesReturnErrors.InvalidCancellation, missingDate.Error);
        Assert.Equal(SalesReturnErrors.InvalidCancellation, missingReason.Error);
        Assert.Equal(SalesReturnErrors.InvalidCancellation, longReason.Error);
    }

    [Fact]
    public async Task CreationRejectsQuantitiesSqlWouldRoundToAnotherValue()
    {
        var result = await _service.CreateAsync(new()
        {
            InvoiceNumber = "A000000001", Date = new DateTime(2026, 10, 2), Lines = [new(1, 0.001m)]
        });
        Assert.Equal(SalesReturnErrors.QuantityPrecision, result.Error);
    }

    [Fact]
    public async Task CreationRejectsRepeatedInvoiceLines()
    {
        var result = await _service.CreateAsync(new()
        {
            InvoiceNumber = "A000000001", Date = new DateTime(2026, 10, 2), Lines = [new(1, 1), new(1, 2)]
        });
        Assert.Equal(SalesReturnErrors.InvalidLines, result.Error);
    }

    private sealed class NoDatabase : ISqlConnectionFactory
    {
        public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Una solicitud inválida no debe acceder a SQL.");
    }

    private sealed class Context : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new("7", "1", "TEST", "1", true));
    }
}
