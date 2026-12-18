using DocMind.Core.Retrieval;
using Microsoft.Extensions.AI;

namespace DocMind.Core.Ingestion;

/// <summary>
/// Local, dependency-free embeddings via feature hashing of unigrams + bigrams.
/// Not semantic like a neural model, but deterministic and good enough to run the full pipeline
/// offline (demo mode, CI). Production uses Voyage AI — the embedding provider recommended by Anthropic.
/// </summary>
public sealed class HashingEmbeddingGenerator(int dimensions = 384) : IEmbeddingGenerator<string, Embedding<float>>
{
    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        var result = new GeneratedEmbeddings<Embedding<float>>(values.Select(v => new Embedding<float>(Embed(v))));
        return Task.FromResult(result);
    }

    private float[] Embed(string text)
    {
        var vector = new float[dimensions];
        var tokens = TextNormalizer.Tokenize(text);
        for (var i = 0; i < tokens.Count; i++)
        {
            Add(vector, tokens[i], 1f);
            if (i + 1 < tokens.Count) Add(vector, $"{tokens[i]}_{tokens[i + 1]}", 0.5f);
        }
        var norm = MathF.Sqrt(vector.Sum(x => x * x));
        if (norm > 0) for (var i = 0; i < vector.Length; i++) vector[i] /= norm;
        return vector;
    }

    private void Add(float[] vector, string feature, float weight)
    {
        var hash = Fnv1a(feature);
        var sign = (hash & 1) == 0 ? 1f : -1f; // signed hashing reduces collision bias
        vector[(int)(hash >> 1) % dimensions] += sign * weight;
    }

    private static uint Fnv1a(string s)
    {
        var hash = 2166136261u;
        foreach (var c in s)
        {
            hash ^= c;
            hash *= 16777619u;
        }
        return hash;
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
