using System.Net.Http.Headers;
using System.Text.Json;

sealed partial class AgentModel(HttpClient http)
{
    public async Task<string[]> LocalModelsAsync(AgentSettings settings, CancellationToken ct)
    {
        try
        {
            var local = settings.WithModel("local|catalog");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            using var result = await http.GetFromJsonAsync<JsonDocument>(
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

    public Task<string> CheckConnectionAsync(AgentSettings settings, CancellationToken ct) =>
        CompleteAsync(settings, "Kiểm tra kết nối. Hãy trả lời ngắn gọn bằng OK.", null, 64, ct, "model.check");

    public async Task<JsonElement> GenerateAsync(AgentSettings settings, string task, string input,
        object schema, int maxTokens, CancellationToken ct, string stage)
    {
        var text = await CompleteAsync(settings, $"{task}\n\n{input}", schema, maxTokens, ct, stage);
        try
        {
            using var result = JsonDocument.Parse(text);
            return result.RootElement.ValueKind == JsonValueKind.Object ? result.RootElement.Clone() : throw new JsonException();
        }
        catch (JsonException)
        {
            throw new WorkflowException(503, "Model trả kết quả có cấu trúc không hợp lệ.");
        }
    }

    private async Task<string> CompleteAsync(AgentSettings settings, string input, object? schema, int maxTokens, CancellationToken ct, string stage, ChatRun? chat = null)
    {
        using var timing = new AgentTiming(stage);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var seconds = settings.Provider == "local" && maxTokens > 160 ? 120 : 60;
        timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
        var messages = new[] { new { role = "system", content = settings.Prompt }, new { role = "user", content = input } };
        var stream = chat is not null;
        if (chat?.Previous is { } previous)
        {
            messages = [.. messages, new { role = "assistant", content = previous },
                new { role = "user", content = "Viết tiếp từ đúng chỗ bị ngắt, không lặp lại phần đã viết." }];
        }
        var geminiMethod = stream ? "streamGenerateContent?alt=sse" : "generateContent";
        var model = settings.Model;
        var (url, body) = settings.Provider switch
        {
            "local" => (new Uri(new Uri(settings.LocalUrl), "v1/chat/completions"), (object)new
            {
                model, messages, temperature = schema is null ? 0.5 : 0, max_tokens = maxTokens, stream,
                chat_template_kwargs = new { enable_thinking = false },
                response_format = schema is null ? null : new { type = "json_object", schema },
            }),
            "openai" => (new Uri("https://api.openai.com/v1/chat/completions"), (object)new
            {
                model, messages, stream, max_completion_tokens = stream ? maxTokens : Math.Max(256, maxTokens),
                response_format = schema is null ? null : new { type = "json_schema", json_schema = new
                    { name = "agent_result", strict = true, schema } },
            }),
            "gemini" => (new Uri($"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:{geminiMethod}"), (object)new
            {
                systemInstruction = new { parts = new[] { new { text = settings.Prompt } } },
                contents = messages.Skip(1).Select(m => new { role = m.role == "assistant" ? "model" : "user", parts = new[] { new { text = m.content } } }),
                generationConfig = stream ? (object)new { maxOutputTokens = maxTokens } : schema is null ? null : new { responseMimeType = "application/json", responseJsonSchema = schema },
            }),
            _ => (new Uri("https://api.anthropic.com/v1/messages"), (object)new
            {
                model, stream, system = settings.Prompt, max_tokens = stream ? maxTokens : Math.Max(128, maxTokens), messages = messages[1..],
                output_config = schema is null ? null : new { format = new { type = "json_schema", schema } },
            }),
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body, options: RequestJson) };
        if (settings.Provider == "openai")
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        if (settings.Provider == "gemini")
            request.Headers.Add("x-goog-api-key", settings.ApiKey!);
        if (settings.Provider == "anthropic")
        {
            request.Headers.Add("x-api-key", settings.ApiKey!);
            request.Headers.Add("anthropic-version", "2023-06-01");
        }

        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
                throw new WorkflowException(503,
                    $"Model trả HTTP {(int)response.StatusCode}. Kiểm tra dịch vụ, tên model hoặc API key trong Cấu hình.");
            if (chat is not null && response.Content.Headers.ContentType?.MediaType == "text/event-stream")
                return await chat.ReadAsync(response.Content, settings.Provider, timing, timeout, seconds);
            using var json = await response.Content.ReadFromJsonAsync<JsonDocument>(timeout.Token);
            if (json is null)
                throw new JsonException();
            var root = json.RootElement;
            timing.ReadMetrics(root);
            var reason = StopReason(root, settings.Provider);
            timing.FinishReason = KnownReason(reason);
            if (chat is not null)
                return await chat.ReadSingleAsync(root, settings.Provider, reason, timing);
            if (IsLimit(reason))
            {
                timing.Status = "length";
                throw new WorkflowException(503, $"Model hết token ở bước {stage}. Hãy rút gọn yêu cầu rồi thử lại.");
            }
            var text = settings.Provider switch
            {
                "gemini" => ReadGemini(root),
                "anthropic" => ReadAnthropic(root),
                _ => ReadChat(root),
            };
            if (string.IsNullOrWhiteSpace(text)) throw new JsonException();
            timing.Status = "ok";
            return text.Trim();
        }
        catch (HttpRequestException)
        {
            if (settings.Provider == "local")
            {
                var hint = url.Port == 8091 && settings.Model == "lnt-qwen"
                    ? "Chạy run-model.cmd ở thư mục dự án, đợi Qwen tải xong rồi thử lại."
                    : "Kiểm tra địa chỉ và khởi động dịch vụ model rồi thử lại.";
                throw new WorkflowException(503, $"Không kết nối được model tại {url.Authority}. {hint}");
            }
            throw new WorkflowException(503, "Không kết nối được model. Hãy kiểm tra dịch vụ trong Cấu hình.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            timing.Status = "timeout";
            throw new WorkflowException(503, $"Model quá thời gian chờ ở bước {stage} sau {seconds} giây.");
        }
        catch (OperationCanceledException) { timing.Status = "cancelled"; throw; }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException)
        {
            throw new WorkflowException(503, "Model trả kết quả không hợp lệ. Hãy kiểm tra cấu hình model.");
        }
    }

    private static readonly JsonSerializerOptions RequestJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    private static string ReadChat(JsonElement root)
    {
        var choice = root.GetProperty("choices")[0];
        return choice.GetProperty("finish_reason").GetString() == "stop"
            ? choice.GetProperty("message").GetProperty("content").GetString() ?? throw new JsonException()
            : throw new JsonException();
    }

    private static string ReadGemini(JsonElement root)
    {
        var choice = root.GetProperty("candidates")[0];
        return choice.GetProperty("finishReason").GetString() == "STOP"
            ? string.Concat(choice.GetProperty("content").GetProperty("parts").EnumerateArray()
                .Where(part => !part.TryGetProperty("thought", out var thought) || !thought.GetBoolean())
                .Select(part => part.TryGetProperty("text", out var text) ? text.GetString() : null))
            : throw new JsonException();
    }

    private static string ReadAnthropic(JsonElement root) =>
        root.GetProperty("stop_reason").GetString() == "end_turn"
            ? string.Concat(root.GetProperty("content").EnumerateArray()
                .Where(part => part.GetProperty("type").GetString() == "text")
                .Select(part => part.GetProperty("text").GetString()))
            : throw new JsonException();
}
