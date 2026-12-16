using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

sealed class KnowledgeRetriever(KnowledgeStore store, KnowledgeEmbeddings embeddings, AgentActivity activity)
{
    private static readonly HashSet<string> StopWords = ["cua", "cac", "theo", "nao", "nhung", "hay", "cho", "toi", "trong", "mot", "duoc", "voi", "nhu", "minh", "giup"];

    public async Task<IndexedPassage[]> SearchAsync(string question, AgentProfile agent, CancellationToken ct)
    {
        if (!agent.Enabled || agent.Rag is not ("all" or "selected")) return [];
        var allowed = agent.Rag == "all" ? null : agent.DocumentIds;
        activity.Add("Đang tra quy trình và quy tắc nghiệp vụ trước khi xử lý.");
        if (!await AgentTiming.Measure("rag.index", () => store.HasIndexAsync(embeddings.IndexKey, ct))) return [];
        var vector = await AgentTiming.Measure("rag.embedding", () => embeddings.QueryVectorAsync(question, ct));
        using var ranking = new AgentTiming("rag.read_and_rank");
        var words = Terms(question).ToHashSet(StringComparer.Ordinal);
        var candidates = new PriorityQueue<IndexedPassage, double>();
        await foreach (var passage in store.ReadPassagesAsync(embeddings.IndexKey, allowed, ct))
        {
            var cosine = KnowledgeEmbeddings.Similarity(vector, passage.Vector);
            if (!double.IsFinite(cosine)) continue;
            var common = Terms(passage.Text).Distinct().Count(words.Contains);
            var score = cosine + 0.18 * common / Math.Max(1, words.Count);
            if (score < 0.32) continue;
            candidates.Enqueue(passage, score);
            if (candidates.Count > 4) candidates.Dequeue();
        }
        var ranked = candidates.UnorderedItems.OrderByDescending(item => item.Priority).Select(item => item.Element).ToArray();
        ranking.Status = "ok";
        return ranked;
    }

    public static KnowledgeCitation Citation(IndexedPassage passage) =>
        new(passage.FileName, passage.Location, passage.Text, $"/api/knowledge/files/{passage.VersionId}");

    private static IEnumerable<string> Terms(string text)
    {
        var normalized = string.Concat(text.ToLowerInvariant().Normalize(NormalizationForm.FormD)
            .Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)).Replace('đ', 'd');
        return Regex.Matches(normalized, @"[\p{L}\p{Nd}]{3,}").Select(match => match.Value).Where(word => !StopWords.Contains(word));
    }
}
