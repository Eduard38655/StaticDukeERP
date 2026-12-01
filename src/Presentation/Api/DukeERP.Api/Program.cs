using DukeERP.Api.Modules.Security;
using DukeERP.Api.Modules.InventoryReports;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using DukeERP.Api.Modules.Platform;
using DukeERP.Api.Modules.ContabilidadFiscal;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Application.Modules.Banks;
using DukeERP.Application.Modules.Color;
using DukeERP.Application.Modules.Customers;
using DukeERP.Application.Modules.Departments;
using DukeERP.Application.Modules.Employees;
using DukeERP.Application.Modules.Inventory;
using DukeERP.Application.Modules.InventoryAdjustments;
using DukeERP.Application.Modules.Invoices;
using DukeERP.Application.Modules.NCF;
using DukeERP.Application.Modules.Marca;
using DukeERP.Application.Modules.MarcaVehiculo;
using DukeERP.Application.Modules.Modelo;
using DukeERP.Application.Modules.Orders;
using DukeERP.Application.Modules.Platform;
using DukeERP.Application.Modules.PreInvoices;
using DukeERP.Application.Modules.Quotes;
using DukeERP.Application.Modules.SalesOrders;
using DukeERP.Application.Modules.Reportes;
using DukeERP.Application.Modules.Reports;
using DukeERP.Application.Modules.SalesReturns;
 
using DukeERP.Application.Modules.Suplidores;
using DukeERP.Application.Modules.TipoAnulacion;
using DukeERP.Application.Modules.Unidad;
using DukeERP.Application.Modules.Users;
using DukeERP.Application.Modules.WhereHouse;
using DukeERP.Application.Modules.WhereHouse.Vehiculos;
using DukeERP.Infrastructure.Modules.Accounting;
using DukeERP.Infrastructure.Modules.Banks;
using DukeERP.Infrastructure.Modules.Color;
using DukeERP.Infrastructure.Modules.Customers;
using DukeERP.Infrastructure.Modules.Departamentos;
using DukeERP.Infrastructure.Modules.Employee;
using DukeERP.Infrastructure.Modules.Inventory;
using DukeERP.Infrastructure.Modules.InventoryAdjustments;
using DukeERP.Infrastructure.Modules.Invoices;
using DukeERP.Infrastructure.Modules.NCF;
using DukeERP.Infrastructure.Modules.Marca;
using DukeERP.Infrastructure.Modules.MarcaVehiculo;
using DukeERP.Infrastructure.Modules.Modelo;
using DukeERP.Infrastructure.Modules.Platform;
using DukeERP.Infrastructure.Modules.PreInvoices;
using DukeERP.Infrastructure.Modules.Quotes;
using DukeERP.Infrastructure.Modules.SalesOrders;
using DukeERP.Infrastructure.Modules.Reports;
using DukeERP.Infrastructure.Modules.SalesReturns;
using DukeERP.Infrastructure.Modules.Suplidores;
using DukeERP.Infrastructure.Modules.TipoAnulacion;
using DukeERP.Infrastructure.Modules.Unit;
using DukeERP.Infrastructure.Modules.Users;
using DukeERP.Infrastructure.Modules.Vehiculos;
using DukeERP.Infrastructure.Modules.WhereHouse;
using DukeERP.Infrastructure.Modules.Orders;


using DukeERP.Infrastructure.Persistence;
using DukeERP.Api.Common;
using Microsoft.AspNetCore.Diagnostics;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;
using System.Globalization;
using DukeERP.Application.Modules.Cxp;
using DukeERP.Api.Modules.Cxc;
using DukeERP.Application.Modules.Cxc;
using DukeERP.Application.Modules.CajaChica;
using DukeERP.Infrastructure.Modules.Cxp;
using DukeERP.Infrastructure.Modules.Cxc;
using DukeERP.Infrastructure.Modules.CajaChica;
using DukeERP.Api.Modules.CxpBancos;
using DukeERP.Application.Modules.OperationalDocuments;
using DukeERP.Infrastructure.Modules.OperationalDocuments;
using DukeERP.Application.Modules.CashReconciliations;
using DukeERP.Infrastructure.Modules.CashReconciliations;
using DukeERP.Application.Modules.PurchaseOrders;
using DukeERP.Infrastructure.Modules.PurchaseOrders;


var builder = WebApplication.CreateBuilder(args);

var logDirectory = Path.Combine(builder.Environment.ContentRootPath, "logs");

// Sustituye el proveedor de consola predeterminado por Serilog.
builder.Logging.ClearProviders();
builder.Host.UseSerilog((_, _, loggerConfiguration) => loggerConfiguration
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Fatal)
    .MinimumLevel.Override("System", LogEventLevel.Fatal)
    .Enrich.FromLogContext()
    .WriteTo.Logger(file => file
        .Filter.ByIncludingOnly(logEvent =>
            logEvent.Level == LogEventLevel.Information &&
            !logEvent.Properties.ContainsKey("SourceContext"))
        .WriteTo.File(
            Path.Combine(logDirectory, "xml", "informacion-.log"),
            formatProvider: CultureInfo.InvariantCulture,
            rollingInterval: RollingInterval.Day,
            rollOnFileSizeLimit: true,
            shared: true,
            flushToDiskInterval: TimeSpan.FromSeconds(1),
            outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}"))
    .WriteTo.Logger(file => file
        .Filter.ByIncludingOnly(logEvent =>
            logEvent.Level == LogEventLevel.Error &&
            !logEvent.Properties.ContainsKey("SourceContext"))
        .WriteTo.File(
            Path.Combine(logDirectory, "error", "errores-.log"),
            formatProvider: CultureInfo.InvariantCulture,
            rollingInterval: RollingInterval.Day,
            rollOnFileSizeLimit: true,
            shared: true,
            flushToDiskInterval: TimeSpan.FromSeconds(1),
            outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")));

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
    };
});

const string WebDevelopmentCorsPolicy = "WebDevelopment";
const string WebProductionCorsPolicy = "WebProduction";
bool RequireHttps() => builder.Configuration.GetValue<bool?>("Security:RequireHttps") ?? !builder.Environment.IsDevelopment();
var webProductionOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
var webDevelopmentOrigins = builder.Configuration.GetSection("Cors:DevelopmentOrigins").Get<string[]>()
    ?? ["http://127.0.0.1:5173", "http://localhost:5173"];
builder.Services.AddCors(options =>
{
    options.AddPolicy(WebDevelopmentCorsPolicy, policy => policy.WithOrigins(webDevelopmentOrigins)
        .AllowAnyHeader().AllowAnyMethod().AllowCredentials());
    options.AddPolicy(WebProductionCorsPolicy, policy => policy.WithOrigins(webProductionOrigins)
        .AllowAnyHeader().AllowAnyMethod().AllowCredentials());
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "DukeERP.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = RequireHttps() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = false;
    options.EventsType = typeof(DukeCookieEvents);
});
builder.Services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder()
    .RequireAuthenticatedUser().Build());
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-Duke-CSRF";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = RequireHttps() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
});
builder.Services.AddScoped<DukeCookieEvents>();
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddScoped<IAuthenticationRepository, AuthenticationRepository>();
builder.Services.AddSingleton<ICredentialHasher, CredentialHasher>();
builder.Services.AddScoped<AuthenticationService>();

var connectionStringName = SqlConnectionOptions.DefaultConnectionStringName;
builder.Services.AddSingleton(new SqlConnectionOptions
{
    ConnectionStringName = connectionStringName,
    ConnectionString = builder.Configuration.GetConnectionString(connectionStringName)
});
builder.Services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IOperationalContextAccessor, OperationalContextAccessor>();
builder.Services.AddScoped<IPlatformQueries, PlatformQueries>();
builder.Services.AddScoped<IPermissionService, PermissionService>();

builder.Services.AddScoped<IAccountingQueries, AccountingQueries>();
builder.Services.AddScoped<INCFQueries, NCFQueries>();
builder.Services.AddScoped<IAccountingReadQueries, AccountingReadQueries>();
builder.Services.AddScoped<IAccountingFileQueries, AccountingFileQueries>();
builder.Services.AddScoped<IAccountingReports, AccountingReportService>();
builder.Services.AddScoped<IBanksQueries, BanksQueries>();
builder.Services.AddScoped<IJournalEntryWriter, JournalEntryWriter>();
builder.Services.AddScoped<IFiscalCloseWriter, FiscalCloseWriter>();
builder.Services.AddScoped<IAccountingCommands, AccountingCommandService>();

builder.Services.AddScoped<IInventoryQueries, InventoryQueries>();
builder.Services.AddSingleton(new AdjustmentSettings
{
    CancellationEnabled = builder.Configuration.GetValue<bool?>("InventoryAdjustments:CancellationEnabled") ?? true
});
builder.Services.AddScoped<IAdjustmentService, AdjustmentService>();
builder.Services.AddScoped<ICustomerQueries, CustomerQueries>();
builder.Services.AddScoped<ISuplidorQueries, SuplidorQueries>();
builder.Services.AddScoped<IEmployeesQueries, EmployeesQueries>();
builder.Services.AddScoped<IMarcaQueries, MarcaQueries>();
builder.Services.AddScoped<IModeloQueries, ModeloQueries>();
builder.Services.AddScoped<IColorQueries, ColorQueries>();
builder.Services.AddScoped<ITipoAnulacionQueries, TipoAnulacionQueries>();
builder.Services.AddScoped<IMarcaVehiculoQueries, MarcaVehiculoQueries>();
builder.Services.AddScoped<IVehiculoQueries, VehiculoQueries>();
builder.Services.AddScoped<IMantenimientoVehiculoQueries, MantenimientoVehiculoQueries>();
builder.Services.AddScoped<ICicloCambioQueries, CicloCambioQueries>();
builder.Services.AddScoped<IPreInvoiceService, PreInvoiceService>();
builder.Services.AddScoped<IInvoiceService, InvoiceService>();
builder.Services.AddScoped<IQuoteService, QuoteService>();
builder.Services.AddScoped<ISalesOrderService, SalesOrderService>();
builder.Services.AddScoped<ISalesReturnService, SalesReturnService>();
builder.Services.AddScoped<IDepartmentsQueries, DepartmentsQueries>();
builder.Services.AddScoped<IDepartmentService, DepartmentService>();
builder.Services.AddScoped<IUnitQueries, UnitQueries>();
builder.Services.AddScoped<IWhereHouseQuery, WhereHouseQueries>();
builder.Services.AddScoped<IReportsQueries, ReportsQueries>();
builder.Services.AddScoped<IOrdersQueries,OrdersQueries>();
builder.Services.AddScoped<ICxpQueries, CxpQueries>();
builder.Services.AddScoped<ICxcReportQueries, CxcReportQueries>();
builder.Services.AddScoped<ICxcReports, CxcReportService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ICajaChicaQueries, CajaChicaQueries>();
builder.Services.AddScoped<IOperationalDocumentQueries, OperationalDocumentQueries>();
builder.Services.AddScoped<ICashCancellationStore, SqlCashCancellationStore>();
builder.Services.AddScoped<ICashCancellationService, CashCancellationService>();
builder.Services.AddScoped<IPurchaseOrderActions, PurchaseOrderActions>();
builder.Services.AddScoped<DukeERP.Application.Modules.OpeningInventory.IOpeningReferenceActions,
    DukeERP.Infrastructure.Modules.OpeningInventory.OpeningReferenceActions>();
 
 
builder.Services.AddCxcProcessesModule();
builder.Services.AddInventoryReportsModule();
builder.Services.AddContabilidadFiscalModule();
builder.Services.AddNominaModule();
builder.Services.AddCatalogosModule();
DukeERP.Api.Modules.InventoryProcesses.InventoryProcessesModuleRegistration.AddInventoryProcessesModule(builder.Services);
builder.Services.AddCxpBancosModule();
builder.Services.AddUsuariosModule();
DukeERP.Api.Modules.Facturacion.FacturacionModuleRegistration.AddFacturacionModule(builder.Services);
DukeERP.Api.Modules.ContabilidadVehiculos.ContabilidadVehiculosModuleRegistration.AddContabilidadVehiculosModule(builder.Services);
DukeERP.Api.Modules.Ecf.EcfModuleRegistration.AddEcfModule(builder.Services, builder.Configuration);
builder.Services.AddCxcFrxReportsModule();
DukeERP.Api.Modules.InventoryTransfers.InventoryTransfersModuleRegistration.AddInventoryTransfersModule(builder.Services);
builder.Services.AddMemoryCache();
builder.Services.AddControllers(options =>
{
    options.Filters.Add<AuthenticatedActorFilter>();
    options.Filters.Add<DukeERP.Api.Modules.Platform.OperationalContextValidationFilter>();
});
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is DatabaseUnavailableException or Microsoft.Data.SqlClient.SqlException ||
        exception is InvalidOperationException invalidOperationException &&
        invalidOperationException.Message.Contains("is not configured", StringComparison.OrdinalIgnoreCase)
        ? StatusCodes.Status503ServiceUnavailable
        : StatusCodes.Status500InternalServerError
});

app.UseMiddleware<SqlRequestCancellationMiddleware>();

if (app.Environment.IsDevelopment())
{



    app.UseCors(WebDevelopmentCorsPolicy);
}
else
{
    app.UseCors(WebProductionCorsPolicy);
    if (RequireHttps()) app.UseHttpsRedirection();
}

app.UseRouting();
app.UseAuthentication();
app.UseMiddleware<AccessMiddleware>();
app.UseAuthorization();

var openApi = app.MapOpenApi();
var scalar = app.MapScalarApiReference(options => options.WithTitle("DukeERP API"));
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("OpenApi:AllowAnonymous"))
{
    openApi.AllowAnonymous();
    scalar.AllowAnonymous();
}
else
{
    openApi.WithMetadata(new RequireAccessAttribute(17));
    scalar.WithMetadata(new RequireAccessAttribute(17));
}

app.MapControllers();
app.Run();

public partial class Program;
