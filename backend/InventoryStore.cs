using System.Data;
using Microsoft.Data.SqlClient;

sealed class InventoryStore(string connectionString, string actor)
{
    private const int PageSize = 10;

    public async Task<List<VersionedLine>> FindLinesAsync(string code, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        var rows = await ReadLinesAsync(connection, null, code, ct);
        if (rows.Count > 100)
            throw new WorkflowException(409, "Phiếu có hơn 100 dòng. MVP hỗ trợ tối đa 100 dòng mỗi lượt.");
        return rows;
    }

    public async Task<int> DeleteAsync(Guid batchId, DeletePreview? preview, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await using var checkBatch = new SqlCommand("""
            SELECT (SELECT COUNT(*) FROM dbo.DeletedLine WHERE BatchId = b.Id)
            FROM dbo.DeleteBatch b WITH (UPDLOCK, HOLDLOCK)
            WHERE b.Id = @batchId;
            """, connection, transaction);
        checkBatch.Parameters.Add("@batchId", SqlDbType.UniqueIdentifier).Value = batchId;
        if (await checkBatch.ExecuteScalarAsync(ct) is int savedCount)
        {
            await transaction.CommitAsync(ct);
            return savedCount;
        }

        if (preview is null)
            throw new WorkflowException(409, "Phiên xem trước đã hết hạn. Hãy xem trước lại.");

        var current = await ReadLinesAsync(connection, transaction, preview.Code, ct);
        if (current.Count != preview.Rows.Count || current.Where((row, index) =>
                row.Line.Id != preview.Rows[index].Line.Id ||
                !row.Version.AsSpan().SequenceEqual(preview.Rows[index].Version)).Any())
            throw new WorkflowException(409, "Các dòng đã thay đổi từ lúc xem trước. Hãy xem trước lại.");

        await using var delete = new SqlCommand("""
            INSERT dbo.DeleteBatch (Id, Code, RequestText, DeletedAt, DeletedBy)
            VALUES (@batchId, @code, @request, SYSUTCDATETIME(), @actor);

            INSERT dbo.DeletedLine (BatchId, LineId, ItemName, Quantity, Unit)
            SELECT @batchId, Id, ItemName, Quantity, Unit
            FROM dbo.InventoryLine WHERE Code = @code;

            DELETE FROM dbo.InventoryLine WHERE Code = @code;
            SELECT @@ROWCOUNT;
            """, connection, transaction);
        delete.Parameters.Add("@batchId", SqlDbType.UniqueIdentifier).Value = batchId;
        delete.Parameters.Add("@code", SqlDbType.VarChar, 10).Value = preview.Code;
        delete.Parameters.Add("@request", SqlDbType.NVarChar, 200).Value = preview.Request;
        delete.Parameters.Add("@actor", SqlDbType.NVarChar, 100).Value = actor;
        if (await delete.ExecuteScalarAsync(ct) is not int deleted || deleted != current.Count)
            throw new WorkflowException(409, "Số dòng xóa không khớp. Hãy xem trước lại.");

        await transaction.CommitAsync(ct);
        return deleted;
    }

    public async Task<HistoryPage> HistoryAsync(int page, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand("""
            WITH Batches AS (
                SELECT Id, Code, RequestText, DeletedAt, DeletedBy
                FROM dbo.DeleteBatch
                ORDER BY DeletedAt DESC, Id DESC
                OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY
            )
            SELECT b.Id, b.Code, b.RequestText, b.DeletedAt, b.DeletedBy,
                   l.LineId, l.ItemName, l.Quantity, l.Unit, l.RestoredAt, l.RestoredBy
            FROM Batches b INNER JOIN dbo.DeletedLine l ON l.BatchId = b.Id
            ORDER BY b.DeletedAt DESC, b.Id DESC, l.LineId;
            """, connection);
        command.Parameters.Add("@skip", SqlDbType.Int).Value = (page - 1) * PageSize;
        command.Parameters.Add("@take", SqlDbType.Int).Value = PageSize + 1;
        var batches = new List<DeleteBatch>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var batchId = reader.GetGuid(0);
            if (batches.Count == 0 || batches[^1].Id != batchId)
                batches.Add(new DeleteBatch(batchId, reader.GetString(1), reader.GetString(2),
                    Utc(reader.GetDateTime(3)), reader.GetString(4), []));

            batches[^1].Rows.Add(new DeletedLine(reader.GetInt32(5), reader.GetString(6), reader.GetInt32(7),
                reader.GetString(8), reader.IsDBNull(9) ? null : Utc(reader.GetDateTime(9)),
                reader.IsDBNull(10) ? null : reader.GetString(10)));
        }
        return new HistoryPage(page, batches.Count > PageSize, batches.Take(PageSize));
    }

    public async Task<int> RestoreAsync(Guid batchId, int? lineId, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await using var command = new SqlCommand("""
            DECLARE @code varchar(10);
            SELECT @code = Code FROM dbo.DeleteBatch WITH (UPDLOCK, HOLDLOCK) WHERE Id = @batchId;
            IF @code IS NULL OR (@lineId IS NOT NULL AND NOT EXISTS (
                SELECT 1 FROM dbo.DeletedLine WHERE BatchId = @batchId AND LineId = @lineId
            ))
            BEGIN
                SELECT -1;
                RETURN;
            END;

            IF EXISTS (
                SELECT 1
                FROM dbo.DeletedLine d
                JOIN dbo.InventoryLine l WITH (UPDLOCK, HOLDLOCK) ON l.Id = d.LineId
                WHERE d.BatchId = @batchId AND d.RestoredAt IS NULL
                  AND (@lineId IS NULL OR d.LineId = @lineId)
            )
            BEGIN
                SELECT -2;
                RETURN;
            END;

            INSERT dbo.InventoryLine (Id, Code, ItemName, Quantity, Unit)
            SELECT LineId, @code, ItemName, Quantity, Unit FROM dbo.DeletedLine
            WHERE BatchId = @batchId AND RestoredAt IS NULL AND (@lineId IS NULL OR LineId = @lineId);

            UPDATE dbo.DeletedLine SET RestoredAt = SYSUTCDATETIME(), RestoredBy = @actor
            WHERE BatchId = @batchId AND RestoredAt IS NULL AND (@lineId IS NULL OR LineId = @lineId);
            SELECT @@ROWCOUNT;
            """, connection, transaction);
        command.Parameters.Add("@batchId", SqlDbType.UniqueIdentifier).Value = batchId;
        command.Parameters.Add("@lineId", SqlDbType.Int).Value = (object?)lineId ?? DBNull.Value;
        command.Parameters.Add("@actor", SqlDbType.NVarChar, 100).Value = actor;
        var result = (int)(await command.ExecuteScalarAsync(ct))!;
        if (result == -1)
            throw new WorkflowException(404, "Không tìm thấy lượt xóa hoặc dòng cần khôi phục.");
        if (result == -2)
            throw new WorkflowException(409, "Mã dòng đã tồn tại trong kho. Hãy kiểm tra dữ liệu trước khi khôi phục.");
        await transaction.CommitAsync(ct);
        return result;
    }

    private static async Task<List<VersionedLine>> ReadLinesAsync(
        SqlConnection connection, SqlTransaction? transaction, string code, CancellationToken ct)
    {
        const string select = "SELECT TOP (101) Id, ItemName, Quantity, Unit, Version FROM dbo.InventoryLine";
        var sql = transaction is null
            ? select + " WHERE Code = @code ORDER BY Id;"
            : select + " WITH (UPDLOCK, HOLDLOCK) WHERE Code = @code ORDER BY Id;";
        await using var query = new SqlCommand(sql, connection, transaction);
        query.Parameters.Add("@code", SqlDbType.VarChar, 10).Value = code;
        await using var reader = await query.ExecuteReaderAsync(ct);
        var rows = new List<VersionedLine>();
        while (await reader.ReadAsync(ct))
            rows.Add(new VersionedLine(new InventoryLine(reader.GetInt32(0), reader.GetString(1),
                reader.GetInt32(2), reader.GetString(3)), reader.GetFieldValue<byte[]>(4)));
        return rows;
    }

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
