using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

static class AgentRuntime
{
    public static void MapAgentRuntime(this WebApplication app)
    {
        var api = app.MapGroup("/api");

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
        api.MapGet("/activity", (AgentActivity activity) => TypedResults.Ok(activity.Recent()))
            .WithTags("Hoạt động").WithSummary("Xem các bước agent vừa thực hiện");

        api.MapGet("/knowledge", async (AgentSetup setup, KnowledgeStore store, KnowledgeEmbeddings embeddings, CancellationToken ct) =>
        {
            setup.RequireReady();
            return Results.Ok(new { model = embeddings.Model, files = await store.ListAsync(ct) });
        }).WithTags("Kho quy trình").WithSummary("Liệt kê tài liệu và trạng thái chỉ mục RAG");

        api.MapPost("/knowledge/upload", async (HttpRequest request, AgentSetup setup, KnowledgeStore store, CancellationToken ct) =>
        {
            setup.RequireReady();
            if (!request.HasFormContentType || request.ContentLength > KnowledgeExtraction.FileLimit + 64 * 1024)
                throw new WorkflowException(400, "Chọn một tệp PDF, DOCX, TXT hoặc MD tối đa 8 MB.");
            var form = await request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file");
            if (form.Files.Count != 1 || file is null || file.Length == 0 || file.Length > KnowledgeExtraction.FileLimit)
                throw new WorkflowException(400, "Chọn một tệp PDF, DOCX, TXT hoặc MD tối đa 8 MB.");
            var name = Path.GetFileName(file.FileName);
            if (name.Length is < 1 or > 200 || name.Any(char.IsControl) || !KnowledgeExtraction.Supported(name))
                throw new WorkflowException(422, "Định dạng tài liệu chưa được hỗ trợ. Dùng PDF, DOCX, TXT hoặc MD.");
            Guid? documentId = null;
            if (form.TryGetValue("documentId", out var value) && !string.IsNullOrWhiteSpace(value))
            {
                if (!Guid.TryParse(value, out var id)) throw new WorkflowException(400, "Mã tài liệu không hợp lệ.");
                documentId = id;
            }
            using var data = new MemoryStream((int)file.Length);
            await file.CopyToAsync(data, ct);
            return Results.Ok(new { versionId = await store.UploadAsync(documentId, name, data.ToArray(), ct) });
        }).WithTags("Kho quy trình").WithSummary("Tải tài liệu hoặc thêm phiên bản mới").DocumentKnowledgeUpload();

        api.MapPost("/knowledge/versions/{id:guid}/index", async (Guid id, AgentSetup setup,
            KnowledgeStore store, KnowledgeEmbeddings embeddings, CancellationToken ct) =>
        {
            setup.RequireReady();
            await store.QueueAsync(id, embeddings.IndexKey, ct);
            return Results.Accepted();
        }).WithTags("Kho quy trình").WithSummary("Đưa phiên bản tài liệu vào hàng đợi lập chỉ mục")
            .Produces(StatusCodes.Status202Accepted);

        api.MapGet("/knowledge/files/{version:guid}", async (Guid version, AgentSetup setup, KnowledgeStore store, CancellationToken ct) =>
        {
            setup.RequireReady();
            var file = await store.DownloadAsync(version, ct);
            return file is { } item ? Results.File(item.Content, "application/octet-stream", item.Name) : Results.NotFound();
        }).WithTags("Kho quy trình").WithSummary("Tải tệp gốc theo mã phiên bản")
            .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream")
            .Produces(StatusCodes.Status404NotFound);

        api.MapPost("/knowledge/{id:guid}/remove", async (Guid id, AgentSetup setup, KnowledgeStore store, CancellationToken ct) =>
        {
            setup.RequireReady();
            await store.RemoveAsync(id, ct);
            return TypedResults.NoContent();
        }).WithTags("Kho quy trình").WithSummary("Gỡ tài liệu, các phiên bản và chỉ mục");

        api.MapGet("/chat/models", async (AgentSetup setup, LocalModel model, CancellationToken ct) =>
        {
            var settings = setup.RequireReady();
            var catalog = settings.Models.Select(profile => new { profile.Id, profile.Provider, profile.Model })
                .Concat((await model.LocalModelsAsync(settings, ct)).Select(name =>
                    new { Id = $"local|{name}", Provider = "local", Model = name }))
                .DistinctBy(profile => profile.Id);
            return Results.Ok(catalog);
        }).WithTags("Chat").WithSummary("Liệt kê các model có thể dùng trong chat");

        api.MapPost("/chat", async (PreviewRequest request, AgentSetup setup, ChatPlanner planner, InventoryMcp mcp, AgentModel model, HttpContext context,
            KnowledgeChat knowledge, KnowledgeRetriever retriever, AgentActivity activity, IMemoryCache cache, CancellationToken ct) =>
        {
            var settings = setup.RequireReady().WithModel(request.ModelId);
            var input = RequestText(request.Request);
            if (request.Knowledge) return Results.Ok(await knowledge.AnswerAsync(input, settings, ct));

            var route = request.ContinuationId.HasValue ? "chat" : await planner.RouteAsync(input, settings, ct);
            if (route == "chat")
                return await model.RespondAsync(settings, input, request.ContinuationId, context, cache, activity, ct);
            if (route == "policy") return Results.Ok(await knowledge.AnswerAsync(input, settings, ct));

            var (decision, passages, citations) = await Decide(input, settings, retriever, mcp, planner, activity, ct);
            if (decision.Tool == "answer_policy")
                return Results.Ok(await knowledge.AnswerAsync(input, settings, ct, passages));
            if (decision.Tool == "respond")
                return Results.Ok(new KnowledgeReply("knowledge",
                    string.IsNullOrWhiteSpace(decision.Message) ? "Tôi cần thêm thông tin để xử lý yêu cầu này." : decision.Message,
                    citations));

            if (decision.Tool == "preview_inventory_receipt")
            {
                var selection = DeleteFilter.FromPlan(new ReadPlan("delete", decision.Table, decision.Filters));
                var preview = await CreatePreview(selection, input, settings, mcp, activity, cache, ct);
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
        }).WithTags("Chat").WithSummary("Trò chuyện, hỏi quy trình hoặc thao tác dữ liệu qua MCP");

        api.MapGet("/chat/{id:guid}", async (Guid id, [FromQuery] int? page, AgentSetup setup, InventoryMcp mcp,
            IMemoryCache cache, CancellationToken ct) =>
        {
            var settings = setup.RequireReady();
            if (!cache.TryGetValue<ChatReadSession>(id, out var session) || session is null || session.Revision != settings.Revision)
                throw new WorkflowException(409, "Phiên tra cứu đã hết hạn. Hãy gửi lại yêu cầu.");
            return Results.Ok(await mcp.QueryAsync(session.Source, session.Plan, Math.Max(page ?? 1, 1), ct));
        }).WithTags("Chat").WithSummary("Lấy trang tiếp theo");

        api.MapPost("/previews", async (PreviewRequest request, ChatPlanner planner, KnowledgeRetriever retriever,
            AgentSetup setup, InventoryMcp mcp, AgentActivity activity, IMemoryCache cache, CancellationToken ct) =>
        {
            var settings = setup.RequireReady().WithModel(request.ModelId);
            var input = RequestText(request.Request);
            var (decision, _, _) = await Decide(input, settings, retriever, mcp, planner, activity, ct);
            if (decision.Tool != "preview_inventory_receipt")
                throw new WorkflowException(422, string.IsNullOrWhiteSpace(decision.Message)
                    ? "Agent chưa có căn cứ để đề xuất xóa." : decision.Message);
            var selection = DeleteFilter.FromPlan(new ReadPlan("delete", decision.Table, decision.Filters));
            return Results.Ok(await CreatePreview(selection, input, settings, mcp, activity, cache, ct));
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

    private static async Task<(AgentDecision Decision, IndexedPassage[] Passages, KnowledgeCitation[] Citations)> Decide(
        string input, AgentSettings settings, KnowledgeRetriever retriever, InventoryMcp mcp, ChatPlanner planner,
        AgentActivity activity, CancellationToken ct)
    {
        var passages = await retriever.SearchAsync(input, ct);
        if (settings.Provider != "local" && passages.Length > 0)
            throw new WorkflowException(422, "Câu này có quy trình nội bộ liên quan. Hãy chọn model Local để tiếp tục.");
        activity.Add($"Đã lấy {passages.Length} đoạn từ RAG. Đang để model chọn công cụ.");
        var tables = await mcp.SchemaAsync(settings.SqlSource ?? "default", ct);
        var decision = await planner.DecideAsync(input, settings, tables, passages, ct);
        var citations = decision.Sources.Select(id => KnowledgeRetriever.Citation(passages[id - 1])).ToArray();
        return (decision, passages, citations);
    }

    private static string RequestText(string? request)
    {
        var input = request?.Trim();
        return string.IsNullOrEmpty(input) || input.Length > 1000
            ? throw new WorkflowException(400, "Nhập yêu cầu tối đa 1.000 ký tự.") : input;
    }

    private static async Task<object> CreatePreview(DeleteSelection selection, string input, AgentSettings settings,
        InventoryMcp mcp, AgentActivity activity, IMemoryCache cache, CancellationToken ct)
    {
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

    private static async Task<IResult> Restore(Guid id, int? lineId, AgentSetup setup, InventoryMcp mcp, AgentActivity activity, CancellationToken ct)
    {
        var settings = setup.RequireReady();
        var count = await mcp.RestoreAsync(settings.SqlSource ?? "default", id, lineId, ct);
        activity.Add($"Đã khôi phục {count} dòng qua MCP.", "done");
        return Results.Ok(new { restoredCount = count });
    }
}
