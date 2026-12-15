using System.Text.Json.Nodes;
using Microsoft.OpenApi;

static class AgentApiDocumentation
{
    public const string ActionHeader = "X-Lnt-Action";
    public const string ActionValue = "inventory";

    public static void AddAgentOpenApi(this IServiceCollection services)
    {
        services.AddOpenApi(options =>
        {
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0;
            options.ShouldInclude = description => description.RelativePath?.StartsWith("api/", StringComparison.Ordinal) == true;
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "LNT Agent API";
                document.Info.Description = "API cho giao diện Next.js. Agent tra cứu SQL Server qua MCP, tìm quy trình qua RAG và yêu cầu xác nhận trước khi xóa dữ liệu.";
                return Task.CompletedTask;
            });
            options.AddOperationTransformer((operation, context, _) =>
            {
                if (context.Description.HttpMethod == HttpMethods.Post)
                {
                    operation.Parameters ??= [];
                    operation.Parameters.Add(new OpenApiParameter
                    {
                        Name = ActionHeader,
                        In = ParameterLocation.Header,
                        Required = true,
                        Description = "Giá trị API yêu cầu cho mọi lệnh POST.",
                        Schema = new OpenApiSchema { Type = JsonSchemaType.String, Default = JsonValue.Create(ActionValue) },
                    });
                }
                return Task.CompletedTask;
            });
        });
    }

    public static RouteHandlerBuilder DocumentKnowledgeUpload(this RouteHandlerBuilder route) =>
        route.AddOpenApiOperationTransformer((operation, _, _) =>
        {
            operation.RequestBody = new OpenApiRequestBody
            {
                Required = true,
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["multipart/form-data"] = new()
                    {
                        Schema = new OpenApiSchema
                        {
                            Type = JsonSchemaType.Object,
                            Required = new HashSet<string> { "file" },
                            Properties = new Dictionary<string, IOpenApiSchema>
                            {
                                ["file"] = new OpenApiSchema
                                {
                                    Type = JsonSchemaType.String, Format = "binary",
                                    Description = "Một tệp PDF, DOCX, TXT hoặc MD tối đa 8 MB.",
                                },
                                ["documentId"] = new OpenApiSchema
                                {
                                    Type = JsonSchemaType.String, Format = "uuid",
                                    Default = JsonValue.Create(""),
                                    Description = "Để trống khi tải tài liệu mới. Điền ID tài liệu để tạo phiên bản tiếp theo.",
                                },
                            },
                        },
                    },
                },
            };
            return Task.CompletedTask;
        });
}
