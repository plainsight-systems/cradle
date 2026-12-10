using Xunit;

namespace Cradle.Tests;

public class BytePairCodecTests
{
    [Fact]
    public void LearnedRulesProduceKnownTokenIds()
    {
        var codec = BytePairCodec.Train("banana bandana banana", mergeCount: 4);

        // Learned tokens: an, ban, ana, and a leading space followed by ban.
        Assert.Equal(260, codec.VocabularySize);
        Assert.Equal(new int[] { 257, 100, 258 }, codec.Encode("bandana"));
        Assert.Equal("bandana", codec.Decode([257, 100, 258]));
        Assert.Equal(
            new int[] { 257, 258, 259, 100, 258, 259, 258 },
            codec.Encode("banana bandana banana"));
    }

    [Fact]
    public void MergingConsumesPairsWithoutReusingTokens()
    {
        var codec = BytePairCodec.Train("aaa", mergeCount: 1);

        // "aa" is counted twice in "aaa", but replacing it consumes both characters.
        Assert.Equal(new int[] { 256, 97 }, codec.Encode("aaa"));
        Assert.Equal(new int[] { 256, 256, 97 }, codec.Encode("aaaaa"));
    }

    [Fact]
    public void FreshUnicodeTextRoundTripsWithoutGrowingVocabulary()
    {
        var codec = BytePairCodec.Train("banana bandana banana", mergeCount: 4);
        const string input = "A bandana at the café 🐈.";

        // Neither byte of é appeared in training, but both are in the initial vocabulary.
        Assert.Equal(new int[] { 195, 169 }, codec.Encode("é"));
        Assert.Equal("é", codec.Decode([195, 169]));

        var tokens = codec.Encode(input);
        Assert.Equal(input, codec.Decode(tokens));
        Assert.Equal(260, codec.VocabularySize);
        Assert.Equal(new int[] { 257, 100, 258 }, codec.Encode("bandana"));
    }
}
