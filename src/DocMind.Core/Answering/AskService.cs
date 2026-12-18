using System.Diagnostics;
using DocMind.Core.Retrieval;

namespace DocMind.Core.Answering;

public sealed class AskService(HybridRetriever retriever, IAnswerGenerator generator)
{
    public const int TopK = 5;

    public async Task<AskResult> AskAsync(string question, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var sources = await retriever.RetrieveAsync(question, TopK, ct);
        var retrievalMs = sw.ElapsedMilliseconds;

        sw.Restart();
        var generated = sources.Count == 0
            ? new GeneratedAnswer(false, "No documents are indexed yet.", [])
            : await generator.GenerateAsync(question, sources, ct);
        var (citations, grounding) = GroundingValidator.Verify(generated, sources);

        var views = sources.Select((s, i) => new SourceView(i + 1, s.Chunk.DocumentTitle, s.Chunk.Section, s.Chunk.Text, s.FusedScore, s.VectorRank, s.KeywordRank)).ToList();
        return new AskResult(question, generated.Answer, generated.Answerable, citations, views, grounding, generator.Name, retrievalMs, sw.ElapsedMilliseconds);
    }
}
