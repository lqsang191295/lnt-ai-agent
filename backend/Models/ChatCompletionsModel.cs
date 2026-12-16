using System.Text.Json;

// Local OpenAI-compatible servers and OpenAI use the same response format.
abstract class ChatCompletionsModel(HttpClient http) : ModelProvider(http)
{
    protected override string Stop => "stop";
    protected override string Limit => "length";

    protected override Part Parse(JsonElement root, bool streaming)
    {
        var choice = First(root, "choices");
        if (choice.ValueKind != JsonValueKind.Object) return default;
        var text = choice.TryGetProperty(streaming ? "delta" : "message", out var message)
            ? Field(message, "content") : null;
        return new Part(text, Field(choice, "finish_reason"));
    }
}
