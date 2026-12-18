using DocMind.Core.Ingestion;

namespace DocMind.Tests;

public class ChunkerTests
{
    [Fact]
    public void Chunks_keep_the_heading_path_and_never_mix_sections()
    {
        const string md = "# Handbook\n\n## Travel\n\nBook early.\n\n### Flights\n\nEconomy by default.\n\n## Security\n\nUse MFA.";

        var chunks = new MarkdownChunker().Chunk("Handbook", md);

        chunks.Select(c => c.Section).Should().Equal("Handbook › Travel", "Handbook › Travel › Flights", "Handbook › Security");
        chunks[2].Text.Should().Be("Use MFA.");
    }

    [Fact]
    public void Long_sections_are_split_with_sentence_overlap()
    {
        var sentences = Enumerable.Range(1, 40).Select(i => $"Sentence number {i} has some words.");
        var md = "# Doc\n\n" + string.Join(" ", sentences);

        var chunks = new MarkdownChunker { MaxChars = 300, OverlapChars = 80 }.Chunk("Doc", md);

        chunks.Should().HaveCountGreaterThan(3);
        chunks.Should().OnlyContain(c => c.Text.Length <= 300 + 80);
        var lastSentenceOfFirst = chunks[0].Text.Split(". ")[^1].TrimEnd('.');
        chunks[1].Text.Should().Contain(lastSentenceOfFirst, "consecutive chunks overlap so context is not cut mid-thought");
    }
}
