using System.Text.Json;
using DukeERP.Application.Modules.CashReconciliations;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class CashCancellationTests
{
    private static readonly DateOnly Date = new(2026, 10, 18);
    private static readonly CashCancellationMember[] Members =
    [new("duke.dbo.invdbfventas", "A000000001", 1, 0), new("duke2.dbo.invdbfventas", "A000000001", 1, 0)];

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1;DELETE")]
    [InlineData("2147483648")]
    public async Task InvalidIdentityDoesNotOpenTheStore(string number)
    {
        var store = new Store();
        Assert.Equal("CashCancellation.InvalidCancellation", (await new CashCancellationService(store).GetReviewAsync(number)).Error.Code);
        Assert.Equal(0, store.Opened);
    }

    [Fact]
    public async Task InvalidActorOrCommandNeverOpensTheStore()
    {
        var store = new Store();
        var service = new CashCancellationService(store);
        var command = Command();
        Assert.Equal("CashCancellation.InvalidActor", (await service.CancelAsync("1", command, 0)).Error.Code);
        foreach (var invalid in new[]
        {
            command with { Date = new(1752, 12, 31) }, command with { Reason = " " },
            command with { Reason = new string('x', 101) }, command with { ExpectedFingerprint = "bad" },
            command with { ExpectedFingerprint = new string('Z', 64) }, command with { ExpectedBranchId = 0 }
        }) Assert.Equal("CashCancellation.InvalidCancellation", (await service.CancelAsync("1", invalid, 7)).Error.Code);
        Assert.Equal(0, store.Opened);
    }

    [Theory]
    [InlineData(0, "CashCancellation.NotFound")]
    [InlineData(2, "CashCancellation.AmbiguousNumber")]
    public async Task IdentityMustBeUnique(int count, string code)
    {
        var store = new Store();
        store.Reads.Enqueue(new(Enumerable.Repeat(Header(), count).ToArray(), []));
        Assert.Equal(code, (await new CashCancellationService(store).CancelAsync("1", Command(), 7)).Error.Code);
        Assert.Equal(0, store.Executed);
        Assert.Equal(1, store.RolledBack);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(7, 1)]
    [InlineData(0, 0)]
    [InlineData(0, null)]
    public async Task ReviewRejectsCanceledUnknownOrUnassignedHeaders(int status, int? branch)
    {
        var store = new Store();
        store.Reads.Enqueue(new([Header(status: status, branch: branch)], []));
        var review = (await new CashCancellationService(store).GetReviewAsync("1")).Value!;
        Assert.False(review.CanCancel);
        Assert.NotEmpty(review.Reason!);
        Assert.Equal(0, store.Executed);
    }

    [Fact]
    public async Task FootprintPreservesOriginsAndItsHashIsIndependentOfReadOrder()
    {
        var store = new Store();
        var service = new CashCancellationService(store);
        store.Reads.Enqueue(new([Header()], Members));
        var first = (await service.GetReviewAsync("1")).Value!;
        store.Reads.Enqueue(new([Header()], Members.Reverse().ToArray()));
        var second = (await service.GetReviewAsync("1")).Value!;
        Assert.True(first.CanCancel);
        Assert.Equal(first.Fingerprint, second.Fingerprint);
        Assert.Equal(2, first.AffectedDocuments.Sum(item => item.Count));
        Assert.Equal(2, first.AffectedDocuments.Count);
        Assert.All(store.UpdateModes, mode => Assert.False(mode));
    }

    [Fact]
    public async Task ForeignNullBlankOrDuplicateMembershipCannotBeCanceled()
    {
        foreach (var members in new CashCancellationMember[][]
        {
            [Members[0] with { BranchId = 2 }], [Members[0] with { BranchId = null }],
            [Members[0] with { Number = "" }], [Members[0], Members[0]], [Members[0] with { IdentityCount = 2 }]
        })
        {
            var store = new Store();
            store.Reads.Enqueue(new([Header()], members));
            Assert.Equal("CashCancellation.NotCancelable", (await new CashCancellationService(store).CancelAsync("1", Command(), 7)).Error.Code);
            Assert.Equal(0, store.Executed);
        }
    }

    [Fact]
    public async Task HeaderOrAnyFootprintChangeInvalidatesTheReviewedVersion()
    {
        var before = new CashCancellationSnapshot([Header()], Members);
        foreach (var changed in new[]
        {
            before with { Headers = [Header(total: 200)] },
            before with { Members = [Members[0]] },
            before with { Members = [Members[0] with { RawStatus = 1 }, Members[1]] }
        })
        {
            var store = new Store();
            var service = new CashCancellationService(store);
            store.Reads.Enqueue(before);
            var review = (await service.GetReviewAsync("1")).Value!;
            store.Reads.Enqueue(changed);
            Assert.Equal("CashCancellation.StaleReview", (await service.CancelAsync("1", Command(review.Fingerprint), 7)).Error.Code);
            Assert.Equal(0, store.Executed);
        }
    }

    [Fact]
    public async Task BranchChangeAndCancellationDateBeforeDocumentAreRejected()
    {
        var store = new Store();
        var service = new CashCancellationService(store);
        store.Reads.Enqueue(new([Header()], Members));
        var review = (await service.GetReviewAsync("1")).Value!;
        store.Reads.Enqueue(new([Header()], Members));
        Assert.Equal("CashCancellation.BranchChanged", (await service.CancelAsync("1", Command(review.Fingerprint) with { ExpectedBranchId = 2 }, 7)).Error.Code);
        store.Reads.Enqueue(new([Header()], Members));
        Assert.Equal("CashCancellation.InvalidCancellation", (await service.CancelAsync("1", Command(review.Fingerprint) with { Date = Date.AddDays(-2) }, 7)).Error.Code);
        Assert.Equal(0, store.Executed);
    }

    [Fact]
    public async Task ValidCancellationUsesTrustedActorVerifiesEffectsAndPreventsASecondExecution()
    {
        var store = new Store();
        var service = new CashCancellationService(store);
        store.Reads.Enqueue(new([Header()], Members));
        var review = (await service.GetReviewAsync("1")).Value!;
        store.Reads.Enqueue(new([Header()], Members));
        store.Reads.Enqueue(new([Header(status: 1, actor: 7, reason: "Motivo")], []));
        var result = await service.CancelAsync("1", Command(review.Fingerprint) with { Reason = " Motivo " }, 7);
        Assert.True(result.IsSuccess);
        Assert.Equal(7, store.Actor);
        Assert.Equal("Motivo", store.Command!.Reason);
        Assert.Equal(2, store.Committed);
        Assert.False(result.Value!.ReviewState.CanCancel);
        store.Reads.Enqueue(new([Header(status: 1, actor: 7, reason: "Motivo")], []));
        Assert.Equal("CashCancellation.NotCancelable", (await service.CancelAsync("1", Command(review.Fingerprint), 7)).Error.Code);
        Assert.Equal(1, store.Executed);
        Assert.Equal(1, store.RolledBack);
    }

    [Fact]
    public async Task RejectionOrExceptionCannotCommitTheCancellation()
    {
        foreach (var throws in new[] { false, true })
        {
            var store = new Store { Accept = false, Throw = throws };
            var service = new CashCancellationService(store);
            store.Reads.Enqueue(new([Header()], Members));
            var review = (await service.GetReviewAsync("1")).Value!;
            store.Reads.Enqueue(new([Header()], Members));
            if (throws) await Assert.ThrowsAsync<InvalidOperationException>(() => service.CancelAsync("1", Command(review.Fingerprint), 7));
            else Assert.Equal("CashCancellation.CancellationRejected", (await service.CancelAsync("1", Command(review.Fingerprint), 7)).Error.Code);
            Assert.Equal(1, store.Committed);
            Assert.Equal(1, store.RolledBack);
        }
    }

    [Fact]
    public async Task EveryPostconditionIsCheckedBeforeCommit()
    {
        foreach (var after in new CashCancellationSnapshot[]
        {
            new([], []), new([Header(status: 1, actor: 7, reason: "Motivo")], Members),
            new([Header(status: 0, actor: 7, reason: "Motivo")], []),
            new([Header(status: 1, actor: 8, reason: "Motivo")], []),
            new([Header(status: 1, actor: 7, reason: "Otro")], []),
            new([Header(status: 1, actor: 7, reason: "Motivo", total: 999)], [])
        })
        {
            var store = new Store();
            var service = new CashCancellationService(store);
            store.Reads.Enqueue(new([Header()], Members));
            var review = (await service.GetReviewAsync("1")).Value!;
            store.Reads.Enqueue(new([Header()], Members));
            store.Reads.Enqueue(after);
            Assert.Equal("CashCancellation.InconsistentCancellation", (await service.CancelAsync("1", Command(review.Fingerprint), 7)).Error.Code);
            Assert.Equal(1, store.Committed);
            Assert.Equal(1, store.RolledBack);
        }
    }

    [Fact]
    public async Task DisappearedMarkersDoNotProveThatEveryOriginalDocumentWasReopened()
    {
        var store = new Store { Cleared = false };
        var service = new CashCancellationService(store);
        store.Reads.Enqueue(new([Header()], Members));
        var review = (await service.GetReviewAsync("1")).Value!;
        store.Reads.Enqueue(new([Header()], Members));
        store.Reads.Enqueue(new([Header(status: 1, actor: 7, reason: "Motivo")], []));
        Assert.Equal("CashCancellation.InconsistentCancellation", (await service.CancelAsync("1", Command(review.Fingerprint), 7)).Error.Code);
        Assert.Equal(1, store.Committed);
        Assert.Equal(1, store.RolledBack);
    }

    private static CashCancelCommand Command(string? fingerprint = null) => new(Date, "Motivo", fingerprint ?? new string('0', 64), 1);
    private static CashCancellationHeader Header(int status = 0, int? branch = 1, int actor = 0, string reason = "", decimal total = 100)
    {
        var date = new DateTime(2026, 10, 17);
        var canceled = status == 1 ? Date.ToDateTime(TimeOnly.MinValue) : new DateTime(1900, 1, 1);
        var snapshot = JsonSerializer.Serialize(new { numcua = 1, feccua = date, Sucursal = branch, nulo = status,
            feccan = canceled, usucan = actor, notcan = reason, totcua = total });
        return new(1, date, branch, status, canceled, actor, reason, snapshot);
    }

    private sealed class Store : ICashCancellationStore
    {
        public Queue<CashCancellationSnapshot> Reads { get; } = new();
        public List<bool> UpdateModes { get; } = [];
        public int Opened { get; private set; }
        public int Executed { get; private set; }
        public int Committed { get; private set; }
        public int RolledBack { get; private set; }
        public int Actor { get; private set; }
        public CashCancelCommand? Command { get; private set; }
        public bool Accept { get; init; } = true;
        public bool Throw { get; init; }
        public bool Cleared { get; init; } = true;
        public Task<ICashCancellationSession> OpenAsync(bool forUpdate, CancellationToken cancellationToken)
        {
            Opened++; UpdateModes.Add(forUpdate);
            return Task.FromResult<ICashCancellationSession>(new Session(this));
        }
        private sealed class Session(Store store) : ICashCancellationSession
        {
            private bool committed;
            public Task<CashCancellationSnapshot> ReadAsync(int number, CancellationToken cancellationToken) => Task.FromResult(store.Reads.Dequeue());
            public Task<bool> ExecuteAsync(int number, CashCancelCommand command, int actorId, CancellationToken cancellationToken)
            {
                store.Executed++; store.Actor = actorId; store.Command = command;
                if (store.Throw) throw new InvalidOperationException("Synthetic provider failure");
                return Task.FromResult(store.Accept);
            }
            public Task CommitAsync(CancellationToken cancellationToken) { committed = true; store.Committed++; return Task.CompletedTask; }
            public Task<bool> VerifyClearedAsync(CashCancellationSnapshot before, CancellationToken cancellationToken) => Task.FromResult(store.Cleared);
            public ValueTask DisposeAsync() { if (!committed) store.RolledBack++; return ValueTask.CompletedTask; }
        }
    }
}
