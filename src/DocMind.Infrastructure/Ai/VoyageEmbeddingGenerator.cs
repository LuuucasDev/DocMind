using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;

namespace DocMind.Infrastructure.Ai;

/// <summary>Voyage AI embeddings (recommended by Anthropic, which does not offer its own embedding model).</summary>
public sealed class VoyageEmbeddingGenerator(HttpClient http, string model) : IEmbeddingGenerator<string, Embedding<float>>
{
    private sealed record Request([property: JsonPropertyName("input")] IReadOnlyList<string> Input, [property: JsonPropertyName("model")] string Model);
    private sealed record Item([property: JsonPropertyName("embedding")] float[] Embedding, [property: JsonPropertyName("index")] int Index);
    private sealed record Response([property: JsonPropertyName("data")] IReadOnlyList<Item> Data);

    public async Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        var response = await http.PostAsJsonAsync("v1/embeddings", new Request(values.ToList(), model), cancellationToken);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<Response>(cancellationToken) ?? throw new InvalidOperationException("Empty Voyage response.");
        return new GeneratedEmbeddings<Embedding<float>>(body.Data.OrderBy(d => d.Index).Select(d => new Embedding<float>(d.Embedding)));
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
