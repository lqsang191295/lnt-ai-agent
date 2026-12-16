record ChatRequest(string? Request, string? ModelId, Guid? ContinuationId = null);
record PreviewRequest(string? Request, string? ModelId);
record SqlCheckInput(string? SqlSource);
