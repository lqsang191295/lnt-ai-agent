using Microsoft.Data.SqlClient;

static class ApiPipeline
{
    public static void ConfigureApi(this WebApplication app, string title)
    {
        app.Use(async (context, next) =>
        {
            if (context.GetEndpoint() is not RouteEndpoint endpoint ||
                (!HttpMethods.IsPost(context.Request.Method) && !context.Request.Path.StartsWithSegments("/api/chat")))
            {
                await next(context);
                return;
            }
            using var timing = new AgentTiming("total " + endpoint.RoutePattern.RawText);
            context.Response.Headers["X-Trace-Id"] = System.Diagnostics.Activity.Current?.TraceId.ToString();
            try
            {
                await next(context);
                timing.Status = context.Response.StatusCode.ToString();
            }
            finally
            {
                if (context.RequestAborted.IsCancellationRequested) timing.Status = "cancelled";
            }
        });
        app.Use(async (context, next) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (HttpMethods.IsPost(context.Request.Method) &&
                context.Request.Headers[AgentApiDocumentation.ActionHeader] != AgentApiDocumentation.ActionValue)
            {
                await Results.Problem("Yêu cầu thao tác không hợp lệ.", statusCode: 400).ExecuteAsync(context);
                return;
            }
            try { await next(context); }
            catch (WorkflowException exception)
            {
                context.RequestServices.GetService<AgentActivity>()?.Add(exception.Message, "error");
                await Results.Problem(exception.Message, statusCode: exception.Status).ExecuteAsync(context);
            }
            catch (SqlException exception)
            {
                app.Logger.LogError(exception, "SQL Server operation failed.");
                await Results.Problem("Thao tác SQL Server chưa hoàn tất.", statusCode: 503).ExecuteAsync(context);
            }
        });
        app.MapOpenApi();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/openapi/v1.json", title);
            options.DocumentTitle = title;
        });
    }
}
