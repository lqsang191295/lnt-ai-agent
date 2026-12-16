sealed record ToolReply<T>(T? Result, string? Error, int Status);
