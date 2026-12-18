using DocMind.Core.Ingestion;
using DocMind.Core.Storage;

namespace DocMind.Api;

/// <summary>Indexes the sample handbook on first start so the API is useful immediately.</summary>
public sealed partial class SampleCorpusSeeder(IConfiguration config, IChunkStore store, IngestionService ingestion, ILogger<SampleCorpusSeeder> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!config.GetValue("SeedSampleCorpus", true) || (await store.ListDocumentsAsync(cancellationToken)).Count > 0) return;
        var dir = Path.Combine(AppContext.BaseDirectory, "corpus");
        if (!Directory.Exists(dir)) return;
        foreach (var file in Directory.GetFiles(dir, "*.md").Order())
        {
            await ingestion.IngestAsync(Path.GetFileName(file), await File.ReadAllTextAsync(file, cancellationToken), cancellationToken);
        }
        LogSeeded(logger, dir);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Sample corpus indexed from {Dir}")]
    private static partial void LogSeeded(ILogger logger, string dir);
}
