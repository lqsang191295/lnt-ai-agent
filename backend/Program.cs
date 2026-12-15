using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using ModelContextProtocol.AspNetCore;

var configuration = WebApplication.CreateBuilder(args);
var connections = new AgentSqlConnections(configuration.Configuration, configuration.Environment.ContentRootPath);
var actor = configuration.Configuration["AuditActor"] ?? "Người vận hành";
if (string.IsNullOrWhiteSpace(actor) || actor.Length > 100)
    throw new InvalidOperationException("AuditActor phải có từ 1 đến 100 ký tự.");

var settingsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LntAgentMvp", "setup");
var setup = new AgentSetup(configuration.Configuration, connections, settingsDir);
var sources = new InventorySources(configuration.Configuration, connections, actor);
var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

configuration.Services.AddAgentOpenApi();
configuration.Services.AddSingleton(setup);
await using var configApp = configuration.Build();
configApp.Urls.Add("http://127.0.0.1:5080");
ConfigureApi(configApp, "LNT Configuration API");
configApp.MapAgentConfiguration(sources);

var sql = WebApplication.CreateBuilder(args);
sql.Services.AddSingleton(sources);
sql.Services.AddMcpServer().WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
    .WithTools<InventoryMcpTools>();
await using var mcpApp = sql.Build();
mcpApp.Urls.Add("http://127.0.0.1:5084");
mcpApp.Use(async (context, next) =>
{
    if (context.Request.Headers["X-Lnt-Mcp"] != token)
    {
        context.Response.StatusCode = 403;
        return;
    }
    await next(context);
});
mcpApp.MapMcp("/mcp");

var runtime = WebApplication.CreateBuilder(args);
runtime.Services.AddAgentOpenApi();
runtime.Services.AddSingleton(setup);
runtime.Services.AddSingleton(connections);
runtime.Services.AddSingleton(new InventoryMcp(token));
runtime.Services.AddMemoryCache(options => options.SizeLimit = 200);
runtime.Services.AddSingleton<AgentActivity>();
runtime.Services.AddTransient<ChatPlanner>();
runtime.Services.AddSingleton<KnowledgeStore>();
runtime.Services.AddTransient<KnowledgeRetriever>();
runtime.Services.AddTransient<KnowledgeChat>();
runtime.Services.AddHostedService<KnowledgeIndexer>();
runtime.Services.AddHttpClient<KnowledgeEmbeddings>(client => client.Timeout = TimeSpan.FromSeconds(75))
    .ConfigurePrimaryHttpMessageHandler(LocalHttp);
runtime.Services.AddHttpClient<AgentModel>(client => client.Timeout = TimeSpan.FromSeconds(120))
    .ConfigurePrimaryHttpMessageHandler(LocalHttp);

await using var agentApp = runtime.Build();
agentApp.Urls.Add("http://127.0.0.1:5083");
ConfigureApi(agentApp, "LNT Agent Runtime");
agentApp.MapAgentRuntime();

try
{
    await configApp.StartAsync();
    await mcpApp.StartAsync();
    await agentApp.RunAsync();
}
finally
{
    await mcpApp.StopAsync();
    await configApp.StopAsync();
}

static HttpClientHandler LocalHttp() => new() { AllowAutoRedirect = false, UseProxy = false };

static void ConfigureApi(WebApplication app, string title)
{
    app.Use(async (context, next) =>
    {
        if (context.GetEndpoint() is not RouteEndpoint endpoint ||
            (!HttpMethods.IsPost(context.Request.Method) && !context.Request.Path.StartsWithSegments("/api/chat")))
        {
            await next(context);
            return;
        }
        using var timing = new AgentTiming("total " + endpoint.RoutePattern.RawText);
        context.Response.Headers["X-Trace-Id"] = System.Diagnostics.Activity.Current?.TraceId.ToString();
        try
        {
            await next(context);
            timing.Status = context.Response.StatusCode.ToString();
        }
        finally
        {
            if (context.RequestAborted.IsCancellationRequested) timing.Status = "cancelled";
        }
    });
    app.Use(async (context, next) =>
    {
        context.Response.Headers.CacheControl = "no-store";
        if (HttpMethods.IsPost(context.Request.Method) &&
            context.Request.Headers[AgentApiDocumentation.ActionHeader] != AgentApiDocumentation.ActionValue)
        {
            await Results.Problem("Yêu cầu thao tác không hợp lệ.", statusCode: 400).ExecuteAsync(context);
            return;
        }
        try { await next(context); }
        catch (WorkflowException exception)
        {
            context.RequestServices.GetService<AgentActivity>()?.Add(exception.Message, "error");
            await Results.Problem(exception.Message, statusCode: exception.Status).ExecuteAsync(context);
        }
        catch (SqlException exception)
        {
            app.Logger.LogError(exception, "SQL Server operation failed.");
            await Results.Problem("Thao tác SQL Server chưa hoàn tất.", statusCode: 503).ExecuteAsync(context);
        }
    });
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", title);
        options.DocumentTitle = title;
    });
}

record PreviewRequest(string? Request, string? ModelId, bool Knowledge = false, Guid? ContinuationId = null);
record ChatReadSession(string Source, ReadPlan Plan, Guid? Revision);
record SqlCheckInput(string? SqlSource);
record DeletePreview(DeleteSelection Selection, string Request, IReadOnlyList<VersionedLine> Rows, Guid? Revision);
record InventoryLine(int Id, string? ItemName, int? Quantity, string? Unit,
    string? SoPhieu = null, string? GioiTinh = null, DateTime? Ngay = null);
record VersionedLine(InventoryLine Line, byte[] Version);
record DeletedLine(int Id, string? ItemName, int? Quantity, string? Unit, DateTime? RestoredAt, string? RestoredBy,
    string? SoPhieu = null, string? GioiTinh = null, DateTime? Ngay = null);
record DeleteBatch(Guid Id, string Code, string Request, DateTime DeletedAt, string DeletedBy, List<DeletedLine> Rows,
    string Table, string? Filter);
record HistoryPage(int Page, bool HasMore, IEnumerable<DeleteBatch> Batches);
sealed class WorkflowException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
