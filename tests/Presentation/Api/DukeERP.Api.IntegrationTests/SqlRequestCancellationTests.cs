using System.Globalization;
using System.Reflection;
using DukeERP.Api.Common;
using DukeERP.Api.Modules.Inventory;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Inventory;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class SqlRequestCancellationTests
{
    [Fact]
    public async Task DisconnectedClientSqlCancellationDoesNotBecomeServerFailure()
    {
        using var cancellation = new CancellationTokenSource();
        var context = new DefaultHttpContext { RequestAborted = cancellation.Token };
        var exception = CreateSqlException(0);
        var middleware = new SqlRequestCancellationMiddleware(_ =>
        {
            cancellation.Cancel();
            return Task.FromException(exception);
        });

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status499ClientClosedRequest, context.Response.StatusCode);
        Assert.Equal(0, context.Response.Body.Length);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, -2)]
    [InlineData(true, 2627)]
    public async Task ActiveRequestsTimeoutsAndDatabaseFailuresStillPropagate(bool canceled, int number)
    {
        using var cancellation = new CancellationTokenSource();
        if (canceled) cancellation.Cancel();
        var context = new DefaultHttpContext { RequestAborted = cancellation.Token };
        var exception = CreateSqlException(number);
        var middleware = new SqlRequestCancellationMiddleware(_ => Task.FromException(exception));

        var actual = await Assert.ThrowsAsync<SqlException>(() => middleware.InvokeAsync(context));

        Assert.Same(exception, actual);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TaskCancellationIsHandledOnlyForDisconnectedClients(bool canceled)
    {
        using var cancellation = new CancellationTokenSource();
        if (canceled) cancellation.Cancel();
        var context = new DefaultHttpContext { RequestAborted = cancellation.Token };
        var exception = new TaskCanceledException();
        var middleware = new SqlRequestCancellationMiddleware(_ => Task.FromException(exception));

        if (canceled)
        {
            await middleware.InvokeAsync(context);
            Assert.Equal(StatusCodes.Status499ClientClosedRequest, context.Response.StatusCode);
        }
        else
        {
            Assert.Same(exception, await Assert.ThrowsAsync<TaskCanceledException>(() => middleware.InvokeAsync(context)));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InventoryActionHandlesCanceledSearchBeforeReturningToMvc(bool canceled)
    {
        using var cancellation = new CancellationTokenSource();
        if (canceled) cancellation.Cancel();
        var exception = new TaskCanceledException();
        var controller = new InventoryController(new CanceledInventoryQueries(exception));

        if (canceled)
        {
            var result = await controller.GetAll(null, cancellationToken: cancellation.Token);
            Assert.Equal(StatusCodes.Status499ClientClosedRequest, Assert.IsType<StatusCodeResult>(result).StatusCode);
        }
        else
        {
            Assert.Same(exception, await Assert.ThrowsAsync<TaskCanceledException>(() =>
                controller.GetAll(null, cancellationToken: cancellation.Token)));
        }
    }

    private sealed class CanceledInventoryQueries(Exception exception) : IInventoryQueries
    {
        public Task<PagedResult<InventoryDto>> GetAllInventoriesAsync(string? search, int page, int pageSize,
            CancellationToken cancellationToken = default) => Task.FromException<PagedResult<InventoryDto>>(exception);

        public Task<InventoryDto?> GetInventoryByIdAsync(int inventoryId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<(bool Success, string Message)> DeleteItemByIdAsync(int inventoryId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> AddInventoryItemAsync(OriginalnvDto request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<InventoryDto?> UpdateProductFullAsync(int inventoryId, InventoryDto request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private static SqlException CreateSqlException(int number)
    {
        // SqlClient exposes no public constructors for its exception/error types.
        var error = (SqlError)Activator.CreateInstance(typeof(SqlError),
            BindingFlags.Instance | BindingFlags.NonPublic, null,
            [number, (byte)0, (byte)11, "test", "SQL command failed", "", 0, null],
            CultureInfo.InvariantCulture)!;
        var errors = (SqlErrorCollection)Activator.CreateInstance(typeof(SqlErrorCollection), true)!;
        typeof(SqlErrorCollection).GetMethod("Add", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(errors, [error]);
        return (SqlException)typeof(SqlException).GetMethod("CreateException",
            BindingFlags.Static | BindingFlags.NonPublic, [typeof(SqlErrorCollection), typeof(string)])!
            .Invoke(null, [errors, "17.0"])!;
    }
}
