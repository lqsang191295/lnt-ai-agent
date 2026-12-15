using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

sealed class KnowledgeEmbeddings(HttpClient http, IConfiguration config, IMemoryCache cache)
{
    public string Model { get; } = config["Knowledge:EmbeddingModel"] ?? "bge-m3";
    private readonly string protocol = config["Knowledge:EmbeddingProtocol"] ?? "openai";
    private readonly string localUrl = AgentSettings.LocalEndpoint(config["Knowledge:EmbeddingUrl"] ?? "http://127.0.0.1:8092/");

    public string IndexKey => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"chunk-v1|{protocol}|{localUrl}|{Model}")));

    public async Task<float[]> QueryVectorAsync(string question, CancellationToken ct)
    {
        var key = $"rag:{IndexKey}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(question)))}";
        if (cache.TryGetValue<float[]>(key, out var cached) && cached is not null)
            return cached;
        var vector = (await EmbedAsync([question], ct))[0];
        cache.Set(key, vector, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10) });
        return vector;
    }

    public async Task<float[][]> EmbedAsync(string[] input, CancellationToken ct)
    {
        if (protocol is not ("ollama" or "openai"))
            throw new WorkflowException(503, "Cấu hình embedding cần dùng ollama hoặc openai.");
        var ollama = protocol == "ollama";
        object body = ollama ? new { model = Model, input, truncate = false } : new { model = Model, input };
        try
        {
            using var response = await http.PostAsJsonAsync(new Uri(new Uri(localUrl), ollama ? "api/embed" : "v1/embeddings"), body, ct);
            response.EnsureSuccessStatusCode();
            using var result = await response.Content.ReadFromJsonAsync<JsonDocument>(ct) ?? throw new JsonException();
            var root = result.RootElement;
            var vectors = ollama
                ? root.GetProperty("embeddings").EnumerateArray().Select(ParseVector).ToArray()
                : root.GetProperty("data").EnumerateArray().OrderBy(item => item.GetProperty("index").GetInt32())
                    .Select(item => ParseVector(item.GetProperty("embedding"))).ToArray();
            if (vectors.Length != input.Length || vectors.Any(vector => vector.Length != vectors[0].Length))
                throw new JsonException();
            return vectors;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new WorkflowException(503, "Model tạo vector phản hồi quá lâu. Hãy kiểm tra dịch vụ embedding.");
        }
        catch (HttpRequestException)
        {
            throw new WorkflowException(503, $"Không gọi được model embedding {Model}. Hãy kiểm tra tên model và dịch vụ cục bộ.");
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new WorkflowException(503, "Dịch vụ embedding trả vector không hợp lệ.");
        }
    }

    private static float[] ParseVector(JsonElement value)
    {
        var vector = value.EnumerateArray().Select(item => item.GetSingle()).ToArray();
        var norm = Math.Sqrt(vector.Sum(item => (double)item * item));
        if (vector.Length is < 16 or > 8192 || !double.IsFinite(norm) || norm <= 0)
            throw new JsonException();
        for (var i = 0; i < vector.Length; i++) vector[i] = (float)(vector[i] / norm);
        return vector;
    }

    public static byte[] Pack(float[] vector) => MemoryMarshal.AsBytes(vector.AsSpan()).ToArray();

    public static double Similarity(float[] query, byte[] bytes)
    {
        if (bytes.Length != query.Length * sizeof(float)) return double.NegativeInfinity;
        var vector = MemoryMarshal.Cast<byte, float>(bytes);
        double result = 0;
        for (var i = 0; i < query.Length; i++) result += query[i] * vector[i];
        return result;
    }
}
