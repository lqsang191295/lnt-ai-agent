using Microsoft.AspNetCore.Mvc;

static class HistoryEndpoints
{
    public static void MapHistoryEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/history", async ([FromQuery] int? page, AgentSetup setup, InventoryMcp mcp, CancellationToken ct) =>
            TypedResults.Ok(await mcp.HistoryAsync(setup.Current.SqlSource ?? "default", page ?? 1, ct)))
            .WithTags("Lịch sử và khôi phục").WithSummary("Xem các lượt xóa");
        api.MapPost("/history/{id:guid}/restore", (Guid id, AgentSetup setup, InventoryMcp mcp, AgentActivity activity, CancellationToken ct) =>
            Restore(id, null, setup, mcp, activity, ct))
            .WithTags("Lịch sử và khôi phục").WithSummary("Khôi phục một lượt xóa");
        api.MapPost("/history/{id:guid}/lines/{lineId:int}/restore",
            (Guid id, int lineId, AgentSetup setup, InventoryMcp mcp, AgentActivity activity, CancellationToken ct) =>
                Restore(id, lineId, setup, mcp, activity, ct))
            .WithTags("Lịch sử và khôi phục").WithSummary("Khôi phục một dòng");
    }

    private static async Task<IResult> Restore(Guid id, int? lineId, AgentSetup setup, InventoryMcp mcp, AgentActivity activity, CancellationToken ct)
    {
        var settings = setup.RequireReady();
        var count = await mcp.RestoreAsync(settings.SqlSource ?? "default", id, lineId, ct);
        activity.Add($"Đã khôi phục {count} dòng qua MCP.", "done");
        return Results.Ok(new { restoredCount = count });
    }
}
