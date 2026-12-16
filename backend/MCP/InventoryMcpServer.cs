using ModelContextProtocol.AspNetCore;

static class InventoryMcpServer
{
    public static WebApplication Build(string[] args, InventorySources sources, string token)
    {
        var sql = WebApplication.CreateBuilder(args);
        sql.Services.AddSingleton(sources);
        sql.Services.AddMcpServer().WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
            .WithTools<InventoryMcpTools>();
        var mcpApp = sql.Build();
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
        return mcpApp;
    }
}
