using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

static class ChatEndpoints
{
    public static void MapChatEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/chat/models", async (AgentSetup setup, LocalModel model, CancellationToken ct) =>
        {
            var settings = setup.RequireReady();
            var catalog = settings.Models.Select(profile => new { profile.Id, profile.Provider, profile.Model })
                .Concat((await model.ListAsync(settings, ct)).Select(name =>
                    new { Id = $"local|{name}", Provider = "local", Model = name }))
                .DistinctBy(profile => profile.Id);
            return Results.Ok(catalog);
        }).WithTags("Chat").WithSummary("Liệt kê các model có thể dùng trong chat");

        api.MapPost("/chat", async (ChatRequest request, AgentSetup setup, RouterAgent router,
            ChatAgent agent, HttpContext context, CancellationToken ct) =>
        {
            var input = AgentWorkflow.RequestText(request.Request);
            var settings = await router.SelectAsync(setup.RequireReady(), request.ModelId, input, request.ContinuationId, ct);
            if (settings is null)
                return Results.Ok(new { kind = "chat", answer = "Bạn có thể nói rõ mục đích và nội dung cần hỗ trợ để tôi chọn đúng Agent không?" });
            context.Response.Headers["X-Agent-Id"] = settings.Worker.Id;
            context.Response.Headers["X-Agent-Model"] = settings.ActiveModel.Id;
            return await agent.RespondAsync(input, settings, request.ContinuationId, context, ct);
        }).WithTags("Chat").WithSummary("Trò chuyện, hỏi quy trình hoặc thao tác dữ liệu qua MCP");

        api.MapGet("/chat/{id:guid}", async (Guid id, [FromQuery] int? page, AgentSetup setup, InventoryMcp mcp,
            IMemoryCache cache, CancellationToken ct) =>
        {
            var settings = setup.RequireReady();
            if (!cache.TryGetValue<ChatReadSession>(id, out var session) || session is null || session.Revision != settings.Revision)
                throw new WorkflowException(409, "Phiên tra cứu đã hết hạn. Hãy gửi lại yêu cầu.");
            return Results.Ok(await mcp.QueryAsync(session.Source, session.Plan, Math.Max(page ?? 1, 1), ct));
        }).WithTags("Chat").WithSummary("Lấy trang tiếp theo");
    }
}
