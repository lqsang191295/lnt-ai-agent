static class AgentConfiguration
{
    public static void MapAgentConfiguration(this WebApplication app, InventorySources sources)
    {
        var api = app.MapGroup("/api");
        object View(AgentSettings settings) => new
        {
            ready = settings.Revision.HasValue && sources.Contains(settings.SqlSource),
            settings.Provider, settings.Model, settings.LocalUrl, settings.CloudConsent, settings.Prompt,
            settings.Documents, settings.Revision, settings.MaxTokens, settings.Team, hasApiKey = settings.ApiKey is not null,
            models = settings.Models.Select(model => new { model.Id, model.Provider, model.Model }),
            sqlSource = settings.SqlSource ?? "default", sqlSources = sources.Options,
        };

        api.MapGet("/setup", (AgentSetup setup) => Results.Ok(View(setup.Current)))
            .WithTags("Cấu hình").WithSummary("Đọc cấu hình agent từ SQL Server");
        api.MapPost("/setup", (SetupInput input, AgentSetup setup) =>
        {
            var settings = setup.Validate(input, final: true);
            if (!sources.Contains(settings.SqlSource))
                throw new WorkflowException(400, "Nguồn SQL Server test không còn trong cấu hình.");
            using (var timing = new AgentTiming("setup.save"))
            {
                setup.Save(settings, input.Revision);
                timing.Status = "ok";
            }
            return Results.Ok(View(setup.Current));
        }).WithTags("Cấu hình").WithSummary("Lưu cấu hình JSON vào SQL Server");
    }
}
