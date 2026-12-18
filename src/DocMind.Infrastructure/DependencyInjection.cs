using Anthropic;
using Anthropic.Core;
using DocMind.Core.Answering;
using DocMind.Core.Ingestion;
using DocMind.Core.Storage;
using DocMind.Infrastructure.Ai;
using DocMind.Infrastructure.Postgres;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DocMind.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddDocMindInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        // Embeddings: Voyage AI when configured, local hashing embeddings otherwise.
        var voyageKey = config["Voyage:ApiKey"];
        int dims;
        if (string.IsNullOrWhiteSpace(voyageKey))
        {
            dims = 384;
            services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(new HashingEmbeddingGenerator(dims));
        }
        else
        {
            dims = config.GetValue("Voyage:Dimensions", 1024);
            services.AddHttpClient("voyage", c =>
            {
                c.BaseAddress = new Uri("https://api.voyageai.com/");
                c.DefaultRequestHeaders.Authorization = new("Bearer", voyageKey);
            });
            services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(sp =>
                new VoyageEmbeddingGenerator(sp.GetRequiredService<IHttpClientFactory>().CreateClient("voyage"), config["Voyage:Model"] ?? "voyage-3.5"));
        }

        // Storage: PostgreSQL + pgvector when configured, in-memory otherwise.
        var postgres = config.GetConnectionString("Postgres");
        if (string.IsNullOrWhiteSpace(postgres))
        {
            services.AddSingleton<IChunkStore, InMemoryChunkStore>();
        }
        else
        {
            services.AddSingleton(new EmbeddingDimensions(dims));
            services.AddDbContextFactory<DocMindDbContext>(o => o.UseNpgsql(postgres, n => n.UseVector()));
            services.AddSingleton<IChunkStore, PgVectorChunkStore>();
        }

        // Answers: Claude when configured, extractive answers otherwise.
        var anthropicKey = config["Anthropic:ApiKey"];
        if (string.IsNullOrWhiteSpace(anthropicKey))
        {
            services.AddSingleton<IAnswerGenerator, ExtractiveAnswerGenerator>();
        }
        else
        {
            services.AddChatClient(_ => new AnthropicClient(new ClientOptions { ApiKey = anthropicKey }).AsIChatClient(config["Anthropic:Model"] ?? "claude-sonnet-5-5", 2048))
                .UseLogging()
                .UseOpenTelemetry(sourceName: "DocMind.AI", configure: c => c.EnableSensitiveData = false);
            services.AddSingleton<IAnswerGenerator, ClaudeAnswerGenerator>();
        }
        return services;
    }

}
