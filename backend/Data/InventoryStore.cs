using System.Data;
using Microsoft.Data.SqlClient;

sealed partial class InventoryStore(string connectionString, string actor, string[] readableTables)
{
    private const int PageSize = 10;

    public async Task CheckAsync(CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentCheckInventory");
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<List<VersionedLine>> FindLinesAsync(DeleteSelection selection, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentInventoryPreview");
        command.Parameters.Add("@code", SqlDbType.VarChar, 10).Value = (object?)selection.Code ?? DBNull.Value;
        AddInsuranceParameters(command, selection.Insurance);

        var rows = new List<VersionedLine>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var line = selection.Insurance is null
                ? new InventoryLine(reader.GetInt32(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3))
                : new InventoryLine(reader.GetInt32(0), null, null, null, reader.GetString(1),
                    reader.GetString(2), reader.GetDateTime(3));
            rows.Add(new VersionedLine(line, reader.GetFieldValue<byte[]>(4)));
        }
        return rows;
    }

    public async Task<int> DeleteAsync(Guid batchId, DeletePreview? preview, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentInventoryDelete");
        command.Parameters.Add("@batchId", SqlDbType.UniqueIdentifier).Value = batchId;
        command.Parameters.Add("@code", SqlDbType.VarChar, 10).Value = preview?.Selection.Code ?? "";
        command.Parameters.Add("@request", SqlDbType.NVarChar, 1000).Value = (object?)preview?.Request ?? DBNull.Value;
        command.Parameters.Add("@actor", SqlDbType.NVarChar, 100).Value = actor;
        command.Parameters.Add("@table", SqlDbType.VarChar, 32).Value = (object?)preview?.Selection.Table ?? DBNull.Value;
        command.Parameters.Add("@filter", SqlDbType.NVarChar, 300).Value = (object?)preview?.Selection.Description ?? DBNull.Value;
        AddInsuranceParameters(command, preview?.Selection.Insurance);

        using var expected = new DataTable();
        expected.Columns.Add("Id", typeof(int));
        expected.Columns.Add("Version", typeof(byte[]));
        if (preview is not null)
            foreach (var row in preview.Rows)
                expected.Rows.Add(row.Line.Id, row.Version);
        command.Parameters.AddTable("@expected", "dbo.AgentPreviewRows", expected);

        return (int)(await command.ExecuteScalarAsync(ct))! switch
        {
            -1 => throw new WorkflowException(409, "Phiên xem trước đã hết hạn. Hãy xem trước lại."),
            -2 => throw new WorkflowException(409, "Các dòng đã thay đổi từ lúc xem trước. Hãy xem trước lại."),
            -3 => throw new WorkflowException(409, "Số dòng xóa không khớp. Hãy xem trước lại."),
            var deleted => deleted,
        };
    }

    public async Task<HistoryPage> HistoryAsync(int page, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentInventoryHistory");
        command.Parameters.Add("@skip", SqlDbType.Int).Value = (page - 1) * PageSize;
        command.Parameters.Add("@take", SqlDbType.Int).Value = PageSize + 1;
        var batches = new List<DeleteBatch>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var batchId = reader.GetGuid(0);
            if (batches.Count == 0 || batches[^1].Id != batchId)
                batches.Add(new DeleteBatch(batchId, reader.GetString(1), reader.GetString(2),
                    Utc(reader.GetDateTime(3)), reader.GetString(4), [], reader.GetString(11),
                    reader.IsDBNull(12) ? null : reader.GetString(12)));

            batches[^1].Rows.Add(new DeletedLine(reader.GetInt32(5), reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetInt32(7), reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.IsDBNull(9) ? null : Utc(reader.GetDateTime(9)), reader.IsDBNull(10) ? null : reader.GetString(10),
                reader.IsDBNull(13) ? null : reader.GetString(13), reader.IsDBNull(14) ? null : reader.GetString(14),
                reader.IsDBNull(15) ? null : reader.GetDateTime(15)));
        }
        return new HistoryPage(page, batches.Count > PageSize, batches.Take(PageSize));
    }

    public async Task<int> RestoreAsync(Guid batchId, int? lineId, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentInventoryRestore");
        command.Parameters.Add("@batchId", SqlDbType.UniqueIdentifier).Value = batchId;
        command.Parameters.Add("@lineId", SqlDbType.Int).Value = (object?)lineId ?? DBNull.Value;
        command.Parameters.Add("@actor", SqlDbType.NVarChar, 100).Value = actor;
        var result = (int)(await command.ExecuteScalarAsync(ct))!;
        if (result == -1)
            throw new WorkflowException(404, "Không tìm thấy lượt xóa hoặc dòng cần khôi phục.");
        if (result == -2)
            throw new WorkflowException(409, "Mã dòng hoặc số phiếu đã tồn tại. Hãy kiểm tra dữ liệu trước khi khôi phục.");
        return result;
    }

    private static void AddInsuranceParameters(SqlCommand command, InsuranceReceiptFilter? filter)
    {
        command.Parameters.Add("@gender", SqlDbType.NVarChar, 10).Value = (object?)filter?.Gender ?? DBNull.Value;
        command.Parameters.Add("@since", SqlDbType.DateTime2).Value =
            (object?)filter?.Since?.ToDateTime(TimeOnly.MinValue) ?? DBNull.Value;
        command.Parameters.Add("@before", SqlDbType.DateTime2).Value =
            (object?)filter?.Before?.ToDateTime(TimeOnly.MinValue) ?? DBNull.Value;
    }

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
