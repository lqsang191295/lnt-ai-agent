static class AgentRuntime
{
    public static void MapAgentRuntime(this WebApplication app)
    {
        var api = app.MapGroup("/api");
        api.MapConnectionEndpoints();
        api.MapActivityEndpoints();
        api.MapKnowledgeEndpoints();
        api.MapChatEndpoints();
        api.MapPreviewEndpoints();
        api.MapHistoryEndpoints();
    }
}
