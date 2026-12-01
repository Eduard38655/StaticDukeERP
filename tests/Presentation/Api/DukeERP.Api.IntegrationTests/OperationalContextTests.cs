using System.Security.Claims;
using DukeERP.Api.Modules.Platform;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

// QA real 2026-11-06: el accessor devolvía siempre Validado = false y todos los procesos que usan
// ProcessRules.ResolveActor (ajustes, transferencias, compras, conduces, inventario inicial, proformas,
// cierre de facturación) respondían "contexto operativo no válido" por HTTP.
public sealed class OperationalContextTests
{
    [Fact]
    public void WithoutValidationTheContextIsNotValidated()
    {
        var accessor = new OperationalContextAccessor(new HttpContextAccessor { HttpContext = Request() });

        Assert.False(accessor.GetContext().Value!.Validado);
        Assert.False(ProcessRules.ResolveActor(accessor).IsSuccess);
    }

    [Fact]
    public async Task ValidatedHeadersReachTheProcessesAsValidatedContext()
    {
        var http = Request();
        var accessor = new OperationalContextAccessor(new HttpContextAccessor { HttpContext = http });
        var queries = new FakePlatformQueries(valid: true);

        await RunFilterAsync(new OperationalContextValidationFilter(accessor, queries, NewCache()), http);

        var context = accessor.GetContext().Value!;
        Assert.True(context.Validado);
        Assert.Equal("RD$", context.Moneda);
        var actor = ProcessRules.ResolveActor(accessor);
        Assert.True(actor.IsSuccess);
        Assert.Equal(new ProcessActor(36, 1), actor.Value);
    }

    [Fact]
    public async Task RejectedHeadersStayUnvalidated()
    {
        var http = Request(terminal: "999");
        var accessor = new OperationalContextAccessor(new HttpContextAccessor { HttpContext = http });

        await RunFilterAsync(new OperationalContextValidationFilter(accessor, new FakePlatformQueries(valid: false), NewCache()), http);

        Assert.False(accessor.GetContext().Value!.Validado);
    }

    [Fact]
    public async Task ValidationIsCachedPerBranchAndTerminal()
    {
        var cache = NewCache();
        var queries = new FakePlatformQueries(valid: true);
        for (var i = 0; i < 3; i++)
        {
            var http = Request();
            var accessor = new OperationalContextAccessor(new HttpContextAccessor { HttpContext = http });
            await RunFilterAsync(new OperationalContextValidationFilter(accessor, queries, cache), http);
            Assert.True(accessor.GetContext().Value!.Validado);
        }

        Assert.Equal(1, queries.Calls);
    }

    [Fact]
    public async Task ChangedHeadersAfterValidationAreNotTrusted()
    {
        var http = Request();
        var accessor = new OperationalContextAccessor(new HttpContextAccessor { HttpContext = http });
        await RunFilterAsync(new OperationalContextValidationFilter(accessor, new FakePlatformQueries(valid: true), NewCache()), http);

        http.Request.Headers["X-Duke-Terminal"] = "2";

        Assert.False(accessor.GetContext().Value!.Validado);
    }

    private static MemoryCache NewCache() => new(new MemoryCacheOptions());

    private static DefaultHttpContext Request(string branch = "1", string terminal = "1")
    {
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "36")], "Test")),
        };
        http.Request.Headers["X-Duke-Sucursal"] = branch;
        http.Request.Headers["X-Duke-Terminal"] = terminal;
        return http;
    }

    private static Task RunFilterAsync(OperationalContextValidationFilter filter, HttpContext http)
    {
        var context = new ActionExecutingContext(new ActionContext(http, new RouteData(), new ActionDescriptor()),
            [], new Dictionary<string, object?>(), controller: new object());
        return filter.OnActionExecutionAsync(context, () => Task.FromResult(new ActionExecutedContext(context, [], new object())));
    }

    private sealed class FakePlatformQueries(bool valid) : IPlatformQueries
    {
        public int Calls { get; private set; }

        public Task<Result<OperationalContext>> ValidateContextAsync(OperationalContext contexto, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(valid
                ? Result<OperationalContext>.Success(contexto with { Moneda = "RD$", Validado = true })
                : Result<OperationalContext>.Failure(Error.Validation("Platform.TerminalNotFound", "No existe.")));
        }

        public Task<Result<GeneralConfiguration>> GetConfigurationAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<IReadOnlyList<PermissionGrant>>> GetPermissionsAsync(string usuario, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<IReadOnlyList<AuditRecord>>> GetAuditAsync(DateTime? desde, DateTime? hasta, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<IReadOnlyList<MessageQueueItem>>> GetMessagesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
