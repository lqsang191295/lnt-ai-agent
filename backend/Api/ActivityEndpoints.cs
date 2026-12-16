static class ActivityEndpoints
{
    public static void MapActivityEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/activity", (AgentActivity activity) => TypedResults.Ok(activity.Recent()))
            .WithTags("Hoạt động").WithSummary("Xem các bước agent vừa thực hiện");
    }
}
