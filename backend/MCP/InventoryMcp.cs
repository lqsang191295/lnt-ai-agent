using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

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
