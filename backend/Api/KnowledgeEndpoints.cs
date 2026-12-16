static class KnowledgeEndpoints
{
    public static void MapKnowledgeEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/knowledge", async (AgentSetup setup, KnowledgeStore store, KnowledgeEmbeddings embeddings, CancellationToken ct) =>
        {
            setup.RequireReady();
            return Results.Ok(new { model = embeddings.Model, files = await store.ListAsync(ct) });
        }).WithTags("Kho quy trình").WithSummary("Liệt kê tài liệu và trạng thái chỉ mục RAG");

        api.MapPost("/knowledge/upload", async (HttpRequest request, AgentSetup setup, KnowledgeStore store, CancellationToken ct) =>
        {
            setup.RequireReady();
            if (!request.HasFormContentType || request.ContentLength > KnowledgeExtraction.FileLimit + 64 * 1024)
                throw new WorkflowException(400, "Chọn một tệp PDF, DOCX, TXT hoặc MD tối đa 8 MB.");
            var form = await request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file");
            if (form.Files.Count != 1 || file is null || file.Length == 0 || file.Length > KnowledgeExtraction.FileLimit)
                throw new WorkflowException(400, "Chọn một tệp PDF, DOCX, TXT hoặc MD tối đa 8 MB.");
            var name = Path.GetFileName(file.FileName);
            if (name.Length is < 1 or > 200 || name.Any(char.IsControl) || !KnowledgeExtraction.Supported(name))
                throw new WorkflowException(422, "Định dạng tài liệu chưa được hỗ trợ. Dùng PDF, DOCX, TXT hoặc MD.");
            Guid? documentId = null;
            if (form.TryGetValue("documentId", out var value) && !string.IsNullOrWhiteSpace(value))
            {
                if (!Guid.TryParse(value, out var id)) throw new WorkflowException(400, "Mã tài liệu không hợp lệ.");
                documentId = id;
            }
            using var data = new MemoryStream((int)file.Length);
            await file.CopyToAsync(data, ct);
            return Results.Ok(new { versionId = await store.UploadAsync(documentId, name, data.ToArray(), ct) });
        }).WithTags("Kho quy trình").WithSummary("Tải tài liệu hoặc thêm phiên bản mới").DocumentKnowledgeUpload();

        api.MapPost("/knowledge/versions/{id:guid}/index", async (Guid id, AgentSetup setup,
            KnowledgeStore store, KnowledgeEmbeddings embeddings, CancellationToken ct) =>
        {
            setup.RequireReady();
            await store.QueueAsync(id, embeddings.IndexKey, ct);
            return Results.Accepted();
        }).WithTags("Kho quy trình").WithSummary("Đưa phiên bản tài liệu vào hàng đợi lập chỉ mục")
            .Produces(StatusCodes.Status202Accepted);

        api.MapGet("/knowledge/files/{version:guid}", async (Guid version, AgentSetup setup, KnowledgeStore store, CancellationToken ct) =>
        {
            setup.RequireReady();
            var file = await store.DownloadAsync(version, ct);
            return file is { } item ? Results.File(item.Content, "application/octet-stream", item.Name) : Results.NotFound();
        }).WithTags("Kho quy trình").WithSummary("Tải tệp gốc theo mã phiên bản")
            .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream")
            .Produces(StatusCodes.Status404NotFound);

        api.MapPost("/knowledge/{id:guid}/remove", async (Guid id, AgentSetup setup, KnowledgeStore store, CancellationToken ct) =>
        {
            setup.RequireReady();
            await store.RemoveAsync(id, ct);
            return TypedResults.NoContent();
        }).WithTags("Kho quy trình").WithSummary("Gỡ tài liệu, các phiên bản và chỉ mục");
    }
}
