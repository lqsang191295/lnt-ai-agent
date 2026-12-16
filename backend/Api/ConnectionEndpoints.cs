static class ConnectionEndpoints
{
    public static void MapConnectionEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/setup/model-check", async (SetupInput input, AgentSetup setup, AgentModel model, CancellationToken ct) =>
        {
            await model.CheckConnectionAsync(setup.Validate(input, final: false), ct);
            return Results.Ok(new { connected = true });
        }).WithTags("Kiểm tra kết nối").WithSummary("Kiểm tra model");
        api.MapPost("/setup/sql-check", async (SqlCheckInput input, InventoryMcp mcp, CancellationToken ct) =>
        {
            await mcp.CheckAsync(input.SqlSource ?? "default", ct);
            return Results.Ok(new { connected = true });
        }).WithTags("Kiểm tra kết nối").WithSummary("Kiểm tra SQL Server qua MCP");
    }
}
