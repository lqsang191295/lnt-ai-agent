using System.Data;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;

sealed record KnowledgeFile(Guid Id, Guid VersionId, string FileName, int Revision, int? ActiveRevision,
    string Status, string? Error, int Chunks, DateTime UpdatedAt);
sealed record IndexJob(Guid VersionId, Guid Token, string FileName, byte[] Hash, byte[] Content);
sealed record KnowledgeChunk(string Location, string Text, byte[] Vector);
sealed record IndexedPassage(Guid VersionId, string FileName, string Location, string Text, byte[] Vector);

sealed class KnowledgeStore(AgentSqlConnections connections)
{
    private readonly string connectionString = connections.Get("Knowledge");

    public async Task<KnowledgeFile[]> ListAsync(CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentKnowledgeList");
        await using var reader = await command.ExecuteReaderAsync(ct);
        var files = new List<KnowledgeFile>();
        while (await reader.ReadAsync(ct))
            files.Add(new KnowledgeFile(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2), reader.GetInt32(3),
                reader.IsDBNull(4) ? null : reader.GetInt32(4), reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6), reader.GetInt32(7),
                DateTime.SpecifyKind(reader.GetDateTime(8), DateTimeKind.Utc)));
        return files.ToArray();
    }

    public async Task<Guid> UploadAsync(Guid? documentId, string fileName, byte[] content, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentKnowledgeUpload");
        command.Parameters.Add("@replace", SqlDbType.UniqueIdentifier).Value = (object?)documentId ?? DBNull.Value;
        command.Parameters.Add("@document", SqlDbType.UniqueIdentifier).Value = documentId ?? Guid.NewGuid();
        command.Parameters.Add("@version", SqlDbType.UniqueIdentifier).Value = Guid.NewGuid();
        command.Parameters.Add("@name", SqlDbType.NVarChar, 200).Value = fileName;
        command.Parameters.Add("@hash", SqlDbType.Binary, 32).Value = SHA256.HashData(content);
        command.Parameters.Add("@data", SqlDbType.VarBinary, -1).Value = content;
        var result = await command.ExecuteScalarAsync(ct);
        if (result is not Guid versionId) throw new WorkflowException(404, "Không tìm thấy tài liệu để cập nhật.");
        if (versionId == Guid.Empty) throw new WorkflowException(409, "Hãy đợi phiên bản đang xử lý hoàn tất.");
        return versionId;
    }

    public async Task QueueAsync(Guid id, string indexKey, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentKnowledgeQueue");
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        command.Parameters.Add("@indexKey", SqlDbType.NVarChar, 255).Value = indexKey;
        if (await command.ExecuteScalarAsync(ct) is 0)
            throw new WorkflowException(404, "Không tìm thấy phiên bản tài liệu.");
    }

    public async Task<IndexJob?> ClaimAsync(CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentKnowledgeClaim");
        var token = Guid.NewGuid();
        command.Parameters.Add("@token", SqlDbType.UniqueIdentifier).Value = token;
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new IndexJob(reader.GetGuid(0), token, reader.GetString(1), (byte[])reader[2], (byte[])reader[3]) : null;
    }

    public async Task<List<KnowledgeChunk>> FindCachedAsync(byte[] hash, string indexKey, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentKnowledgeFindCached");
        command.Parameters.Add("@hash", SqlDbType.Binary, 32).Value = hash;
        command.Parameters.Add("@key", SqlDbType.NVarChar, 255).Value = indexKey;
        await using var reader = await command.ExecuteReaderAsync(ct);
        var chunks = new List<KnowledgeChunk>();
        while (await reader.ReadAsync(ct))
            chunks.Add(new KnowledgeChunk(reader.GetString(0), reader.GetString(1), (byte[])reader[2]));
        return chunks;
    }

    public Task RenewAsync(IndexJob job, CancellationToken ct) =>
        UpdateLeaseAsync(job, null, ct);

    public Task FailAsync(IndexJob job, string error, CancellationToken ct) =>
        UpdateLeaseAsync(job, error, ct);

    private async Task UpdateLeaseAsync(IndexJob job, string? error, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentKnowledgeUpdateLease");
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = job.VersionId;
        command.Parameters.Add("@token", SqlDbType.UniqueIdentifier).Value = job.Token;
        command.Parameters.Add("@error", SqlDbType.NVarChar, 400).Value = (object?)error ?? DBNull.Value;
        if (await command.ExecuteScalarAsync(ct) is not 1)
            throw new WorkflowException(409, "Tác vụ lập chỉ mục đã hết hạn.");
    }

    public async Task PublishAsync(IndexJob job, string key, List<KnowledgeChunk> chunks, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        using var data = new DataTable();
        data.Columns.Add("Ordinal", typeof(int));
        data.Columns.Add("Location", typeof(string));
        data.Columns.Add("Body", typeof(string));
        data.Columns.Add("Embedding", typeof(byte[]));
        for (var ordinal = 0; ordinal < chunks.Count; ordinal++)
            data.Rows.Add(ordinal, chunks[ordinal].Location, chunks[ordinal].Text, chunks[ordinal].Vector);

        await using var command = AgentSql.Procedure(connection, "dbo.AgentKnowledgePublish");
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = job.VersionId;
        command.Parameters.Add("@token", SqlDbType.UniqueIdentifier).Value = job.Token;
        command.Parameters.Add("@key", SqlDbType.NVarChar, 255).Value = key;
        command.Parameters.AddTable("@chunks", "dbo.AgentKnowledgeChunkList", data);
        if (await command.ExecuteScalarAsync(ct) is not 1)
            throw new WorkflowException(409, "Tác vụ lập chỉ mục đã hết hạn.");
    }

    public async Task<bool> HasIndexAsync(string key, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentKnowledgeHasIndex");
        command.Parameters.Add("@key", SqlDbType.NVarChar, 255).Value = key;
        return await command.ExecuteScalarAsync(ct) is 1;
    }

    public async IAsyncEnumerable<IndexedPassage> ReadPassagesAsync(string key, Guid[]? documentIds,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentKnowledgeReadPassages");
        if (documentIds is not null)
            command.Parameters.Add("@documentIds", SqlDbType.NVarChar, -1).Value = System.Text.Json.JsonSerializer.Serialize(documentIds);
        command.Parameters.Add("@key", SqlDbType.NVarChar, 255).Value = key;
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            yield return new IndexedPassage(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), (byte[])reader[4]);
    }

    public async Task<(string Name, byte[] Content)?> DownloadAsync(Guid version, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentKnowledgeDownload");
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = version;
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? (reader.GetString(0), (byte[])reader[1]) : null;
    }

    public async Task RemoveAsync(Guid id, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentKnowledgeRemove");
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        switch (await command.ExecuteScalarAsync(ct))
        {
            case -1: throw new WorkflowException(404, "Không tìm thấy tài liệu.");
            case -2: throw new WorkflowException(409, "Hãy đợi tác vụ lập chỉ mục hoàn tất trước khi gỡ tài liệu.");
        }
    }
}
