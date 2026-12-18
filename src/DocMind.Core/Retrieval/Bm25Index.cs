using DocMind.Core.Storage;

namespace DocMind.Core.Retrieval;

/// <summary>Okapi BM25 keyword index. Complements embeddings on exact terms: codes, names, numbers.</summary>
public sealed class Bm25Index
{
    private const double K1 = 1.2;
    private const double B = 0.75;

    private readonly List<(Chunk Chunk, Dictionary<string, int> Tf, int Length)> _docs = [];
    private readonly Dictionary<string, int> _df = [];
    private readonly double _avgLength;

    public Bm25Index(IEnumerable<Chunk> chunks)
    {
        foreach (var chunk in chunks)
        {
            var tokens = TextNormalizer.Tokenize($"{chunk.Section} {chunk.Text}");
            var tf = tokens.GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
            foreach (var term in tf.Keys) _df[term] = _df.GetValueOrDefault(term) + 1;
            _docs.Add((chunk, tf, tokens.Count));
        }
        _avgLength = _docs.Count == 0 ? 0 : _docs.Average(d => d.Length);
    }

    public IReadOnlyList<ScoredChunk> Search(string query, int k)
    {
        var terms = TextNormalizer.Tokenize(query).Distinct().ToList();
        if (terms.Count == 0 || _docs.Count == 0) return [];
        var n = _docs.Count;

        return _docs
            .Select(d =>
            {
                double score = 0;
                foreach (var term in terms)
                {
                    if (!d.Tf.TryGetValue(term, out var f)) continue;
                    var idf = Math.Log(1 + (n - _df[term] + 0.5) / (_df[term] + 0.5));
                    score += idf * f * (K1 + 1) / (f + K1 * (1 - B + B * d.Length / _avgLength));
                }
                return new ScoredChunk(d.Chunk, score);
            })
            .Where(s => s.Score > 0)
            .OrderByDescending(s => s.Score)
            .Take(k)
            .ToList();
    }
}
