using System.Text;

namespace DocMind.Core.Ingestion;

public sealed record TextChunk(int Index, string Section, string Text);

/// <summary>
/// Structure-aware chunker: splits on Markdown headings first (so a chunk never mixes topics),
/// then packs paragraphs up to <see cref="MaxChars"/>, with sentence-level overlap between chunks.
/// Each chunk keeps its heading path, which is embedded with it and shown in citations.
/// </summary>
public sealed class MarkdownChunker
{
    public int MaxChars { get; init; } = 900;
    public int OverlapChars { get; init; } = 150;

    public IReadOnlyList<TextChunk> Chunk(string title, string markdown)
    {
        var chunks = new List<TextChunk>();
        var headings = new List<(int Level, string Text)>();
        var paragraphs = new List<string>();
        var current = new StringBuilder();

        void FlushParagraph()
        {
            if (current.Length > 0) paragraphs.Add(current.ToString().Trim());
            current.Clear();
        }

        void FlushSection()
        {
            FlushParagraph();
            if (paragraphs.Count == 0) return;
            var section = headings.Count == 0 ? title : string.Join(" › ", headings.Select(h => h.Text));
            foreach (var text in Pack(paragraphs)) chunks.Add(new TextChunk(chunks.Count, section, text));
            paragraphs.Clear();
        }

        foreach (var raw in markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            var line = raw.TrimEnd();
            var level = line.TakeWhile(c => c == '#').Count();
            if (level is > 0 and <= 6 && line.Length > level && line[level] == ' ')
            {
                FlushSection();
                headings.RemoveAll(h => h.Level >= level);
                headings.Add((level, line[(level + 1)..].Trim()));
            }
            else if (line.Length == 0)
            {
                FlushParagraph();
            }
            else
            {
                current.Append(current.Length > 0 ? " " : string.Empty).Append(line.Trim());
            }
        }
        FlushSection();
        return chunks;
    }

    private IEnumerable<string> Pack(List<string> paragraphs)
    {
        var sb = new StringBuilder();
        foreach (var p in paragraphs.SelectMany(SplitLong))
        {
            if (sb.Length > 0 && sb.Length + p.Length + 1 > MaxChars)
            {
                var done = sb.ToString();
                yield return done;
                sb.Clear().Append(Tail(done));
            }
            sb.Append(sb.Length > 0 ? "\n" : string.Empty).Append(p);
        }
        if (sb.Length > 0) yield return sb.ToString();
    }

    /// <summary>Paragraphs longer than MaxChars are split on sentence boundaries.</summary>
    private IEnumerable<string> SplitLong(string paragraph)
    {
        if (paragraph.Length <= MaxChars) { yield return paragraph; yield break; }
        var sb = new StringBuilder();
        foreach (var sentence in Sentences(paragraph))
        {
            if (sb.Length > 0 && sb.Length + sentence.Length > MaxChars) { yield return sb.ToString().Trim(); sb.Clear(); }
            sb.Append(sentence).Append(' ');
        }
        if (sb.Length > 0) yield return sb.ToString().Trim();
    }

    private string Tail(string text)
    {
        if (OverlapChars <= 0) return string.Empty;
        var sentences = Sentences(text).ToList();
        var tail = new List<string>();
        var len = 0;
        for (var i = sentences.Count - 1; i >= 0 && len + sentences[i].Length <= OverlapChars; i--)
        {
            tail.Insert(0, sentences[i]);
            len += sentences[i].Length;
        }
        return string.Join(' ', tail);
    }

    private static IEnumerable<string> Sentences(string text)
    {
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is '.' or '!' or '?' && (i + 1 == text.Length || text[i + 1] == ' '))
            {
                yield return text[start..(i + 1)].Trim();
                start = i + 1;
            }
        }
        if (start < text.Length && text[start..].Trim().Length > 0) yield return text[start..].Trim();
    }
}
