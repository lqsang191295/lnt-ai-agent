using Microsoft.Extensions.Caching.Memory;

static class AgentWorkflow
{
    public static async Task<(AgentDecision Decision, IndexedPassage[] Passages, KnowledgeCitation[] Citations)> Decide(
        string input, AgentSettings settings, KnowledgeRetriever retriever, InventoryMcp mcp, ChatPlanner planner,
        AgentActivity activity, CancellationToken ct)
    {
        if (settings.Worker.Tools.Length == 0 || settings.Worker.Rag == "none")
            throw new WorkflowException(403, "Agent cần quyền SQL và nguồn quy trình để xử lý.");
        var passages = await retriever.SearchAsync(input, settings.Worker, ct);
        if (settings.Provider != "local" && passages.Length > 0)
            throw new WorkflowException(422, "Câu này có quy trình nội bộ liên quan. Hãy chọn model Local để tiếp tục.");
        activity.Add($"Đã lấy {passages.Length} đoạn từ RAG. Đang để model chọn công cụ.");
        var tables = await mcp.SchemaAsync(settings.SqlSource ?? "default", ct);
        var decision = await planner.DecideAsync(input, settings, tables, passages, ct);
        var citations = decision.Sources.Select(id => KnowledgeRetriever.Citation(passages[id - 1])).ToArray();
        return (decision, passages, citations);
    }

    public static string RequestText(string? request)
    {
        var input = request?.Trim();
        return string.IsNullOrEmpty(input) || input.Length > 1000
            ? throw new WorkflowException(400, "Nhập yêu cầu tối đa 1.000 ký tự.") : input;
    }

    public static async Task<object> CreatePreview(DeleteSelection selection, string input, AgentSettings settings,
        InventoryMcp mcp, AgentActivity activity, IMemoryCache cache, CancellationToken ct)
    {
        settings.Worker.RequireTool("preview_inventory_receipt");
        var rows = await mcp.PreviewAsync(settings.SqlSource ?? "default", selection, ct);
        if (rows.Count == 0)
            throw new WorkflowException(404, $"Không tìm thấy dòng nào khớp điều kiện trong {selection.Label}.");
        if (rows.Count > 100)
            throw new WorkflowException(409, "Có hơn 100 dòng khớp điều kiện. Hãy thu hẹp bộ lọc.");
        var previewId = Guid.NewGuid();
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(5);
        cache.Set(previewId, new DeletePreview(selection, input, rows, settings.Revision),
            new MemoryCacheEntryOptions { AbsoluteExpiration = expiresAt, Size = 1 });
        activity.Add($"Đã xem trước {rows.Count} dòng. Đang chờ bạn xác nhận.", "waiting");
        return new { previewId, selection.Code, selection.Table, filter = selection.Description,
            expiresAt, rows = rows.Select(row => row.Line) };
    }
}
