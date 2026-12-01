using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Accounting;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class AccountingCommandServiceTests
{
    [Fact]
    public async Task AmountsThatWouldBecomeUnbalancedAfterSerializationNeverReachDependencies()
    {
        var dependencies = new MemoryDependencies();
        var result = await dependencies.Service.CreateJournalEntryAsync(Command([
            new("A", 0.006m, 0m, 1),
            new("B", 0.006m, 0m, 2),
            new("C", 0m, 0.012m, 3)
        ]));

        Assert.Equal("Accounting.JournalEntryAmountPrecision", result.Error.Code);
        Assert.Equal(0, dependencies.PeriodQueries);
        Assert.Equal(0, dependencies.JournalWrites);
    }

    [Theory]
    [InlineData("1.001", "0", "0", "1.001")]
    [InlineData("0", "1.001", "1.001", "0")]
    [InlineData("-1.001", "0", "0", "-1.001")]
    public async Task InexactCentAmountsAreRejectedBeforePeriodLookup(
        string firstDebit, string firstCredit, string secondDebit, string secondCredit)
    {
        var dependencies = new MemoryDependencies();
        static decimal Amount(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        var result = await dependencies.Service.CreateJournalEntryAsync(Command([
            new("A", Amount(firstDebit), Amount(firstCredit), 1),
            new("B", Amount(secondDebit), Amount(secondCredit), 2)
        ]));

        Assert.Equal("Accounting.JournalEntryAmountPrecision", result.Error.Code);
        Assert.Equal(0, dependencies.PeriodQueries);
        Assert.Equal(0, dependencies.JournalWrites);
    }

    [Theory]
    [InlineData("1.000")]
    [InlineData("0.01")]
    [InlineData("1234.56")]
    public async Task ExactCentAmountsReachWriterUnchangedWhenPeriodIsActive(string value)
    {
        var dependencies = new MemoryDependencies();
        var amount = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        var command = Command([new("A", amount, 0m, 1), new("B", 0m, amount, 2)]);
        var result = await dependencies.Service.CreateJournalEntryAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal("TEST000001", result.Value);
        Assert.Equal(1, dependencies.PeriodQueries);
        Assert.Equal(1, dependencies.JournalWrites);
        Assert.Same(command, dependencies.WrittenCommand);
    }

    [Theory]
    [InlineData(-1, "Accounting.PeriodNotFound")]
    [InlineData(1, "Accounting.PeriodClosed")]
    [InlineData(2, "Accounting.PeriodStatusUnknown")]
    [InlineData(-2, "Accounting.PeriodStatusUnknown")]
    [InlineData(32767, "Accounting.PeriodStatusUnknown")]
    public async Task OnlyKnownActivePeriodCanReachWriter(int status, string error)
    {
        var dependencies = new MemoryDependencies { PeriodStatus = (PeriodLookupStatus)status };
        var result = await dependencies.Service.CreateJournalEntryAsync(Command([
            new("A", 1m, 0m, 1), new("B", 0m, 1m, 2)
        ]));

        Assert.Equal(error, result.Error.Code);
        Assert.Equal(1, dependencies.PeriodQueries);
        Assert.Equal(0, dependencies.JournalWrites);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmptyOrNullDetailsKeepExistingValidationError(bool nullDetails)
    {
        var dependencies = new MemoryDependencies();
        var result = await dependencies.Service.CreateJournalEntryAsync(Command(nullDetails ? null! : []));

        Assert.Equal("Accounting.JournalEntryEmpty", result.Error.Code);
        Assert.Equal(0, dependencies.PeriodQueries);
        Assert.Equal(0, dependencies.JournalWrites);
    }

    [Fact]
    public async Task UnbalancedExactAmountsKeepExistingValidationError()
    {
        var dependencies = new MemoryDependencies();
        var result = await dependencies.Service.CreateJournalEntryAsync(Command([
            new("A", 2m, 0m, 1), new("B", 0m, 1m, 2)
        ]));

        Assert.Equal("Accounting.JournalEntryUnbalanced", result.Error.Code);
        Assert.Equal(0, dependencies.PeriodQueries);
        Assert.Equal(0, dependencies.JournalWrites);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task NonpositiveBalancedTotalsKeepExistingValidationError(int amount)
    {
        var dependencies = new MemoryDependencies();
        var result = await dependencies.Service.CreateJournalEntryAsync(Command([
            new("A", amount, 0m, 1), new("B", 0m, amount, 2)
        ]));

        Assert.Equal("Accounting.JournalEntryEmptyAmount", result.Error.Code);
        Assert.Equal(0, dependencies.PeriodQueries);
        Assert.Equal(0, dependencies.JournalWrites);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OverflowInEitherAccumulatedSideReturnsValidationWithoutDependencies(bool creditOverflow)
    {
        var dependencies = new MemoryDependencies();
        var result = await dependencies.Service.CreateJournalEntryAsync(Command(creditOverflow
            ? [new("A", 0m, decimal.MaxValue, 1), new("B", 0m, 1m, 2)]
            : [new("A", decimal.MaxValue, 0m, 1), new("B", 1m, 0m, 2)]));

        Assert.Equal("Accounting.JournalEntryAmountOutOfRange", result.Error.Code);
        Assert.Equal(0, dependencies.PeriodQueries);
        Assert.Equal(0, dependencies.JournalWrites);
    }

    [Fact]
    public async Task BalancedTotalsDoNotNeedToBeAddedToEachOtherForPositivityCheck()
    {
        var dependencies = new MemoryDependencies();
        var result = await dependencies.Service.CreateJournalEntryAsync(Command([
            new("A", decimal.MaxValue, 0m, 1), new("B", 0m, decimal.MaxValue, 2)
        ]));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, dependencies.JournalWrites);
    }

    private static CreateJournalEntryCommand Command(IReadOnlyList<JournalEntryLine> lines) =>
        new(new DateTime(2026, 10, 23), "TEST", "01", "Prueba en memoria", null, null, null, 7, lines);

    private sealed class MemoryDependencies : IAccountingQueries, IJournalEntryWriter, IFiscalCloseWriter
    {
        public AccountingCommandService Service => new(this, this, this);
        public PeriodLookupStatus PeriodStatus { get; init; } = PeriodLookupStatus.Activo;
        public int PeriodQueries { get; private set; }
        public int JournalWrites { get; private set; }
        public CreateJournalEntryCommand? WrittenCommand { get; private set; }

        public Task<PeriodLookupStatus> GetPeriodStatusAsync(DateTime fecha, CancellationToken cancellationToken = default)
        {
            PeriodQueries++;
            return Task.FromResult(PeriodStatus);
        }

        public Task<Result<string>> ExecuteAsync(CreateJournalEntryCommand command, CancellationToken cancellationToken = default)
        {
            JournalWrites++;
            WrittenCommand = command;
            return Task.FromResult(Result<string>.Success("TEST000001"));
        }

        public Task<IReadOnlyList<Account>> GetAccountsAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("No se esperaba consultar cuentas.");

        public Task<IReadOnlyList<JournalEntryType>> GetEntryTypesAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("No se esperaba consultar tipos.");

        public Task<IReadOnlyList<AccountingPeriod>> GetPeriodsAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("No se esperaba consultar períodos.");

        public Task<IReadOnlyList<JournalEntryWithLines>> GetJournalEntriesWithLinesAsync(
            DateTime desde, DateTime hasta, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("No se esperaba consultar asientos.");

        public Task<bool> PeriodExistsAsync(int anio, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("No se esperaba consultar cierre.");

        public Task<bool> HasFiscalCloseAsync(int anio, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("No se esperaba consultar cierre.");

        public Task<Result<FiscalClose>> ExecuteAsync(CreateFiscalCloseCommand command, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("No se esperaba ejecutar cierre.");
    }
}
