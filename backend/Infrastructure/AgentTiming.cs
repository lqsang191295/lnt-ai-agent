using System.Diagnostics;
using System.Text.Json;

// Only record fixed stage names and numeric metrics. Never serialize request or response bodies.
sealed class AgentTiming(string stage) : IDisposable
{
    private static readonly object Gate = new();
    private static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LntAgentMvp", "logs");
    private readonly long start = Stopwatch.GetTimestamp();
    private readonly string? traceId = Activity.Current?.TraceId.ToString();
    public string Status { get; set; } = "error";
    public string? FinishReason { get; set; }
    public double? FirstTokenMs { get; private set; }
    public void FirstToken() => FirstTokenMs ??= Math.Round(Stopwatch.GetElapsedTime(start).TotalMilliseconds, 1);
    private double? promptMs, generationMs, tokensPerSecond, outputTokens;

    public void ReadMetrics(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("timings", out var timings)
            || timings.ValueKind != JsonValueKind.Object) return;
        double? Number(string key) => timings.TryGetProperty(key, out var item)
            && item.ValueKind == JsonValueKind.Number && item.TryGetDouble(out var n) && double.IsFinite(n) ? n : null;
        promptMs = Number("prompt_ms");
        generationMs = Number("predicted_ms");
        tokensPerSecond = Number("predicted_per_second");
        outputTokens = Number("predicted_n");
    }

    public static async Task<T> Measure<T>(string stage, Func<Task<T>> work)
    {
        using var timer = new AgentTiming(stage);
        try
        {
            var result = await work();
            timer.Status = "ok";
            return result;
        }
        catch (OperationCanceledException) { timer.Status = "cancelled"; throw; }
    }

    public void Dispose()
    {
        var elapsedMs = Math.Round(Stopwatch.GetElapsedTime(start).TotalMilliseconds, 1);
        double? otherMs = promptMs is double p && generationMs is double g
            ? Math.Round(Math.Max(0, elapsedMs - p - g), 1) : null;
        var utc = DateTime.UtcNow;
        var line = JsonSerializer.Serialize(new { utc, traceId, stage, elapsedMs, status = Status,
            promptMs, generationMs, otherMs, outputTokens, tokensPerSecond,
            finishReason = FinishReason, firstTokenMs = FirstTokenMs });
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(DirectoryPath);
                File.AppendAllText(Path.Combine(DirectoryPath, $"timing-{utc:yyyy-MM-dd}.jsonl"), line + Environment.NewLine);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(line);
        }
    }
}
