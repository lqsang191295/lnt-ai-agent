using System.ComponentModel;
using System.Text.Json;
using System.Text.RegularExpressions;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

sealed class InventoryMcp(string token)
{
    public Task<ReadTable[]> SchemaAsync(string source, CancellationToken ct) =>
        CallAsync<ReadTable[]>("describe_test_tables", new() { ["source"] = source }, ct);

    public Task<List<VersionedLine>> PreviewAsync(string source, DeleteSelection selection, CancellationToken ct) =>
        CallAsync<List<VersionedLine>>("preview_inventory_receipt", new() { ["source"] = source, ["selection"] = selection }, ct);

    public Task<string> CheckAsync(string source, CancellationToken ct) =>
        CallAsync<string>("check_inventory_database", new() { ["source"] = source }, ct);

    public Task<ReadResult> QueryAsync(string source, ReadPlan plan, int page, CancellationToken ct) =>
        CallAsync<ReadResult>(plan.Action == "count" ? "count_rows" : "read_test_table",
            new() { ["source"] = source, ["plan"] = plan, ["page"] = page }, ct);

    public Task<int> ConfirmAsync(string source, Guid id, DeletePreview? preview, CancellationToken ct) =>
        CallAsync<int>("confirm_inventory_delete", new() { ["source"] = source, ["id"] = id, ["preview"] = preview }, ct);

    public Task<HistoryPage> HistoryAsync(string source, int page, CancellationToken ct) =>
        CallAsync<HistoryPage>("inventory_delete_history", new() { ["source"] = source, ["page"] = page }, ct);

    public Task<int> RestoreAsync(string source, Guid id, int? lineId, CancellationToken ct) =>
        CallAsync<int>("restore_inventory_delete", new() { ["source"] = source, ["id"] = id, ["lineId"] = lineId }, ct);

    private async Task<T> CallAsync<T>(string name, Dictionary<string, object?> arguments, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var transport = new HttpClientTransport(new HttpClientTransportOptions
            {
                Endpoint = new Uri("http://127.0.0.1:5084/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string> { ["X-Lnt-Mcp"] = token },
            });
            await using var client = await AgentTiming.Measure("mcp.connect", async () =>
                await McpClient.CreateAsync(transport, cancellationToken: timeout.Token));
            var result = await AgentTiming.Measure("mcp." + name, async () =>
                await client.CallToolAsync(name, arguments, cancellationToken: timeout.Token));
            if (result.IsError == true || result.Content.SingleOrDefault() is not TextContentBlock block)
                throw new WorkflowException(503, "Công cụ MCP không đọc được dữ liệu SQL Server test.");
            var reply = JsonSerializer.Deserialize<ToolReply<T>>(block.Text) ?? throw new JsonException();
            if (reply.Status != 200)
                throw new WorkflowException(reply.Status, reply.Error ?? "Thao tác SQL chưa hoàn tất.");
            return reply.Result ?? throw new JsonException();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new WorkflowException(503, "Kiểm tra kết nối MCP với SQL Server test bị quá thời gian.");
        }
        catch (Exception exception) when (exception is McpException or HttpRequestException or JsonException)
        {
            throw new WorkflowException(503, "Không kết nối được MCP với SQL Server test.");
        }
    }
}

sealed class InventoryMcpTools
{
    [McpServerTool(Name = "describe_test_tables", ReadOnly = true), Description("List approved SQL test tables and columns.")]
    public static Task<string> Schema(string source, InventorySources sources, CancellationToken ct) =>
        Reply(() => sources.Open(source).ReadSchemaAsync(ct));

    [McpServerTool(Name = "read_test_table", ReadOnly = true), Description("Read one approved test table using typed filters and pagination.")]
    public static Task<string> Query(string source, ReadPlan plan, int page, InventorySources sources, CancellationToken ct) =>
        Reply(() => sources.Open(source).QueryAsync(plan with { Action = "read" }, Math.Max(page, 1), ct));

    [McpServerTool(Name = "count_rows", ReadOnly = true), Description("Count all matching rows in an approved SQL test table.")]
    public static Task<string> Count(string source, ReadPlan plan, int page, InventorySources sources, CancellationToken ct) =>
        Reply(() => sources.Open(source).QueryAsync(plan with { Action = "count" }, 1, ct));

    [McpServerTool(Name = "check_inventory_database", ReadOnly = true), Description("Check the test inventory database.")]
    public static Task<string> Check(string source, InventorySources sources, CancellationToken ct) => Reply(async () =>
    {
        await sources.Open(source).CheckAsync(ct);
        return "connected";
    });

    [McpServerTool(Name = "preview_inventory_receipt", ReadOnly = true), Description("Read test receipts with an approved code or insurance receipt filter.")]
    public static Task<string> Preview(string source, DeleteSelection selection, InventorySources sources, CancellationToken ct) => Reply(async () =>
    {
        if (selection.Insurance is { } filter)
        {
            if (selection.Code is not null || (filter.Gender is null && filter.Since is null && filter.Before is null) ||
                filter.Gender is not (null or "Nữ" or "Nam" or "Khác") || filter.Since >= filter.Before)
                throw new McpException("Invalid insurance receipt filter.");
        }
        else if (selection.Code is null || !Regex.IsMatch(selection.Code, @"\APN[0-9]{3,8}\z"))
            throw new McpException("Invalid receipt code.");
        return await sources.Open(source).FindLinesAsync(selection, ct);
    });

    [McpServerTool(Name = "confirm_inventory_delete"), Description("Runtime-only. Commit a user-approved delete preview.")]
    public static Task<string> Confirm(string source, Guid id, DeletePreview? preview, InventorySources sources, CancellationToken ct) =>
        Reply(() => sources.Open(source).DeleteAsync(id, preview, ct));

    [McpServerTool(Name = "inventory_delete_history", ReadOnly = true), Description("List audited deletes.")]
    public static Task<string> History(string source, int page, InventorySources sources, CancellationToken ct) =>
        Reply(() => sources.Open(source).HistoryAsync(Math.Clamp(page, 1, 1_000_000), ct));

    [McpServerTool(Name = "restore_inventory_delete"), Description("Runtime-only. Restore audited rows after an explicit UI action.")]
    public static Task<string> Restore(string source, Guid id, int? lineId, InventorySources sources, CancellationToken ct) =>
        Reply(() => sources.Open(source).RestoreAsync(id, lineId, ct));

    private static async Task<string> Reply<T>(Func<Task<T>> execute)
    {
        try { return JsonSerializer.Serialize(new ToolReply<T>(await execute(), null, 200)); }
        catch (WorkflowException exception)
        {
            return JsonSerializer.Serialize(new ToolReply<T>(default, exception.Message, exception.Status));
        }
        catch (Microsoft.Data.SqlClient.SqlException exception) when (exception.Number is 1205 or 2601 or 2627)
        {
            return JsonSerializer.Serialize(new ToolReply<T>(default, "Dữ liệu vừa thay đổi hoặc trùng khóa. Hãy thử lại.", 409));
        }
    }
}

sealed record ToolReply<T>(T? Result, string? Error, int Status);
