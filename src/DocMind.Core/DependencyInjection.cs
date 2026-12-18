using DocMind.Core.Answering;
using DocMind.Core.Ingestion;
using DocMind.Core.Retrieval;
using Microsoft.Extensions.DependencyInjection;

namespace DocMind.Core;

public static class DependencyInjection
{
    public static IServiceCollection AddDocMindCore(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(new MarkdownChunker());
        services.AddSingleton<HybridRetriever>();
        services.AddSingleton<IngestionService>();
        services.AddSingleton<AskService>();
        return services;
    }
}
