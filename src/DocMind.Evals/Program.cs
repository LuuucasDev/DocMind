// RAG evaluation harness: retrieval quality (hit@5, MRR) and answer quality (correctness,
// grounding, refusal on unanswerable questions). Exits with code 1 below the thresholds,
// so CI blocks changes (chunking, prompts, models) that make answers worse.
using System.Text.Json;
using DocMind.Core;
using DocMind.Core.Answering;
using DocMind.Core.Ingestion;
using DocMind.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

var root = args.Length > 0 ? args[0] : FindRepoRoot();
var config = new ConfigurationBuilder().AddEnvironmentVariables().Build();
var sp = new ServiceCollection().AddLogging().AddDocMindCore().AddDocMindInfrastructure(config).BuildServiceProvider();

var ingestion = sp.GetRequiredService<IngestionService>();
foreach (var file in Directory.GetFiles(Path.Combine(root, "samples", "corpus"), "*.md").Order())
    await ingestion.IngestAsync(Path.GetFileName(file), await File.ReadAllTextAsync(file), CancellationToken.None);

var cases = JsonSerializer.Deserialize<List<EvalCase>>(await File.ReadAllTextAsync(Path.Combine(root, "evals", "dataset.json")), JsonSerializerOptions.Web)!;
var ask = sp.GetRequiredService<AskService>();
var results = new List<(EvalCase Case, AskResult Result, int? Rank, bool Correct)>();

foreach (var c in cases)
{
    var r = await ask.AskAsync(c.Question, CancellationToken.None);
    int? rank = c.ExpectedDocument is null ? null : r.Sources.FirstOrDefault(s => s.Document == c.ExpectedDocument)?.Number;
    var correct = c.ExpectedDocument is null
        ? !r.Answerable
        : r.Answerable && c.MustContain.All(m => r.Answer.Contains(m, StringComparison.OrdinalIgnoreCase));
    results.Add((c, r, rank, correct));
}

var answerable = results.Where(r => r.Case.ExpectedDocument is not null).ToList();
var hitAt5 = answerable.Count(r => r.Rank is not null) / (double)answerable.Count;
var mrr = answerable.Average(r => r.Rank is { } k ? 1.0 / k : 0);
var accuracy = results.Count(r => r.Correct) / (double)results.Count;
var grounding = answerable.Where(r => r.Result.Answerable).Select(r => r.Result.GroundingScore).DefaultIfEmpty(0).Average();

Console.WriteLine($"# DocMind evals — generator: {results[0].Result.GeneratedBy}\n");
Console.WriteLine("| # | Question | Rank of expected doc | Correct | Grounding |");
Console.WriteLine("|---|---|---|---|---|");
for (var i = 0; i < results.Count; i++)
{
    var (c, r, rank, ok) = results[i];
    Console.WriteLine($"| {i + 1} | {c.Question} | {(c.ExpectedDocument is null ? "n/a (unanswerable)" : rank?.ToString() ?? "miss")} | {(ok ? "✅" : "❌")} | {r.GroundingScore:0.00} |");
}
Console.WriteLine($"\n**Retrieval** hit@5 = {hitAt5:P0} · MRR = {mrr:0.00}");
Console.WriteLine($"**Answers** accuracy = {accuracy:P0} · avg grounding = {grounding:0.00}");

var thresholds = (HitAt5: 0.9, Mrr: 0.75, Accuracy: 0.6);
var pass = hitAt5 >= thresholds.HitAt5 && mrr >= thresholds.Mrr && accuracy >= thresholds.Accuracy;
Console.WriteLine(pass ? "\nQuality gate: PASSED" : $"\nQuality gate: FAILED (thresholds hit@5 ≥ {thresholds.HitAt5:P0}, MRR ≥ {thresholds.Mrr}, accuracy ≥ {thresholds.Accuracy:P0})");
return pass ? 0 : 1;

static string FindRepoRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "evals"))) dir = dir.Parent;
    return dir?.FullName ?? throw new DirectoryNotFoundException("Could not find the repository root (folder with /evals).");
}

internal sealed record EvalCase(string Question, string? ExpectedDocument, string[] MustContain);
