using System.Collections.Concurrent;
using DocMind.Core.Retrieval;

namespace DocMind.Core.Storage;

public sealed class InMemoryChunkStore : IChunkStore
{
    private readonly ConcurrentDictionary<Guid, (DocumentInfo Doc, IReadOnlyList<Chunk> Chunks)> _docs = new();
    private long _version;

    public long Version => Interlocked.Read(ref _version);

    public Task AddAsync(DocumentInfo document, IReadOnlyList<Chunk> chunks, CancellationToken ct)
    {
        _docs[document.Id] = (document, chunks);
        Interlocked.Increment(ref _version);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<DocumentInfo>> ListDocumentsAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<DocumentInfo>>(_docs.Values.Select(d => d.Doc).OrderBy(d => d.Title).ToList());

    public Task<bool> DeleteAsync(Guid documentId, CancellationToken ct)
    {
        var removed = _docs.TryRemove(documentId, out _);
        if (removed) Interlocked.Increment(ref _version);
        return Task.FromResult(removed);
    }

    public Task<IReadOnlyList<Chunk>> AllChunksAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Chunk>>(_docs.Values.SelectMany(d => d.Chunks).ToList());

    public Task<IReadOnlyList<ScoredChunk>> VectorSearchAsync(float[] query, int k, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ScoredChunk>>(_docs.Values.SelectMany(d => d.Chunks)
            .Select(c => new ScoredChunk(c, VectorMath.Cosine(query, c.Embedding)))
            .OrderByDescending(s => s.Score).Take(k).ToList());
}
