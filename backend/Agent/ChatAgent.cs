using Microsoft.Extensions.Caching.Memory;

sealed class ChatAgent(ChatPlanner planner, InventoryMcp mcp, AgentModel model, KnowledgeChat knowledge,
    KnowledgeRetriever retriever, AgentActivity activity, IMemoryCache cache)
{
    public async Task<IResult> RespondAsync(string input, AgentSettings settings,
        Guid? continuationId, HttpContext context, CancellationToken ct)
    {
        if (settings.Worker.Tools.Length == 0 && settings.Worker.Rag == "none")
            return await model.RespondAsync(settings, input, continuationId, context, cache, activity, ct);
        if (settings.Worker.Tools.Length == 0) return Results.Ok(await knowledge.AnswerAsync(input, settings, ct));

        var (decision, passages, citations) = await AgentWorkflow.Decide(input, settings, retriever, mcp, planner, activity, ct);
        if (decision.Tool == "answer_policy")
            return Results.Ok(await knowledge.AnswerAsync(input, settings, ct, passages));
        if (decision.Tool == "respond")
            return Results.Ok(new KnowledgeReply("knowledge",
                string.IsNullOrWhiteSpace(decision.Message) ? "Tôi cần thêm thông tin để xử lý yêu cầu này." : decision.Message,
                citations));

        if (decision.Tool == "preview_inventory_receipt")
        {
            var selection = DeleteFilter.FromPlan(new ReadPlan("delete", decision.Table, decision.Filters));
            var preview = await AgentWorkflow.CreatePreview(selection, input, settings, mcp, activity, cache, ct);
            return Results.Ok(new { kind = "preview", preview, sources = citations });
        }

        var source = settings.SqlSource ?? "default";
        var plan = new ReadPlan(decision.Tool == "count_rows" ? "count" : "read", decision.Table, decision.Filters);
        activity.Add($"Đang gọi công cụ {decision.Tool} qua MCP.");
        var result = await mcp.QueryAsync(source, plan, 1, ct);
        var id = Guid.NewGuid();
        if (result.TotalCount is null)
            cache.Set(id, new ChatReadSession(source, plan, settings.Revision),
                new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(20), Size = 1 });
        activity.Add(result.TotalCount is { } total ? $"Đã đếm {total} dòng." : $"Trang đầu có {result.Rows.Length} dòng.", "done");
        return Results.Ok(new { kind = "read", id, result, sources = citations });
    }
}
