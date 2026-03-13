namespace Vectra.Infrastructure.Text;

/// <summary>
/// Splits text into overlapping chunks that respect sentence boundaries where possible.
/// Used by the indexing pipeline to prepare documents for embedding generation.
/// </summary>
public static class TextChunker
{
    private static readonly char[] SentenceEndings = ['.', '!', '?'];

    /// <summary>
    /// Splits <paramref name="text"/> into chunks of at most <paramref name="maxChunkSize"/>
    /// characters with <paramref name="overlap"/> characters of overlap between consecutive chunks.
    /// The splitter tries to break on sentence boundaries (., !, ?) when a boundary falls
    /// within the last 20% of the chunk window. If no sentence boundary is found, the
    /// splitter falls back to the nearest whitespace, and finally to a hard cut.
    /// </summary>
    /// <param name="text">The input text to chunk.</param>
    /// <param name="maxChunkSize">Maximum number of characters per chunk.</param>
    /// <param name="overlap">
    /// Number of characters from the end of the previous chunk to repeat at the start
    /// of the next chunk. Must be less than <paramref name="maxChunkSize"/>.
    /// </param>
    /// <returns>An ordered, read-only list of text chunks.</returns>
    public static IReadOnlyList<string> ChunkText(string text, int maxChunkSize = 500, int overlap = 50)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (maxChunkSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxChunkSize), "Max chunk size must be positive.");
        }

        if (overlap < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(overlap), "Overlap must be non-negative.");
        }

        if (overlap >= maxChunkSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(overlap),
                "Overlap must be less than max chunk size.");
        }

        // Normalize whitespace: collapse runs of whitespace into single spaces and trim.
        var normalized = NormalizeWhitespace(text);

        if (normalized.Length == 0)
        {
            return [];
        }

        if (normalized.Length <= maxChunkSize)
        {
            return [normalized];
        }

        var chunks = new List<string>();
        var position = 0;

        while (position < normalized.Length)
        {
            var remaining = normalized.Length - position;
            var chunkLength = Math.Min(maxChunkSize, remaining);

            if (chunkLength == remaining)
            {
                // Last chunk — take everything that's left.
                chunks.Add(normalized[position..].Trim());
                break;
            }

            var chunkEnd = position + chunkLength;
            var breakPoint = FindBestBreakPoint(normalized, position, chunkEnd, maxChunkSize);

            var chunk = normalized[position..breakPoint].Trim();

            if (chunk.Length > 0)
            {
                chunks.Add(chunk);
            }

            // Advance, subtracting overlap so the next chunk repeats some context.
            var advance = breakPoint - position - overlap;
            position += Math.Max(advance, 1); // Guard against infinite loop.
        }

        return chunks;
    }

    /// <summary>
    /// Finds the best position to break text at, preferring sentence boundaries,
    /// then whitespace, then a hard cut.
    /// </summary>
    private static int FindBestBreakPoint(string text, int chunkStart, int chunkEnd, int maxChunkSize)
    {
        // Look for a sentence ending in the last 20% of the chunk.
        var lookbackStart = chunkStart + (int)(maxChunkSize * 0.8);

        for (var i = chunkEnd - 1; i >= lookbackStart; i--)
        {
            if (IsSentenceEnding(text[i]) && i + 1 < text.Length && char.IsWhiteSpace(text[i + 1]))
            {
                return i + 1; // Break right after the sentence-ending punctuation.
            }
        }

        // Fall back to the nearest whitespace, scanning backward from the end.
        for (var i = chunkEnd - 1; i > chunkStart; i--)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                return i + 1;
            }
        }

        // No whitespace found at all — hard cut.
        return chunkEnd;
    }

    private static bool IsSentenceEnding(char c)
    {
        return Array.IndexOf(SentenceEndings, c) >= 0;
    }

    private static string NormalizeWhitespace(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        // Collapse all whitespace runs (including newlines) into single spaces.
        var sb = new System.Text.StringBuilder(text.Length);
        var previousWasWhitespace = false;

        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c))
            {
                if (!previousWasWhitespace)
                {
                    sb.Append(' ');
                    previousWasWhitespace = true;
                }
            }
            else
            {
                sb.Append(c);
                previousWasWhitespace = false;
            }
        }

        return sb.ToString().Trim();
    }
}
