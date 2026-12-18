namespace DocMind.Core.Storage;

public sealed record DocumentInfo(Guid Id, string Title, string FileName, int ChunkCount, DateTimeOffset IngestedAt);

/// <summary>A retrievable passage. <see cref="Section"/> is the heading path, e.g. "Refund Policy › Exceptions".</summary>
public sealed record Chunk(Guid Id, Guid DocumentId, string DocumentTitle, int Index, string Section, string Text, float[] Embedding);

public sealed record ScoredChunk(Chunk Chunk, double Score);
