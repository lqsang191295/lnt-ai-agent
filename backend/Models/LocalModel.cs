using System.Text.Json;

sealed class LocalModel(HttpClient http) : ChatCompletionsModel(http)
{
    public override string Name => "local";
    protected override int TimeoutSeconds(int maxTokens) => maxTokens > 160 ? 120 : 60;

    protected override HttpRequestMessage CreateRequest(ModelRequest request)
    {
        var endpoint = new Uri(AgentSettings.LocalEndpoint(request.Settings.LocalUrl));
        return Post(new Uri(endpoint, "v1/chat/completions"), new
        {
            model = request.Settings.Model,
            messages = request.Messages(),
            temperature = request.Schema is null ? 0.5 : 0,
            max_tokens = request.MaxTokens,
            stream = request.Stream,
            chat_template_kwargs = new { enable_thinking = false },
            response_format = request.Schema is null ? null : new { type = "json_object", schema = request.Schema },
        });
    }

    protected override string ConnectionError(ModelRequest request)
    {
        var url = new Uri(request.Settings.LocalUrl);
        var hint = url.Port == 8091 && request.Settings.Model == "lnt-qwen"
            ? "Chạy run-model.cmd ở thư mục dự án, đợi Qwen tải xong rồi thử lại."
            : "Kiểm tra địa chỉ và khởi động dịch vụ model rồi thử lại.";
        return $"Không kết nối được model tại {url.Authority}. {hint}";
    }

    public async Task<string[]> ListAsync(AgentSettings settings, CancellationToken ct)
    {
        try
        {
            var local = settings.WithModel("local|catalog");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            using var result = await Client.GetFromJsonAsync<JsonDocument>(
                new Uri(new Uri(local.LocalUrl), "v1/models"), timeout.Token);
            if (result is null || !result.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
                return [];
            return data.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object
                && item.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                .Select(item => item.GetProperty("id").GetString()!)
                .Where(AgentSettings.IsModelName).Distinct().Take(100).ToArray();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return [];
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or WorkflowException)
        {
            return [];
        }
    }
}
