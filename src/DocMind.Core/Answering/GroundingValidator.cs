using DocMind.Core.Retrieval;

namespace DocMind.Core.Answering;

/// <summary>
/// Guards against hallucinated citations: a citation is verified only if it points to a real source
/// and its quote actually appears in that source (after normalisation). The grounding score is the share
/// of verified citations and is returned to the client so the UI can warn the user.
/// </summary>
public static class GroundingValidator
{
    public static (IReadOnlyList<VerifiedCitation> Citations, double Score) Verify(GeneratedAnswer answer, IReadOnlyList<RetrievedChunk> sources)
    {
        var verified = answer.Citations
            .Select(c =>
            {
                if (c.Source < 1 || c.Source > sources.Count)
                    return new VerifiedCitation(c.Source, c.Quote, "?", "?", false);
                var chunk = sources[c.Source - 1].Chunk;
                return new VerifiedCitation(c.Source, c.Quote, chunk.DocumentTitle, chunk.Section, Contains(chunk.Text, c.Quote));
            })
            .ToList();

        var score = verified.Count == 0 ? (answer.Answerable ? 0 : 1) : verified.Count(v => v.Verified) / (double)verified.Count;
        return (verified, Math.Round(score, 2));
    }

    private static bool Contains(string text, string quote)
    {
        var t = string.Join(' ', TextNormalizer.Tokenize(text));
        var q = string.Join(' ', TextNormalizer.Tokenize(quote.Trim('"', '“', '”', '…', '.')));
        return q.Length > 0 && t.Contains(q, StringComparison.Ordinal);
    }
}
