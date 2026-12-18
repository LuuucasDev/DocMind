using DocMind.Core.Retrieval;

namespace DocMind.Core.Answering;

/// <summary>Demo-mode generator (no API key): answers with the best-matching sentences, cited verbatim.</summary>
public sealed class ExtractiveAnswerGenerator : IAnswerGenerator
{
    public const double MinRelevance = 0.02;

    public string Name => "extractive";

    public Task<GeneratedAnswer> GenerateAsync(string question, IReadOnlyList<RetrievedChunk> sources, CancellationToken ct)
    {
        var terms = TextNormalizer.Tokenize(question).ToHashSet();
        var best = sources
            .Select((s, i) => (Number: i + 1, s.FusedScore, Sentences: s.Chunk.Text.Split(". ", StringSplitOptions.RemoveEmptyEntries)))
            .SelectMany(s => s.Sentences.Select(sentence => (s.Number, s.FusedScore, Sentence: sentence.TrimEnd('.'),
                Overlap: TextNormalizer.Tokenize(sentence).Count(terms.Contains))))
            .Where(x => x.Overlap > 0)
            .OrderByDescending(x => x.Overlap).ThenByDescending(x => x.FusedScore)
            .Take(2)
            .ToList();

        if (best.Count == 0 || sources.Count == 0 || sources[0].FusedScore < MinRelevance)
            return Task.FromResult(new GeneratedAnswer(false, "I could not find this information in the indexed documents.", []));

        var answer = string.Join(" ", best.Select(b => $"{b.Sentence}. [{b.Number}]"));
        return Task.FromResult(new GeneratedAnswer(true, answer, best.Select(b => new Citation(b.Number, b.Sentence)).ToList()));
    }
}
