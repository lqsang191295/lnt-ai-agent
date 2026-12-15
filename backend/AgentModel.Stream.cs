using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

sealed partial class AgentModel
{
    private sealed record PendingChat(string Input, string Tail, string ModelId, Guid? Revision);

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
        var run = new ChatRun(previous?.Tail, streaming ? Emit : null);
        try
        {
            var answer = await CompleteAsync(settings, input, null, settings.MaxTokens, ct, "model.chat", run);
            Guid? next = null;
            if (run.Limited)
            {
                next = Guid.NewGuid();
                var tail = previous?.Tail + answer;
                if (tail.Length > 1800) tail = tail[^1800..];
                cache.Set(("chat", next.Value), new PendingChat(input, tail, settings.ActiveModel.Id, settings.Revision),
                    new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(20), Size = 1 });
            }
            activity.Add(run.Limited ? "Đã đạt giới hạn token, có thể viết tiếp." : $"Đã trả lời trực tiếp bằng {settings.Model}.", "done");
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

    private static bool IsLimit(string? reason) => reason is "length" or "MAX_TOKENS" or "max_tokens";
    private static string? KnownReason(string? reason) => reason switch
    {
        "stop" or "STOP" or "end_turn" or "length" or "MAX_TOKENS" or "max_tokens" or "content_filter" or "SAFETY" or null => reason,
        _ => "other"
    };

    private static JsonElement First(JsonElement root, string key) =>
        root.TryGetProperty(key, out var list) && list.GetArrayLength() > 0 ? list[0] : default;

    private static string? Field(JsonElement value, string key) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out var item) ? item.GetString() : null;

    private static string? StopReason(JsonElement root, string provider) => provider switch
    {
        "gemini" => Field(First(root, "candidates"), "finishReason"),
        "anthropic" => Field(root.TryGetProperty("delta", out var delta) ? delta : root, "stop_reason"),
        _ => Field(First(root, "choices"), "finish_reason")
    };

    private sealed class ChatRun(string? previous, Func<object, Task>? emit)
    {
        public string? Previous => previous;
        public bool Limited { get; private set; }
        private readonly StringBuilder answer = new();

        private async Task Append(string? text, AgentTiming timing)
        {
            if (string.IsNullOrEmpty(text)) return;
            timing.FirstToken();
            answer.Append(text);
            if (emit is not null) await emit(new { delta = text });
        }

        private string Finish(string? reason, AgentTiming timing)
        {
            timing.FinishReason = KnownReason(reason);
            Limited = IsLimit(reason);
            if (!Limited && reason is not ("stop" or "STOP" or "end_turn"))
                throw new WorkflowException(503, "Model dừng trước khi hoàn thành câu trả lời.");
            var text = answer.ToString();
            if (string.IsNullOrWhiteSpace(text))
                throw new WorkflowException(503, Limited ? "Model hết token trước khi trả lời. Hãy tăng Max Tokens." : "Model trả về nội dung trống.");
            timing.Status = Limited ? "length" : "ok";
            return text;
        }

        public async Task<string> ReadAsync(HttpContent content, string provider, AgentTiming timing,
            CancellationTokenSource timeout, int seconds)
        {
            using var reader = new StreamReader(await content.ReadAsStreamAsync(timeout.Token));
            string? reason = null;
            while (await reader.ReadLineAsync(timeout.Token) is { } line)
            {
                if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                var data = line[5..].Trim();
                if (data == "[DONE]") break;
                using var json = JsonDocument.Parse(data);
                var root = json.RootElement;
                if (root.TryGetProperty("error", out _)) throw new WorkflowException(503, "Model gặp lỗi khi đang trả lời.");
                timing.ReadMetrics(root);
                reason = StopReason(root, provider) ?? reason;
                var size = answer.Length;
                if (provider == "anthropic")
                {
                    if (Field(root, "type") == "content_block_delta")
                        await Append(Field(root.GetProperty("delta"), "text"), timing);
                }
                else if (provider == "gemini")
                {
                    var candidate = First(root, "candidates");
                    if (candidate.ValueKind == JsonValueKind.Object && candidate.TryGetProperty("content", out var message))
                        await Append(Parts(message), timing);
                }
                else
                {
                    var choice = First(root, "choices");
                    if (choice.ValueKind == JsonValueKind.Object && choice.TryGetProperty("delta", out var delta))
                        await Append(Field(delta, "content"), timing);
                }
                if (answer.Length > size) timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
            }
            return Finish(reason, timing);
        }

        private static string Parts(JsonElement message) => string.Concat(message.GetProperty("parts").EnumerateArray()
            .Where(part => !part.TryGetProperty("thought", out var thought) || !thought.GetBoolean())
            .Select(part => Field(part, "text")));

        public async Task<string> ReadSingleAsync(JsonElement root, string provider, string? reason, AgentTiming timing)
        {
            var text = provider switch
            {
                "gemini" => Parts(First(root, "candidates").GetProperty("content")),
                "anthropic" => string.Concat(root.GetProperty("content").EnumerateArray()
                    .Where(part => Field(part, "type") == "text").Select(part => Field(part, "text"))),
                _ => Field(First(root, "choices").GetProperty("message"), "content")
            };
            await Append(text, timing);
            return Finish(reason, timing);
        }
    }
}
