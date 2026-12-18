using System.ComponentModel;
using DocMind.Core.Retrieval;

namespace DocMind.Core.Answering;

[Description("Resposta fundamentada exclusivamente nas fontes fornecidas.")]
public sealed record GeneratedAnswer(
    [property: Description("true se as fontes contêm a informação necessária; false caso contrário.")] bool Answerable,
    [property: Description("Resposta direta, em markdown, no idioma da pergunta. Cada afirmação termina com a citação [n].")] string Answer,
    [property: Description("Citações que sustentam a resposta.")] IReadOnlyList<Citation> Citations);

public sealed record Citation(
    [property: Description("Número da fonte, exatamente como recebido (1, 2, ...).")] int Source,
    [property: Description("Trecho copiado literalmente da fonte (até 30 palavras) que comprova a afirmação.")] string Quote);

public sealed record SourceView(int Number, string Document, string Section, string Text, double Score, int? VectorRank, int? KeywordRank);

public sealed record VerifiedCitation(int Source, string Quote, string Document, string Section, bool Verified);

public sealed record AskResult(
    string Question,
    string Answer,
    bool Answerable,
    IReadOnlyList<VerifiedCitation> Citations,
    IReadOnlyList<SourceView> Sources,
    double GroundingScore,
    string GeneratedBy,
    long RetrievalMs,
    long GenerationMs);

public interface IAnswerGenerator
{
    string Name { get; }
    Task<GeneratedAnswer> GenerateAsync(string question, IReadOnlyList<RetrievedChunk> sources, CancellationToken ct);
}
