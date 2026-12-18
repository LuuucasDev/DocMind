using DocMind.Core.Storage;
using Microsoft.Extensions.AI;

namespace DocMind.Core.Retrieval;

public sealed record RetrievedChunk(Chunk Chunk, double FusedScore, int? VectorRank, int? KeywordRank);

/// <summary>
/// Hybrid search: semantic (embeddings) + lexical (BM25), merged with Reciprocal Rank Fusion.
/// RRF needs no score normalisation, which is why it is the default in most production RAG stacks.
/// </summary>
public sealed class HybridRetriever(IChunkStore store, IEmbeddingGenerator<string, Embedding<float>> embeddings) : IDisposable
{
    public const int Candidates = 20;
    public const int RrfK = 60;

    private readonly SemaphoreSlim _lock = new(1, 1);
    private (long Version, Bm25Index Index)? _bm25;

    public async Task<IReadOnlyList<RetrievedChunk>> RetrieveAsync(string query, int topK, CancellationToken ct)
    {
        var queryVector = (await embeddings.GenerateAsync([query], cancellationToken: ct))[0].Vector.ToArray();
        var vector = await store.VectorSearchAsync(queryVector, Candidates, ct);
        var keyword = (await GetBm25Async(ct)).Search(query, Candidates);

        var fused = new Dictionary<Guid, (Chunk Chunk, double Score, int? V, int? K)>();
        for (var i = 0; i < vector.Count; i++)
        {
            var c = vector[i].Chunk;
            fused[c.Id] = (c, 1.0 / (RrfK + i + 1), i + 1, null);
        }
        for (var i = 0; i < keyword.Count; i++)
        {
            var c = keyword[i].Chunk;
            var prev = fused.GetValueOrDefault(c.Id, (c, 0, null, null));
            fused[c.Id] = (c, prev.Score + 1.0 / (RrfK + i + 1), prev.V, i + 1);
        }

        return fused.Values
            .OrderByDescending(f => f.Score)
            .Take(topK)
            .Select(f => new RetrievedChunk(f.Chunk, Math.Round(f.Score, 5), f.V, f.K))
            .ToList();
    }

    private async Task<Bm25Index> GetBm25Async(CancellationToken ct)
    {
        var version = store.Version;
        if (_bm25 is { } cached && cached.Version == version) return cached.Index;
        await _lock.WaitAsync(ct);
        try
        {
            if (_bm25 is { } again && again.Version == version) return again.Index;
            var index = new Bm25Index(await store.AllChunksAsync(ct));
            _bm25 = (version, index);
            return index;
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose() => _lock.Dispose();
}
