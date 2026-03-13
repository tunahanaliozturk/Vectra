using FluentAssertions;
using Vectra.Infrastructure.Text;

namespace Vectra.Tests.Unit.Infrastructure;

public sealed class TextChunkerTests
{
    // -------------------------------------------------------------------------
    // Null / empty input
    // -------------------------------------------------------------------------

    [Fact]
    public void ChunkText_NullText_ThrowsArgumentNullException()
    {
        var act = () => TextChunker.ChunkText(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ChunkText_EmptyString_ReturnsEmptyList()
    {
        var result = TextChunker.ChunkText(string.Empty);

        result.Should().BeEmpty();
    }

    [Fact]
    public void ChunkText_WhiteSpaceOnly_ReturnsEmptyList()
    {
        var result = TextChunker.ChunkText("   \t\n  ");

        result.Should().BeEmpty();
    }

    // -------------------------------------------------------------------------
    // Single-chunk cases
    // -------------------------------------------------------------------------

    [Fact]
    public void ChunkText_ShortText_ReturnsSingleChunk()
    {
        const string text = "Hello world.";

        var result = TextChunker.ChunkText(text, maxChunkSize: 500, overlap: 50);

        result.Should().ContainSingle()
              .Which.Should().Be("Hello world.");
    }

    [Fact]
    public void ChunkText_TextEqualToMaxChunkSize_ReturnsSingleChunk()
    {
        var text = new string('a', 500);

        var result = TextChunker.ChunkText(text, maxChunkSize: 500, overlap: 50);

        result.Should().ContainSingle();
    }

    [Fact]
    public void ChunkText_TextOneLongerThanMaxChunkSize_ReturnsMoreThanOneChunk()
    {
        // Exactly one character over the limit should trigger chunking.
        var text = new string('a', 501);

        var result = TextChunker.ChunkText(text, maxChunkSize: 500, overlap: 50);

        result.Should().HaveCountGreaterThan(1);
    }

    // -------------------------------------------------------------------------
    // Multi-chunk cases
    // -------------------------------------------------------------------------

    [Fact]
    public void ChunkText_LongText_ReturnsMultipleChunks()
    {
        // Build a text clearly longer than one chunk window.
        var text = string.Join(" ", Enumerable.Repeat("word", 200));

        var result = TextChunker.ChunkText(text, maxChunkSize: 100, overlap: 10);

        result.Should().HaveCountGreaterThan(1);
    }

    [Fact]
    public void ChunkText_AllChunks_DoNotExceedMaxChunkSize()
    {
        var text = string.Join(" ", Enumerable.Repeat("word", 300));

        var result = TextChunker.ChunkText(text, maxChunkSize: 80, overlap: 10);

        foreach (var chunk in result)
        {
            chunk.Length.Should().BeLessThanOrEqualTo(80,
                because: $"chunk '{chunk[..Math.Min(20, chunk.Length)]}...' exceeds maxChunkSize");
        }
    }

    [Fact]
    public void ChunkText_NoChunk_IsEmpty()
    {
        var text = string.Join(" ", Enumerable.Repeat("word", 300));

        var result = TextChunker.ChunkText(text, maxChunkSize: 80, overlap: 10);

        result.Should().AllSatisfy(chunk => chunk.Should().NotBeEmpty());
    }

    // -------------------------------------------------------------------------
    // Overlap
    // -------------------------------------------------------------------------

    [Fact]
    public void ChunkText_WithOverlap_ConsecutiveChunksShareContext()
    {
        // Use plain repeated words with no sentence endings to ensure hard cuts
        // and easy overlap verification.
        var words = Enumerable.Range(1, 30).Select(i => $"W{i:00}").ToList();
        var text = string.Join(" ", words); // "W01 W02 ... W30"

        // Small chunk size and overlap to trigger multiple chunks.
        var result = TextChunker.ChunkText(text, maxChunkSize: 30, overlap: 6);

        result.Should().HaveCountGreaterThan(1,
            because: "the text is intentionally longer than maxChunkSize");

        // The end of chunk N and the beginning of chunk N+1 should share at least
        // one common word — confirming the overlap window is applied.
        for (var i = 0; i < result.Count - 1; i++)
        {
            var endOfCurrent = result[i].Split(' ').TakeLast(3).ToHashSet();
            var startOfNext = result[i + 1].Split(' ').Take(3).ToHashSet();

            endOfCurrent.Overlaps(startOfNext).Should().BeTrue(
                because: $"chunk {i} and chunk {i + 1} should share overlapping words");
        }
    }

    [Fact]
    public void ChunkText_ZeroOverlap_IsValid()
    {
        var text = string.Join(" ", Enumerable.Repeat("word", 200));

        var result = TextChunker.ChunkText(text, maxChunkSize: 50, overlap: 0);

        result.Should().HaveCountGreaterThan(1);
    }

    // -------------------------------------------------------------------------
    // Sentence boundary preference
    // -------------------------------------------------------------------------

    [Fact]
    public void ChunkText_SentenceBoundary_PreferredOverHardCut()
    {
        // Construct a string where a sentence ends just inside the last 20% of the
        // chunk window, so the splitter should break there.
        // maxChunkSize=50, 20% lookback starts at position 40.
        // Put "." at position ~44 so the splitter can find it.
        var text = new string('a', 40) + "abc. " + new string('b', 60);

        var result = TextChunker.ChunkText(text, maxChunkSize: 50, overlap: 0);

        // The first chunk must end right after the sentence-ending period.
        result[0].Should().EndWith(".");
    }

    [Fact]
    public void ChunkText_MultipleShortSentences_ProducesChunksEndingWithSentences()
    {
        // A text made up entirely of short sentences, all fitting in one chunk.
        const string text = "First sentence. Second sentence. Third sentence.";

        var result = TextChunker.ChunkText(text, maxChunkSize: 500, overlap: 50);

        result.Should().ContainSingle();
        result[0].Should().Be("First sentence. Second sentence. Third sentence.");
    }

    // -------------------------------------------------------------------------
    // Whitespace normalization
    // -------------------------------------------------------------------------

    [Fact]
    public void ChunkText_CollapseMultipleSpaces_IntoSingleSpace()
    {
        const string text = "hello   world";

        var result = TextChunker.ChunkText(text, maxChunkSize: 500, overlap: 50);

        result[0].Should().Be("hello world");
    }

    [Fact]
    public void ChunkText_NewlinesAndTabs_CollapsedToSpace()
    {
        const string text = "line one\nline two\ttab here";

        var result = TextChunker.ChunkText(text, maxChunkSize: 500, overlap: 50);

        result[0].Should().Be("line one line two tab here");
    }

    [Fact]
    public void ChunkText_LeadingAndTrailingWhitespace_IsTrimmed()
    {
        const string text = "   trimmed content   ";

        var result = TextChunker.ChunkText(text, maxChunkSize: 500, overlap: 50);

        result[0].Should().Be("trimmed content");
    }

    // -------------------------------------------------------------------------
    // Argument validation
    // -------------------------------------------------------------------------

    [Fact]
    public void ChunkText_MaxChunkSizeZero_ThrowsArgumentOutOfRangeException()
    {
        var act = () => TextChunker.ChunkText("some text", maxChunkSize: 0);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("maxChunkSize");
    }

    [Fact]
    public void ChunkText_MaxChunkSizeNegative_ThrowsArgumentOutOfRangeException()
    {
        var act = () => TextChunker.ChunkText("some text", maxChunkSize: -1);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("maxChunkSize");
    }

    [Fact]
    public void ChunkText_NegativeOverlap_ThrowsArgumentOutOfRangeException()
    {
        var act = () => TextChunker.ChunkText("some text", maxChunkSize: 100, overlap: -1);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("overlap");
    }

    [Fact]
    public void ChunkText_OverlapEqualToMaxChunkSize_ThrowsArgumentOutOfRangeException()
    {
        var act = () => TextChunker.ChunkText("some text", maxChunkSize: 50, overlap: 50);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("overlap");
    }

    [Fact]
    public void ChunkText_OverlapGreaterThanMaxChunkSize_ThrowsArgumentOutOfRangeException()
    {
        var act = () => TextChunker.ChunkText("some text", maxChunkSize: 50, overlap: 60);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("overlap");
    }

    // -------------------------------------------------------------------------
    // Default parameter smoke test
    // -------------------------------------------------------------------------

    [Fact]
    public void ChunkText_DefaultParameters_DoesNotThrow()
    {
        var text = string.Join(" ", Enumerable.Repeat("word", 500));

        var act = () => TextChunker.ChunkText(text);

        act.Should().NotThrow();
    }
}
