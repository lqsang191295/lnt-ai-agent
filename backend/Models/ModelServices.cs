static class ModelServices
{
    public static void AddAgentModels(this IServiceCollection services, Func<HttpClientHandler> handler)
    {
        services.AddTransient<AgentModel>();
        services.AddHttpClient("AgentModels", client => client.Timeout = TimeSpan.FromSeconds(120))
            .ConfigurePrimaryHttpMessageHandler(handler)
            .AddTypedClient<LocalModel>()
            .AddTypedClient<ModelProvider, OpenAiModel>()
            .AddTypedClient<ModelProvider, GeminiModel>()
            .AddTypedClient<ModelProvider, AnthropicModel>();
        services.AddTransient<ModelProvider>(provider => provider.GetRequiredService<LocalModel>());
    }
}
