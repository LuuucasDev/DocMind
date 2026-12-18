using DocMind.Core.Storage;
using Microsoft.Extensions.AI;

namespace DocMind.Core.Ingestion;

public sealed class IngestionService(IChunkStore store, IEmbeddingGenerator<string, Embedding<float>> embeddings, MarkdownChunker chunker, TimeProvider clock)
{
    public const int EmbeddingBatchSize = 64;

    public async Task<DocumentInfo> IngestAsync(string fileName, string content, CancellationToken ct)
    {
        var title = TitleFrom(fileName, content);
        var pieces = chunker.Chunk(title, content);
        if (pieces.Count == 0) throw new ArgumentException("The document has no text content.", nameof(content));

        var docId = Guid.CreateVersion7();
        var chunks = new List<Chunk>(pieces.Count);
        foreach (var batch in pieces.Chunk(EmbeddingBatchSize))
        {
            // The section path is embedded with the text: it carries meaning the paragraph alone may lack.
            var vectors = await embeddings.GenerateAsync(batch.Select(p => $"{p.Section}\n{p.Text}"), cancellationToken: ct);
            chunks.AddRange(batch.Zip(vectors, (p, v) => new Chunk(Guid.CreateVersion7(), docId, title, p.Index, p.Section, p.Text, v.Vector.ToArray())));
        }

        var doc = new DocumentInfo(docId, title, fileName, chunks.Count, clock.GetUtcNow());
        await store.AddAsync(doc, chunks, ct);
        return doc;
    }

    private static string TitleFrom(string fileName, string content)
    {
        var h1 = content.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal));
        return h1 is not null ? h1[2..].Trim() : Path.GetFileNameWithoutExtension(fileName);
    }
}
