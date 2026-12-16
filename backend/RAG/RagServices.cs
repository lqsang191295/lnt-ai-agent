static class RagServices
{
    public static void AddRag(this IServiceCollection services, Func<HttpClientHandler> handler)
    {
        services.AddSingleton<KnowledgeStore>();
        services.AddTransient<KnowledgeRetriever>();
        services.AddTransient<KnowledgeChat>();
        services.AddHostedService<KnowledgeIndexer>();
        services.AddHttpClient<KnowledgeEmbeddings>(client => client.Timeout = TimeSpan.FromSeconds(75))
            .ConfigurePrimaryHttpMessageHandler(handler);
    }
}
