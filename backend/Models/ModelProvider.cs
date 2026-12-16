using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

sealed record ModelMessage(string Role, string Content);

sealed record ModelRequest(AgentSettings Settings, string Input, object? Schema, int MaxTokens,
    string Stage, bool Stream = false, string? Previous = null)
{
    public ModelMessage[] Messages()
    {
        var messages = new List<ModelMessage> { new("system", Settings.Prompt), new("user", Input) };
        if (Previous is not null)
        {
            messages.Add(new("assistant", Previous));
            messages.Add(new("user", "Viết tiếp từ đúng chỗ bị ngắt, không lặp lại phần đã viết."));
        }
        return messages.ToArray();
    }
}

sealed record ModelAnswer(string Text, bool Limited);

abstract class ModelProvider(HttpClient http)
{
    protected HttpClient Client { get; } = http;
    public abstract string Name { get; }
    protected abstract HttpRequestMessage CreateRequest(ModelRequest request);
    protected readonly record struct Part(string? Text, string? Reason);
    protected abstract Part Parse(JsonElement root, bool streaming);
    protected abstract string Stop { get; }
    protected abstract string Limit { get; }
    protected virtual int TimeoutSeconds(int maxTokens) => 60;
    protected virtual string ConnectionError(ModelRequest request) =>
        "Không kết nối được model. Hãy kiểm tra dịch vụ trong Cấu hình.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    protected static HttpRequestMessage Post(Uri url, object body) =>
        new(HttpMethod.Post, url) { Content = JsonContent.Create(body, options: Json) };

    protected static JsonElement First(JsonElement root, string key) =>
        root.TryGetProperty(key, out var list) && list.GetArrayLength() > 0 ? list[0] : default;

    protected static string? Field(JsonElement value, string key) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out var item) ? item.GetString() : null;

    public async Task<ModelAnswer> ChatAsync(ModelRequest request, CancellationToken ct, Func<string, Task>? onText = null)
    {
        using var timing = new AgentTiming(request.Stage);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var seconds = TimeoutSeconds(request.MaxTokens);
        timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
        var answer = new StringBuilder();
        string? reason = null;

        async Task Consume(JsonElement root, bool streaming)
        {
            if (root.TryGetProperty("error", out _))
                throw new WorkflowException(503, "Model gặp lỗi khi đang trả lời.");
            timing.ReadMetrics(root);
            var part = Parse(root, streaming);
            reason = part.Reason ?? reason;
            if (string.IsNullOrEmpty(part.Text)) return;
            if (request.Stream) timing.FirstToken();
            answer.Append(part.Text);
            if (onText is not null) await onText(part.Text);
            if (streaming) timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
        }

        try
        {
            using var message = CreateRequest(request);
            using var response = await Client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
                throw new WorkflowException(503,
                    $"Model trả HTTP {(int)response.StatusCode}. Kiểm tra dịch vụ, tên model hoặc API key trong Cấu hình.");

            if (request.Stream && response.Content.Headers.ContentType?.MediaType == "text/event-stream")
            {
                using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(timeout.Token));
                while (await reader.ReadLineAsync(timeout.Token) is { } line)
                {
                    if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                    var data = line[5..].Trim();
                    if (data == "[DONE]") break;
                    using var json = JsonDocument.Parse(data);
                    await Consume(json.RootElement, true);
                }
            }
            else
            {
                using var json = await response.Content.ReadFromJsonAsync<JsonDocument>(timeout.Token) ?? throw new JsonException();
                await Consume(json.RootElement, false);
            }

            var limited = reason == Limit;
            timing.FinishReason = limited || reason == Stop || reason is "content_filter" or "SAFETY" or null ? reason : "other";
            if (limited)
            {
                timing.Status = "length";
                if (!request.Stream)
                    throw new WorkflowException(503, $"Model hết token ở bước {request.Stage}. Hãy rút gọn yêu cầu rồi thử lại.");
            }
            else if (reason != Stop)
                throw new WorkflowException(503, "Model dừng trước khi hoàn thành câu trả lời.");

            var text = answer.ToString();
            if (string.IsNullOrWhiteSpace(text))
                throw new WorkflowException(503, limited ? "Model hết token trước khi trả lời. Hãy tăng Max Tokens." : "Model trả về nội dung trống.");
            timing.Status = limited ? "length" : "ok";
            return new ModelAnswer(request.Stream ? text : text.Trim(), limited);
        }
        catch (HttpRequestException)
        {
            throw new WorkflowException(503, ConnectionError(request));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            timing.Status = "timeout";
            throw new WorkflowException(503, $"Model quá thời gian chờ ở bước {request.Stage} sau {seconds} giây.");
        }
        catch (OperationCanceledException) { timing.Status = "cancelled"; throw; }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException)
        {
            throw new WorkflowException(503, "Model trả kết quả không hợp lệ. Hãy kiểm tra cấu hình model.");
        }
    }
}
