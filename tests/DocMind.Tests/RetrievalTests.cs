using DocMind.Core.Ingestion;
using DocMind.Core.Retrieval;
using DocMind.Core.Storage;

namespace DocMind.Tests;

public class RetrievalTests
{
    private static async Task<HybridRetriever> Build(params (string Name, string Markdown)[] docs)
    {
        var store = new InMemoryChunkStore();
        var embeddings = new HashingEmbeddingGenerator();
        var ingestion = new IngestionService(store, embeddings, new MarkdownChunker(), TimeProvider.System);
        foreach (var (name, md) in docs) await ingestion.IngestAsync(name, md, TestContext.Current.CancellationToken);
        return new HybridRetriever(store, embeddings);
    }

    [Fact]
    public void Bm25_ranks_documents_with_rare_query_terms_first()
    {
        static Chunk C(string text) => new(Guid.NewGuid(), Guid.NewGuid(), "d", 0, "s", text, []);
        var index = new Bm25Index([C("The refund policy explains refunds."), C("Our office has coffee and refunds are rare."), C("Coffee coffee coffee.")]);

        var hits = index.Search("refund policy", 3);

        hits[0].Chunk.Text.Should().StartWith("The refund policy");
        hits.Should().NotContain(h => h.Chunk.Text.StartsWith("Coffee coffee", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Hybrid_retrieval_finds_the_right_section_and_reports_both_ranks()
    {
        using var retriever = await Build(
            ("a.md", "# Security\n\n## MFA\n\nSMS codes are not allowed as a second factor."),
            ("b.md", "# Travel\n\n## Flights\n\nBook flights 14 days in advance."));

        var results = await retriever.RetrieveAsync("is SMS allowed as second factor?", 2, TestContext.Current.CancellationToken);

        results[0].Chunk.Section.Should().Be("Security › MFA");
        results[0].VectorRank.Should().Be(1);
        results[0].KeywordRank.Should().Be(1);
    }

    [Fact]
    public async Task Bm25_index_is_rebuilt_after_new_documents_are_ingested()
    {
        var store = new InMemoryChunkStore();
        var embeddings = new HashingEmbeddingGenerator();
        var ingestion = new IngestionService(store, embeddings, new MarkdownChunker(), TimeProvider.System);
        using var retriever = new HybridRetriever(store, embeddings);
        await ingestion.IngestAsync("a.md", "# A\n\nAlpha content.", TestContext.Current.CancellationToken);
        await retriever.RetrieveAsync("alpha", 1, TestContext.Current.CancellationToken);

        await ingestion.IngestAsync("b.md", "# B\n\nZebra stripes.", TestContext.Current.CancellationToken);
        var results = await retriever.RetrieveAsync("zebra", 1, TestContext.Current.CancellationToken);

        results[0].KeywordRank.Should().Be(1);
        results[0].Chunk.DocumentTitle.Should().Be("B");
    }
}
