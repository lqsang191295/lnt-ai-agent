using System.Text.Json;

sealed class AnthropicModel(HttpClient http) : ModelProvider(http)
{
    public override string Name => "anthropic";
    protected override string Stop => "end_turn";
    protected override string Limit => "max_tokens";

    protected override HttpRequestMessage CreateRequest(ModelRequest request)
    {
        var message = Post(new Uri("https://api.anthropic.com/v1/messages"), new
        {
            model = request.Settings.Model,
            stream = request.Stream,
            system = request.Settings.Prompt,
            max_tokens = request.Stream ? request.MaxTokens : Math.Max(128, request.MaxTokens),
            messages = request.Messages()[1..],
            output_config = request.Schema is null ? null : new
            {
                format = new { type = "json_schema", schema = request.Schema }
            },
        });
        message.Headers.Add("x-api-key", request.Settings.ApiKey!);
        message.Headers.Add("anthropic-version", "2023-06-01");
        return message;
    }

    protected override Part Parse(JsonElement root, bool streaming)
    {
        if (streaming)
        {
            if (!root.TryGetProperty("delta", out var delta)) return default;
            var text = Field(root, "type") == "content_block_delta" ? Field(delta, "text") : null;
            return new Part(text, Field(delta, "stop_reason"));
        }
        var content = string.Concat(root.GetProperty("content").EnumerateArray()
            .Where(part => Field(part, "type") == "text").Select(part => Field(part, "text")));
        return new Part(content, Field(root, "stop_reason"));
    }
}
