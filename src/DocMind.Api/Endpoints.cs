using System.Text;
using DocMind.Core.Answering;
using DocMind.Core.Ingestion;
using DocMind.Core.Retrieval;
using DocMind.Core.Storage;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DocMind.Api;

public static class Endpoints
{
    public sealed record AskRequest(string Question);
    public sealed record SearchHit(string Document, string Section, string Text, double Score, int? VectorRank, int? KeywordRank);

    private static readonly string[] AllowedExtensions = [".md", ".markdown", ".txt"];

    public static void MapDocMindEndpoints(this IEndpointRouteBuilder app)
    {
        var docs = app.MapGroup("/api/v1/documents").WithTags("Documents");
        docs.MapGet("/", (IChunkStore store, CancellationToken ct) => store.ListDocumentsAsync(ct)).WithSummary("Lists indexed documents.");
        docs.MapPost("/", UploadAsync).DisableAntiforgery().WithSummary("Uploads and indexes a Markdown or text document.");
        docs.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound>> (Guid id, IChunkStore store, CancellationToken ct) =>
            await store.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound()).WithSummary("Removes a document and its chunks.");

        app.MapGet("/api/v1/search", async (string q, HybridRetriever retriever, CancellationToken ct) =>
                (await retriever.RetrieveAsync(q, 8, ct)).Select(r => new SearchHit(r.Chunk.DocumentTitle, r.Chunk.Section, r.Chunk.Text, r.FusedScore, r.VectorRank, r.KeywordRank)))
            .WithTags("Q&A").WithSummary("Hybrid retrieval only (no LLM): shows vector rank, keyword rank and fused score.");

        app.MapPost("/api/v1/ask", AskAsync).WithTags("Q&A").RequireRateLimiting("ai")
            .WithSummary("Answers a question from the documents with verified citations.");
    }

    private static async Task<Results<Created<DocumentInfo>, ProblemHttpResult>> UploadAsync(IFormFile file, IngestionService ingestion, CancellationToken ct)
    {
        if (!AllowedExtensions.Contains(Path.GetExtension(file.FileName).ToLowerInvariant()))
            return TypedResults.Problem("Only .md and .txt files are supported.", statusCode: StatusCodes.Status415UnsupportedMediaType);
        if (file.Length is 0 or > 2 * 1024 * 1024)
            return TypedResults.Problem("The file must have between 1 byte and 2 MB.", statusCode: StatusCodes.Status400BadRequest);

        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8);
        try
        {
            var doc = await ingestion.IngestAsync(file.FileName, await reader.ReadToEndAsync(ct), ct);
            return TypedResults.Created($"/api/v1/documents/{doc.Id}", doc);
        }
        catch (ArgumentException ex)
        {
            return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    private static async Task<Results<Ok<AskResult>, ProblemHttpResult>> AskAsync(AskRequest request, AskService ask, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Question) || request.Question.Length > 1000)
            return TypedResults.Problem("The question must have between 1 and 1000 characters.", statusCode: StatusCodes.Status400BadRequest);
        return TypedResults.Ok(await ask.AskAsync(request.Question.Trim(), ct));
    }
}
