using DocMind.Core.Storage;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace DocMind.Infrastructure.Postgres;

public sealed class DocumentRow
{
    public Guid Id { get; set; }
    public string Title { get; set; } = default!;
    public string FileName { get; set; } = default!;
    public int ChunkCount { get; set; }
    public DateTimeOffset IngestedAt { get; set; }
}

public sealed class ChunkRow
{
    public Guid Id { get; set; }
    public Guid DocumentId { get; set; }
    public string DocumentTitle { get; set; } = default!;
    public int Index { get; set; }
    public string Section { get; set; } = default!;
    public string Text { get; set; } = default!;
    public Vector Embedding { get; set; } = default!;
}

public sealed class DocMindDbContext(DbContextOptions<DocMindDbContext> options, EmbeddingDimensions dims) : DbContext(options)
{
    public DbSet<DocumentRow> Documents => Set<DocumentRow>();
    public DbSet<ChunkRow> Chunks => Set<ChunkRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("vector");
        modelBuilder.Entity<DocumentRow>().ToTable("documents").HasKey(d => d.Id);
        modelBuilder.Entity<ChunkRow>(e =>
        {
            e.ToTable("chunks");
            e.HasKey(c => c.Id);
            e.HasIndex(c => c.DocumentId);
            e.Property(c => c.Embedding).HasColumnType($"vector({dims.Value})");
            // HNSW index for approximate nearest-neighbour search with cosine distance.
            e.HasIndex(c => c.Embedding).HasMethod("hnsw").HasOperators("vector_cosine_ops");
        });
    }
}

public sealed record EmbeddingDimensions(int Value);

public sealed class PgVectorChunkStore(IDbContextFactory<DocMindDbContext> factory) : IChunkStore
{
    private long _version = DateTime.UtcNow.Ticks;

    public long Version => Interlocked.Read(ref _version);

    public async Task AddAsync(DocumentInfo document, IReadOnlyList<Chunk> chunks, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.Documents.Add(new DocumentRow { Id = document.Id, Title = document.Title, FileName = document.FileName, ChunkCount = document.ChunkCount, IngestedAt = document.IngestedAt });
        db.Chunks.AddRange(chunks.Select(c => new ChunkRow
        {
            Id = c.Id, DocumentId = c.DocumentId, DocumentTitle = c.DocumentTitle, Index = c.Index, Section = c.Section, Text = c.Text, Embedding = new Vector(c.Embedding),
        }));
        await db.SaveChangesAsync(ct);
        Interlocked.Increment(ref _version);
    }

    public async Task<IReadOnlyList<DocumentInfo>> ListDocumentsAsync(CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Documents.OrderBy(d => d.Title)
            .Select(d => new DocumentInfo(d.Id, d.Title, d.FileName, d.ChunkCount, d.IngestedAt)).ToListAsync(ct);
    }

    public async Task<bool> DeleteAsync(Guid documentId, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Chunks.Where(c => c.DocumentId == documentId).ExecuteDeleteAsync(ct);
        var deleted = await db.Documents.Where(d => d.Id == documentId).ExecuteDeleteAsync(ct) > 0;
        Interlocked.Increment(ref _version);
        return deleted;
    }

    public async Task<IReadOnlyList<Chunk>> AllChunksAsync(CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.Chunks.AsNoTracking().ToListAsync(ct);
        return rows.Select(ToChunk).ToList();
    }

    public async Task<IReadOnlyList<ScoredChunk>> VectorSearchAsync(float[] query, int k, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = new Vector(query);
        var rows = await db.Chunks.AsNoTracking()
            .OrderBy(c => c.Embedding.CosineDistance(q))
            .Take(k)
            .Select(c => new { Row = c, Distance = c.Embedding.CosineDistance(q) })
            .ToListAsync(ct);
        return rows.Select(r => new ScoredChunk(ToChunk(r.Row), 1 - r.Distance)).ToList();
    }

    private static Chunk ToChunk(ChunkRow r) => new(r.Id, r.DocumentId, r.DocumentTitle, r.Index, r.Section, r.Text, r.Embedding.ToArray());
}
