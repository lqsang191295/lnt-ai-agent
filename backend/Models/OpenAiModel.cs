using System.Net.Http.Headers;

sealed class OpenAiModel(HttpClient http) : ChatCompletionsModel(http)
{
    public override string Name => "openai";

    protected override HttpRequestMessage CreateRequest(ModelRequest request)
    {
        var message = Post(new Uri("https://api.openai.com/v1/chat/completions"), new
        {
            model = request.Settings.Model,
            messages = request.Messages(),
            stream = request.Stream,
            max_completion_tokens = request.Stream ? request.MaxTokens : Math.Max(256, request.MaxTokens),
            response_format = request.Schema is null ? null : new
            {
                type = "json_schema",
                json_schema = new { name = "agent_result", strict = true, schema = request.Schema }
            },
        });
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", request.Settings.ApiKey);
        return message;
    }
}
