namespace DocMind.Core.Storage;

/// <summary>Persistence + vector search. Implementations: in-memory (dev/tests) and PostgreSQL + pgvector.</summary>
public interface IChunkStore
{
    Task AddAsync(DocumentInfo document, IReadOnlyList<Chunk> chunks, CancellationToken ct);
    Task<IReadOnlyList<DocumentInfo>> ListDocumentsAsync(CancellationToken ct);
    Task<bool> DeleteAsync(Guid documentId, CancellationToken ct);
    Task<IReadOnlyList<Chunk>> AllChunksAsync(CancellationToken ct);
    Task<IReadOnlyList<ScoredChunk>> VectorSearchAsync(float[] query, int k, CancellationToken ct);

    /// <summary>Incremented on every write so in-memory indexes (BM25) know when to rebuild.</summary>
    long Version { get; }
}
