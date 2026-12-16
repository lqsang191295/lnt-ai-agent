using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

sealed class AgentModel(IEnumerable<ModelProvider> providers)
{
    private readonly Dictionary<string, ModelProvider> models = providers.ToDictionary(model => model.Name);

    private ModelProvider Resolve(AgentSettings settings) =>
        models.TryGetValue(settings.Provider, out var model) ? model
            : throw new WorkflowException(422, "Nhà cung cấp model chưa được hỗ trợ.");

    public Task<ModelAnswer> CheckConnectionAsync(AgentSettings settings, CancellationToken ct) =>
        Resolve(settings).ChatAsync(new ModelRequest(settings, "Kiểm tra kết nối. Hãy trả lời ngắn gọn bằng OK.",
            null, 64, "model.check"), ct);

    public async Task<JsonElement> GenerateAsync(AgentSettings settings, string task, string input,
        object schema, int maxTokens, CancellationToken ct, string stage)
    {
        var request = new ModelRequest(settings, $"{task}\n\n{input}", schema, maxTokens, stage);
        var answer = await Resolve(settings).ChatAsync(request, ct);
        try
        {
            using var result = JsonDocument.Parse(answer.Text);
            return result.RootElement.ValueKind == JsonValueKind.Object ? result.RootElement.Clone() : throw new JsonException();
        }
        catch (JsonException)
        {
            throw new WorkflowException(503, "Model trả kết quả có cấu trúc không hợp lệ.");
        }
    }

    private sealed record PendingChat(string Input, string Tail, string ModelId, Guid? Revision, string AgentId);

    public static string ContinuationAgent(IMemoryCache cache, Guid id, Guid? revision, string input)
    {
        if (!cache.TryGetValue(("chat", id), out PendingChat? previous) || previous is null ||
            previous.Revision != revision || previous.Input != input)
            throw new WorkflowException(409, "Phiên trả lời đã hết hạn hoặc cấu hình đã thay đổi. Hãy gửi lại câu hỏi.");
        return previous.AgentId;
    }

    public async Task<IResult> RespondAsync(AgentSettings settings, string input, Guid? continuationId,
        HttpContext context, IMemoryCache cache, AgentActivity activity, CancellationToken ct)
    {
        PendingChat? previous = null;
        if (continuationId is Guid id)
        {
            if (!cache.TryGetValue(("chat", id), out previous) || previous is null ||
                previous.Revision != settings.Revision || previous.ModelId != settings.ActiveModel.Id || previous.Input != input)
                throw new WorkflowException(409, "Phiên trả lời đã hết hạn hoặc cấu hình đã thay đổi. Hãy gửi lại câu hỏi.");
        }

        var streaming = context.Request.Headers.Accept.Contains("application/x-ndjson");
        if (streaming) context.Response.Headers.CacheControl = "no-store, no-transform";
        async Task Emit(object data)
        {
            context.Response.ContentType ??= "application/x-ndjson; charset=utf-8";
            await context.Response.WriteAsync(JsonSerializer.Serialize(data) + "\n", ct);
            await context.Response.Body.FlushAsync(ct);
        }
        var request = new ModelRequest(settings, input, null, settings.MaxTokens, "model.chat", true, previous?.Tail);
        try
        {
            var result = await Resolve(settings).ChatAsync(request, ct, streaming ? text => Emit(new { delta = text }) : null);
            var answer = result.Text;
            Guid? next = null;
            if (result.Limited)
            {
                next = Guid.NewGuid();
                var tail = previous?.Tail + answer;
                if (tail.Length > 1800) tail = tail[^1800..];
                cache.Set(("chat", next.Value), new PendingChat(input, tail, settings.ActiveModel.Id, settings.Revision, settings.Worker.Id),
                    new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(20), Size = 1 });
            }
            activity.Add(result.Limited ? "Đã đạt giới hạn token, có thể viết tiếp." : $"Đã trả lời trực tiếp bằng {settings.Model}.", "done");
            if (!streaming) return Results.Ok(new { kind = "chat", answer, continuationId = next });
            await Emit(new { done = true, continuationId = next });
        }
        catch (Exception ex) when (context.Response.HasStarted && !ct.IsCancellationRequested)
        {
            var error = ex is WorkflowException ? ex.Message : "Kết nối bị gián đoạn. Câu trả lời chưa hoàn chỉnh.";
            activity.Add(error, "error");
            await Emit(new { error });
        }
        return Results.Empty;
    }
}
