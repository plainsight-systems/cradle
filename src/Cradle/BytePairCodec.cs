using System.Text;

namespace Cradle;

/// <summary>
/// A byte-level BPE codec with a vocabulary and merge rules learned from text.
/// Encoding and decoding leave the learned vocabulary and rules unchanged.
/// </summary>
public sealed class BytePairCodec
{
    private const int ByteTokenCount = 256;

    private readonly List<byte[]> _vocabulary;
    private readonly List<(int Left, int Right, int TokenId)> _mergeRules;

    private BytePairCodec(
        List<byte[]> vocabulary,
        List<(int Left, int Right, int TokenId)> mergeRules)
    {
        _vocabulary = vocabulary;
        _mergeRules = mergeRules;
    }

    public int VocabularySize => _vocabulary.Count;

    public static BytePairCodec Train(string text, int mergeCount)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfNegative(mergeCount);

        var tokens = Encoding.UTF8.GetBytes(text).Select(value => (int)value).ToArray();
        var vocabulary = Enumerable.Range(0, ByteTokenCount)
            .Select(value => new byte[] { (byte)value })
            .ToList();
        List<(int Left, int Right, int TokenId)> mergeRules = [];

        for (int i = 0; i < mergeCount; i++)
        {
            var pairCounts = CountPairs(tokens);
            var nextPair = SelectNextPair(pairCounts);

            if (nextPair is not { } pair)
            {
                break;
            }

            var newTokenId = RegisterMerge(pair, vocabulary, mergeRules);
            tokens = MergePair(tokens, pair, newTokenId);
        }

        return new BytePairCodec(vocabulary, mergeRules);
    }

    public int[] Encode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var tokens = Encoding.UTF8.GetBytes(text).Select(value => (int)value).ToArray();
        foreach (var (left, right, tokenId) in _mergeRules)
        {
            tokens = MergePair(tokens, (left, right), tokenId);
        }

        return tokens;
    }

    public string Decode(int[] tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        List<byte> decodeBytes = [];
        foreach (var token in tokens)
        {
            decodeBytes.AddRange(_vocabulary[token]);
        }

        // A token can hold only part of a character. Decode after joining all bytes.
        return Encoding.UTF8.GetString([.. decodeBytes]);
    }

    private static Dictionary<(int Left, int Right), int> CountPairs(int[] tokens)
    {
        var counts = new Dictionary<(int Left, int Right), int>();
        for (int i = 0; i < tokens.Length - 1; i++)
        {
            var pair = (tokens[i], tokens[i + 1]);
            counts.TryGetValue(pair, out int count);
            counts[pair] = count + 1;
        }

        return counts;
    }

    private static (int Left, int Right)? SelectNextPair(
        Dictionary<(int Left, int Right), int> counts)
    {
        if (counts.Count == 0)
        {
            return null;
        }

        return counts
            .OrderByDescending(entry => entry.Value)
            .ThenBy(entry => entry.Key.Left)
            .ThenBy(entry => entry.Key.Right)
            .First()
            .Key;
    }

    private static int RegisterMerge(
        (int Left, int Right) pair,
        List<byte[]> vocabulary,
        List<(int Left, int Right, int TokenId)> mergeRules)
    {
        var tokenId = vocabulary.Count;
        // Add combined bytes to vocabulary.
        var combinedBytes = vocabulary[pair.Left].Concat(vocabulary[pair.Right]).ToArray();
        vocabulary.Add(combinedBytes);
        // Register merge rule.
        var newPair = (pair.Left, pair.Right, tokenId);
        mergeRules.Add(newPair);

        return tokenId;
    }

    private static int[] MergePair(int[] tokens, (int Left, int Right) pair, int newTokenId)
    {
        List<int> mergedTokens = [];

        for (int i = 0; i < tokens.Length;)
        {
            if (i + 1 < tokens.Length && tokens[i] == pair.Left && tokens[i + 1] == pair.Right)
            {
                mergedTokens.Add(newTokenId);
                i += 2;
            }
            else
            {
                mergedTokens.Add(tokens[i]);
                i++;
            }
        }

        return [.. mergedTokens];
    }
}
