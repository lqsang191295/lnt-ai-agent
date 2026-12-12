using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;

var builder = WebApplication.CreateBuilder(args);
var connection = new SqlConnectionStringBuilder(builder.Configuration.GetConnectionString("Mvp")
    ?? @"Server=(localdb)\LntAgentMvp;Database=LntAgentMvp;Integrated Security=true;Encrypt=false");
if (connection.InitialCatalog != "LntAgentMvp")
    throw new InvalidOperationException("Cấu hình phải trỏ đến cơ sở dữ liệu mẫu LntAgentMvp.");

var actor = builder.Configuration["AuditActor"] ?? "Người vận hành";
if (string.IsNullOrWhiteSpace(actor) || actor.Length > 100)
    throw new InvalidOperationException("AuditActor phải có từ 1 đến 100 ký tự.");

builder.Services.AddSingleton(new InventoryStore(connection.ConnectionString, actor));
builder.Services.AddMemoryCache(options => options.SizeLimit = 200);
var llmUrl = new Uri(builder.Configuration["Llm:BaseUrl"] ?? "http://127.0.0.1:8091/");
if (!llmUrl.IsLoopback || llmUrl.Scheme is not ("http" or "https") ||
    llmUrl.AbsolutePath != "/" || llmUrl.Query.Length != 0 || llmUrl.UserInfo.Length != 0)
    throw new InvalidOperationException("Llm:BaseUrl phải là địa chỉ gốc của dịch vụ mô hình cục bộ.");
builder.Services.AddHttpClient<DeleteRequestInterpreter>(client =>
{
    client.BaseAddress = llmUrl;
    client.Timeout = TimeSpan.FromSeconds(30);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AllowAutoRedirect = false,
    UseProxy = false,
});

var app = builder.Build();
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    if (HttpMethods.IsPost(context.Request.Method) && context.Request.Headers["X-Lnt-Action"] != "inventory")
    {
        await Results.Problem("Yêu cầu thao tác không hợp lệ.", statusCode: 400).ExecuteAsync(context);
        return;
    }
    try
    {
        await next(context);
    }
    catch (WorkflowException exception)
    {
        await Results.Problem(exception.Message, statusCode: exception.Status).ExecuteAsync(context);
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Inventory database operation failed.");
        var conflict = exception.Number is 1205 or 2601 or 2627;
        await Results.Problem(conflict
            ? "Dữ liệu đang thay đổi hoặc mã dòng đã tồn tại. Hãy tải lại và thử lại."
            : "Không thể hoàn thành thao tác với SQL Server. Hãy kiểm tra kết nối và thử lại.",
            statusCode: conflict ? 409 : 503).ExecuteAsync(context);
    }
});

var api = app.MapGroup("/api");
api.MapPost("/previews", async (PreviewRequest request, DeleteRequestInterpreter interpreter,
    InventoryStore store, IMemoryCache cache, CancellationToken ct) =>
{
    var input = request.Request?.Trim();
    if (string.IsNullOrEmpty(input) || input.Length > 200)
        throw new WorkflowException(400, "Nhập mã phiếu hoặc yêu cầu xóa tối đa 200 ký tự.");

    var code = await interpreter.InterpretAsync(input, ct);
    var rows = await store.FindLinesAsync(code, ct);
    if (rows.Count == 0)
        throw new WorkflowException(404, $"Không tìm thấy dòng nào đang hoạt động cho phiếu {code}.");

    var previewId = Guid.NewGuid();
    var expiresAt = DateTimeOffset.UtcNow.AddMinutes(5);
    cache.Set(previewId, new DeletePreview(code, input, rows),
        new MemoryCacheEntryOptions { AbsoluteExpiration = expiresAt, Size = 1 });
    return Results.Ok(new { previewId, code, expiresAt, rows = rows.Select(row => row.Line) });
});

api.MapPost("/previews/{id:guid}/confirm", async (Guid id, InventoryStore store, IMemoryCache cache, CancellationToken ct) =>
{
    cache.TryGetValue<DeletePreview>(id, out var preview);
    var count = await store.DeleteAsync(id, preview, ct);
    cache.Remove(id);
    return Results.Ok(new { batchId = id, deletedCount = count });
});

api.MapGet("/history", async ([FromQuery] int? page, InventoryStore store, CancellationToken ct) =>
    Results.Ok(await store.HistoryAsync(Math.Clamp(page ?? 1, 1, 1_000_000), ct)));

api.MapPost("/history/{id:guid}/restore", async (Guid id, InventoryStore store, CancellationToken ct) =>
    Results.Ok(new { restoredCount = await store.RestoreAsync(id, null, ct) }));

api.MapPost("/history/{id:guid}/lines/{lineId:int}/restore",
    async (Guid id, int lineId, InventoryStore store, CancellationToken ct) =>
        Results.Ok(new { restoredCount = await store.RestoreAsync(id, lineId, ct) }));

app.Run("http://127.0.0.1:5080");

record PreviewRequest(string? Request);
record DeletePreview(string Code, string Request, IReadOnlyList<VersionedLine> Rows);
record InventoryLine(int Id, string ItemName, int Quantity, string Unit);
record VersionedLine(InventoryLine Line, byte[] Version);
record DeletedLine(int Id, string ItemName, int Quantity, string Unit, DateTime? RestoredAt, string? RestoredBy);
record DeleteBatch(Guid Id, string Code, string Request, DateTime DeletedAt, string DeletedBy, List<DeletedLine> Rows);
record HistoryPage(int Page, bool HasMore, IEnumerable<DeleteBatch> Batches);
sealed class WorkflowException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
