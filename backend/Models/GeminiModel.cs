using System.Text.Json;

sealed class GeminiModel(HttpClient http) : ModelProvider(http)
{
    public override string Name => "gemini";
    protected override string Stop => "STOP";
    protected override string Limit => "MAX_TOKENS";

    protected override HttpRequestMessage CreateRequest(ModelRequest request)
    {
        var model = Uri.EscapeDataString(request.Settings.Model);
        var method = request.Stream ? "streamGenerateContent?alt=sse" : "generateContent";
        var url = new Uri($"https://generativelanguage.googleapis.com/v1beta/models/{model}:{method}");
        object? config = request.Stream
            ? new { maxOutputTokens = request.MaxTokens }
            : request.Schema is null ? null : new { responseMimeType = "application/json", responseJsonSchema = request.Schema };
        var message = Post(url, new
        {
            systemInstruction = new { parts = new[] { new { text = request.Settings.Prompt } } },
            contents = request.Messages().Skip(1).Select(m => new
            {
                role = m.Role == "assistant" ? "model" : "user",
                parts = new[] { new { text = m.Content } },
            }),
            generationConfig = config,
        });
        message.Headers.Add("x-goog-api-key", request.Settings.ApiKey!);
        return message;
    }

    protected override Part Parse(JsonElement root, bool streaming)
    {
        var candidate = First(root, "candidates");
        if (candidate.ValueKind != JsonValueKind.Object) return default;
        var text = candidate.TryGetProperty("content", out var message) && message.TryGetProperty("parts", out var parts)
            ? string.Concat(parts.EnumerateArray()
                .Where(part => !part.TryGetProperty("thought", out var thought) || !thought.GetBoolean())
                .Select(part => Field(part, "text")))
            : null;
        return new Part(text, Field(candidate, "finishReason"));
    }
}
