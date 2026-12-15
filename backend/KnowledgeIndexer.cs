using Microsoft.Data.SqlClient;

sealed class KnowledgeIndexer(KnowledgeStore store, KnowledgeEmbeddings embeddings, AgentActivity activity,
    ILogger<KnowledgeIndexer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var job = await store.ClaimAsync(stoppingToken);
                if (job is not null) await IndexAsync(job, stoppingToken);
                else await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
            catch (SqlException exception)
            {
                logger.LogWarning(exception, "Knowledge indexing database unavailable ({Number}); retrying.", exception.Number);
                await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    private async Task IndexAsync(IndexJob job, CancellationToken ct)
    {
        activity.Add("Đang lập chỉ mục tài liệu quy trình.");
        try
        {
            var cached = await store.FindCachedAsync(job.Hash, embeddings.IndexKey, ct);
            if (cached.Count > 0)
            {
                await store.PublishAsync(job, embeddings.IndexKey, cached, ct);
                activity.Add("Đã dùng lại vector tài liệu có sẵn.", "done");
                return;
            }
            var sections = KnowledgeExtraction.Read(job);
            var chunks = new List<KnowledgeChunk>();
            foreach (var batch in sections.Chunk(4))
            {
                await store.RenewAsync(job, ct);
                var vectors = await embeddings.EmbedAsync(batch.Select(section => section.Text).ToArray(), ct);
                for (var i = 0; i < batch.Length; i++)
                    chunks.Add(new KnowledgeChunk(batch[i].Location, batch[i].Text, KnowledgeEmbeddings.Pack(vectors[i])));
            }
            await store.PublishAsync(job, embeddings.IndexKey, chunks, ct);
            activity.Add($"Đã lập chỉ mục {chunks.Count} đoạn văn.", "done");
        }
        catch (WorkflowException exception)
        {
            try { await store.FailAsync(job, exception.Message, ct); }
            catch (WorkflowException) { return; } // Another worker has already acquired the lease.
            activity.Add("Lập chỉ mục tài liệu chưa hoàn tất.", "error");
        }
    }
}
