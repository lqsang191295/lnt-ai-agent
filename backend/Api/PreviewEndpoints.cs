using Microsoft.Extensions.Caching.Memory;

static class PreviewEndpoints
{
    public static void MapPreviewEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/previews", async (PreviewRequest request, RouterAgent router, ChatPlanner planner, KnowledgeRetriever retriever,
            AgentSetup setup, InventoryMcp mcp, AgentActivity activity, IMemoryCache cache, CancellationToken ct) =>
        {
            var input = AgentWorkflow.RequestText(request.Request);
            var settings = await router.SelectAsync(setup.RequireReady(), request.ModelId, input, null, ct)
                ?? throw new WorkflowException(422, "Hãy nêu rõ yêu cầu xem trước xóa.");
            settings.Worker.RequireTool("preview_inventory_receipt");
            var (decision, _, _) = await AgentWorkflow.Decide(input, settings, retriever, mcp, planner, activity, ct);
            if (decision.Tool != "preview_inventory_receipt")
                throw new WorkflowException(422, string.IsNullOrWhiteSpace(decision.Message)
                    ? "Agent chưa có căn cứ để đề xuất xóa." : decision.Message);
            var selection = DeleteFilter.FromPlan(new ReadPlan("delete", decision.Table, decision.Filters));
            return Results.Ok(await AgentWorkflow.CreatePreview(selection, input, settings, mcp, activity, cache, ct));
        }).WithTags("Xóa dữ liệu").WithSummary("Tạo bản xem trước sau khi đối chiếu quy trình");

        api.MapPost("/previews/{id:guid}/confirm", async (Guid id, AgentSetup setup, InventoryMcp mcp,
            AgentActivity activity, IMemoryCache cache, CancellationToken ct) =>
        {
            var settings = setup.RequireReady();
            cache.TryGetValue<DeletePreview>(id, out var preview);
            if (preview is not null && preview.Revision != settings.Revision)
                throw new WorkflowException(409, "Cấu hình đã thay đổi. Hãy xem trước lại.");
            var count = await mcp.ConfirmAsync(settings.SqlSource ?? "default", id, preview, ct);
            cache.Remove(id);
            activity.Add($"Đã ghi lịch sử xóa {count} dòng qua MCP.", "done");
            return Results.Ok(new { batchId = id, deletedCount = count });
        }).WithTags("Xóa dữ liệu").WithSummary("Xác nhận xóa và ghi lịch sử");

        api.MapPost("/previews/{id:guid}/cancel", (Guid id, AgentActivity activity, IMemoryCache cache) =>
        {
            cache.Remove(id);
            activity.Add("Đã hủy bản xem trước.", "done");
            return Results.Ok(new { cancelled = true });
        }).WithTags("Xóa dữ liệu").WithSummary("Hủy bản xem trước");
    }
}
