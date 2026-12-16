using System.Security.Cryptography;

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
configApp.ConfigureApi("LNT Configuration API");
configApp.MapAgentConfiguration(sources);

await using var mcpApp = InventoryMcpServer.Build(args, sources, token);

var runtime = WebApplication.CreateBuilder(args);
runtime.Services.AddAgentOpenApi();
runtime.Services.AddSingleton(setup);
runtime.Services.AddSingleton(connections);
runtime.Services.AddSingleton(new InventoryMcp(token));
runtime.Services.AddMemoryCache(options => options.SizeLimit = 200);
runtime.Services.AddSingleton<AgentActivity>();
runtime.Services.AddTransient<ChatPlanner>();
runtime.Services.AddTransient<RouterAgent>();
runtime.Services.AddTransient<ChatAgent>();
runtime.Services.AddRag(LocalHttp);
runtime.Services.AddAgentModels(LocalHttp);

await using var agentApp = runtime.Build();
agentApp.Urls.Add("http://127.0.0.1:5083");
agentApp.ConfigureApi("LNT Agent Runtime");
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
