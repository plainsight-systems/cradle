+++
title = "Tokens in"
description = "Build a byte-level BPE codec, learn its vocabulary one pair at a time, and use it to encode fresh text and recover every character."
lesson = 5
date = 2026-12-10
draft = false
start_tag = "lesson-04"
end_tag = "lesson-05"
personal_slug = "cradle-05-tokens-in"
publish_assets = ["images/build-and-use.svg", "images/bytes-and-vocabulary.svg", "images/utf8-bit-layout.svg", "images/count-adjacent-pairs.svg", "images/register-merge.svg", "images/merge-cursor.svg", "images/four-merges.svg"]
tags = ["C#", "Tokenization", "Transformers"]
math = false
+++

In [Softmax](lesson:04), we got the GPU turning scores into probabilities without overflowing. We can multiply matrices and normalize rows, but all the inputs so far have been numbers we supplied ourselves. How does a sentence get into this thing?

The transformer works with a sequence of **tokens**, each identified by an integer. A token can represent a whole word, a piece of a word, punctuation, or even part of a character. Before we can look up the vectors that feed our matrix operations, we need to turn text into those IDs. We also need a way back, because a screen full of integers would make a rather disappointing conversation.

This time we'll build that path in both directions. I'll start with a sample small enough to follow by hand, then use the same code on a paragraph containing words and characters it has never seen.

## Why make tokens at all?

We could give every word its own number. That gets awkward when someone supplies a name, a spelling mistake, or a word missing from our list. We could go the other way and assign one token to every byte. That covers the text, but makes the model process a long sequence of tiny pieces.

I'd like to keep the byte coverage while giving frequently repeated pieces their own IDs. If `an` appears over and over, why carry two tokens for it every time? Give it one ID. If that new token often follows `b`, give `ban` an ID too. Less frequent text can still be assembled from smaller pieces.

That is the idea behind **byte-level Byte Pair Encoding**, or **BPE**: start with bytes, count adjacent token pairs, and repeatedly give the most frequent pair a token of its own. The [Hugging Face BPE explanation](https://huggingface.co/learn/llm-course/en/chapter6/5) describes the same distinction between learning merges and applying them. Here, we'll make every step visible in C#.

There are two jobs to keep separate. **Training builds the codec** from sample text: a vocabulary of byte sequences and an ordered list of merge rules. **Encoding uses the finished codec** on new text. It doesn't invent more tokens. Decoding uses the vocabulary to put the bytes back together.

![Training text goes through counting, selecting, registering and replacing pairs to build a vocabulary and ordered rules. Fresh text uses the fixed rules to become token IDs; the vocabulary turns those IDs back into bytes and text. Only the training side grows the codec.](images/build-and-use.svg)

Training here means learning the tokenizer's vocabulary, not training a transformer. When we load a real model, we'll use the vocabulary and IDs it was trained with. Today's small codec gives us a way to understand that machinery before loading somebody else's files.

## Pick up the cradle

Start from `lesson-04` with a clean working tree:

```sh
git switch -c work/lesson-05 lesson-04
dotnet run --project src/Cradle
```

Both softmax examples should still match their CPU reference, including the large scores. Keep the dependency pin and any backend override you have been using.

Now clear the contents of `Main`'s `try` block. Keep its `catch` and `WriteSection`. Remove the `RunSoftmaxRows` and `CheckResults` helpers from `Program.cs`, and replace that file's ILGPU imports with `using System.Text;`. Leave `GpuRuntime`, `Matrix`, `CpuOperations`, `Kernels`, and their tests in place. They'll be waiting when we get back to the model's arithmetic.

This byte-processing code runs on the CPU. There is no GPU calculation to dispatch in this installment.

One existing test assumes every application has a kernel launch: `GeneratedKernelsMatchTheBackendRecordedForDeviceSelection` in `KernelBuildTests.cs`. Remove its `Assert.NotEmpty(kernels);` line and put this comment there instead:

```csharp
// CPU-only demonstrations may have no launch sites. check_kernel_setup.py
// separately requires a generated kernel to verify the compiler wiring.
```

Keep the rest of that test. It still checks the backend of any kernels the application generates. The shared build checks already use a separate program that must generate a kernel, so compiler wiring remains checked even when `Main` is working on text.

## Start with bytes

Put this in the empty `try` block:

```csharp
WriteSection("Text as tokens");
const string sample = "banana bandana banana";
var bytes = Encoding.UTF8.GetBytes(sample);
var tokens = bytes.Select(value => (int)value).ToArray();

Console.WriteLine($"Text: {sample}");
Console.WriteLine($"Token IDs: {string.Join(", ", tokens)}");
```

Run it with `dotnet run --project src/Cradle`. You should get 21 IDs:

```text
98, 97, 110, 97, 110, 97, 32, 98, 97, 110, 100, 97, 110, 97, 32, 98, 97, 110, 97, 110, 97
```

At this starting point the IDs equal the byte values: `98` is `b`, `97` is `a`, `110` is `n`, and `32` is a space. We use `int` for IDs because our new tokens will soon need numbers above 255. The bytes themselves remain bytes.

## A vocabulary entry is a byte sequence

Where did `97` come from? And what happens when the text contains something outside our handful of English letters? Let's follow `a` and `é` all the way down to the bits before we build the vocabulary.

Unicode assigns characters numbers called **code points**. Lowercase `a` is `U+0061`, which is hexadecimal for 97. The accented `é` we're using is `U+00E9`, or 233. Those numbers identify the characters. An **encoding** specifies how to store them. UTF-8 stores a code point in one to four bytes, depending on its value. [The Unicode encoding FAQ](https://www.unicode.org/faq/utf_bom.html) describes that distinction.

Start with `a`. ASCII assigned it the number 97, and Unicode preserves that assignment. In binary, 97 is `1100001`. UTF-8 stores the ASCII range, 0 through 127, in a single byte with a leading zero:

```text
Character number:    1100001     = 97
UTF-8 byte:         01100001     = 97
                    ↑
                    0 means this byte stands alone
```

That is why our banana example looks like a list of ASCII values. Every character in it takes this one-byte path.

Now try `é`. Its number, 233, fits in eight bits, but UTF-8 reserves the one-byte form for seven-bit values. The other leading-bit patterns tell the decoder how to assemble a longer sequence. For 233, the layout is `110xxxxx 10xxxxxx`: `110` starts a two-byte sequence, and `10` marks its continuation byte. The `x` positions carry the character number. These layouts are specified in [UTF-8's encoding rules](https://www.rfc-editor.org/rfc/rfc3629.html#section-3).

There are eleven available positions: five in the first byte and six in the second. Write 233 in binary, pad it on the left to eleven bits, then split it into those two groups:

```text
233 in binary:      11101001
Pad to eleven:   00011101001
Split 5 + 6:     00011 101001
```

Put `110` before the first group and `10` before the second:

![Encoding é starts with code point 233, binary 11101001. Padding to eleven bits and splitting into five and six gives 00011 and 101001. Prefix 110 plus 00011 produces 11000011, decimal 195; prefix 10 plus 101001 produces 10101001, decimal 169. Gold marks the UTF-8 prefixes and teal marks the bits of the character number.](images/utf8-bit-layout.svg)

There's our `[195, 169]`. Neither value is 233 because each byte carries a prefix as well as part of the number. To decode, recognize the prefixes, remove them, and join the remaining bits: `00011` followed by `101001` gives `00011101001`, or 233. That identifies `é` again.

Try changing `sample` to `"aé"` and run the code we already have. It should print `97, 195, 169`. `Encoding.UTF8.GetBytes` performs the packing we just worked through. Later, `GetString` will unpack it. Restore the banana sample after checking the output.

Now follow those bytes into the next line of our program: `bytes.Select(value => (int)value)`. Converting each byte to an integer leaves its value unchanged, so `aé` becomes token IDs `[97, 195, 169]`. We've given each byte its own token. To get the text back, each ID needs to lead us to the byte it represents. That lookup is the start of our vocabulary: entry 97 holds `[97]`, entry 195 holds `[195]`, and entry 169 holds `[169]`.

![The ASCII character a becomes UTF-8 byte 97 and initial token ID 97. The accented character é becomes bytes 195 and 169 and two initial token IDs. Vocabulary indexes 195 and 169 contain separate single-byte arrays; decoding joins their bytes to recover é.](images/bytes-and-vocabulary.svg)

Follow tokens 195 and 169 back through that lookup. We recover the same two bytes we just constructed: `11000011 10101001`. Together they carry the number 233, and we know how to unpack it into `é`. Separately, the first is waiting for a continuation and the second is missing its start. Our decoder must therefore collect the bytes from the token entries before interpreting them as text.

We can set up that lookup for every possible byte now. Eight bits have 256 possible values, so the vocabulary starts with 256 entries, numbered 0 through 255. These entries cover the bytes used to spell out characters, including characters that need several bytes like our `é`.

A learned token can hold more bytes: `[97, 110]` for `an`, for example. Its ID will be a new vocabulary index, 256 or higher. That ID tells us where to look; the stored array tells us which bytes to recover. This also lets a token hold a word fragment or only part of a character. Merging works on neighboring tokens without needing to recognize letters.

Use a `List<byte[]>` so the list index is the ID and each entry can hold as many bytes as its piece needs. After the text-to-token conversion, add:

```csharp
var vocabulary = Enumerable.Range(0, 256)
    .Select(value => new byte[] { (byte)value })
    .ToList();

List<(int Left, int Right, int TokenId)> mergeRules = [];
```

`Range(0, 256)` supplies the 256 integers from 0 through 255. For each one, `new byte[] { (byte)value }` creates a separate one-byte array. `ToList` collects those arrays in order, so `vocabulary[97]` contains `[97]`. Later we'll append longer arrays without changing those starting entries.

We include all 256 values even though most never occur in the banana sample. When fresh text supplies a byte we haven't seen, its entry is already there. The rule list starts empty; each learned rule will record a left ID, a right ID, and the new ID that replaces them.

We can now keep the two structures straight: the token sequence records which pieces occur in our text, in order. The vocabulary holds the bytes for each piece. Training will shorten the first by adding entries to the second.

## Count the neighbors

Let's find a piece worth joining. Add `CountPairs` as a static method in `Program`, above `Main`:

```csharp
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
```

The cursor moves one position at a time. At position zero it counts `b,a`; at position one it counts `a,n`; at position two it counts `n,a`. Those pairs overlap because we're counting every neighboring pair, not replacing anything yet.

![Three successive windows over banana select b,a, then a,n, then n,a. Each window advances one position, reusing the shared neighbor. Across banana bandana banana, a,n occurs six times and n,a occurs five times.](images/count-adjacent-pairs.svg)

`TryGetValue` gives us the old count, or zero when the pair is absent. Assigning `count + 1` handles both cases. The loop stops at `tokens.Length - 1` because reading a pair needs a next token. Its last valid starting index is `Length - 2`.

Below the initialization in `Main`, add:

```csharp
WriteSection("Adjacent pairs");
var pairCounts = CountPairs(tokens);
foreach (var (countedPair, count) in pairCounts)
{
    Console.WriteLine($"({countedPair.Left}, {countedPair.Right}): {count}");
}
```

Run it. `(97, 110)` should appear six times and `(110, 97)` five times. The counts should add up to 20: a sequence of 21 tokens has 20 adjacent pairs. If you get 19, check that loop boundary before moving on.

## Pick the next pair

Now choose the pair with the highest count. Ties need a consistent answer too, so I'll choose the lowest left ID, then the lowest right ID. That keeps dictionary iteration order out of the decision.

```csharp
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
```

I like the LINQ version here because it reads in exactly that order. The explicit loop in `CountPairs` shows the walk through neighbors; this ordering shows the selection rule. There is no prize for using one style everywhere.

Add this after the pair counts:

```csharp
WriteSection("Next pair");
var nextPair = SelectNextPair(pairCounts);
if (nextPair is { } pair)
{
    Console.WriteLine($"Selected pair: ({pair.Left}, {pair.Right}), count: {pairCounts[pair]}");
}
```

The winner is `(97, 110)`, or `a,n`, with six occurrences. The nullable return handles an empty dictionary: fewer than two tokens gives us no pair to choose.

## Register what the new token means

Before replacing `a,n` with an ID, we need to record what that ID means. The next available index in the vocabulary is 256. Its byte sequence will be `[97, 110]`, and the first rule will be `(97, 110) → 256`.

![Registering a,n takes vocabulary[97] containing byte 97 and vocabulary[110] containing byte 110, concatenates them into vocabulary[256] containing 97,110, and appends the ordered rule (97,110) to 256. A later b plus an merge concatenates one byte and two bytes to represent ban.](images/register-merge.svg)

Add this method to `Program`:

```csharp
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
```

`Concat` appends the right-hand bytes after the left-hand bytes; it doesn't add their numeric values. `ToArray` stores the combined sequence. That works whether the operands each contain one byte or several. Later, `[98]` followed by `[97, 110]` will give us `[98, 97, 110]`, the bytes for `ban`.

Inside the successful `if` in `Main`, after the selected-pair display, add:

```csharp
WriteSection("New token");
var newTokenId = RegisterMerge(pair, vocabulary, mergeRules);
Console.WriteLine($"Merge: ({pair.Left}, {pair.Right}) -> {newTokenId}");
Console.WriteLine($"Vocabulary[{newTokenId}]: [{string.Join(", ", vocabulary[newTokenId])}]");
Console.WriteLine($"Text: {Encoding.UTF8.GetString(vocabulary[newTokenId])}");
```

You should see token 256, bytes `[97, 110]`, and text `an`. Printing a token as text is useful for this ASCII example. A token holding only part of `é` would not decode correctly by itself, so the byte display is the one to trust for arbitrary entries.

Notice that the sample's token sequence has not changed. Registration describes a new piece; the next method puts that piece to work.

## Replace the pair

`MergePair` takes the sequence, the selected pair, and its replacement ID. It knows nothing about counting or learning a vocabulary:

```csharp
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
```

On a match, append one new ID and advance by two positions. Otherwise, copy the current token and advance by one. The increment lives inside the branches because those two cases consume different amounts of input.

Follow the first `banana` through the loop:

![A cursor walks banana: copy b at index 0 and advance one; replace a,n at indexes 1 and 2 with 256 and advance two; replace indexes 3 and 4 with 256 and advance two; copy the final a at index 5. Output is 98,256,256,97. A separate aaa example shows that two counted a,a pairs yield only one replacement plus a remaining a.](images/merge-cursor.svg)

The bounds check comes first. If the cursor reaches a lone final token, the condition fails before reading past the array, and the copy branch preserves that token.

Counting can overlap; replacement cannot. In `aaa`, there are two adjacent `a,a` pairs, but the first replacement consumes two of the three tokens. The result is `[aa][a]`. Reusing the middle `a` would turn three input characters into four when decoded. We'll keep that example as a test when we extract the codec.

Still inside the successful `if` in `Main`, add:

```csharp
WriteSection("Merged tokens");
Console.WriteLine($"Old token IDs: {string.Join(", ", tokens)}");
tokens = MergePair(tokens, pair, newTokenId);
Console.WriteLine($"New token IDs: {string.Join(", ", tokens)}");
```

Run it again. Six replacements take the sample from 21 tokens to 15:

```text
98, 256, 256, 97, 32, 98, 256, 100, 256, 97, 32, 98, 256, 256, 97
```

There we go. `256` is doing real work now. It represents the two bytes we stored, and every other token keeps its old meaning.

## Get the sentence back

Let's check that we can recover the text before doing more merges. After the `if` block, still inside `try`, add:

```csharp
WriteSection("Decode tokens");
List<byte> decodeBytes = [];
foreach (var token in tokens)
{
    decodeBytes.AddRange(vocabulary[token]);
}

var decodedText = Encoding.UTF8.GetString([.. decodeBytes]);
Console.WriteLine($"Decoded text: {decodedText}");
Console.WriteLine($"Round trip matches: {decodedText == sample}");
```

Each token contributes its entire byte array through `AddRange`. The collection expression `[.. decodeBytes]` makes the byte array passed to `GetString`. Only after collecting every byte do we interpret them as UTF-8.

The result should be `banana bandana banana`, followed by `True`. Try following token 256 backward: the lookup expands it into `97, 110`, so those two letters return exactly where they belonged. There is no need to reverse the merge rules. The vocabulary already holds the complete bytes for each token.

## Let it learn more than one piece

We have one complete training step. Now repeat it.

This changes the shape of `Main`, so let's be explicit about what moves. Keep the sample, initial tokens, vocabulary, and empty rule list **before** the loop. Put counting, selection, registration, replacement, and their displays **inside** it. Keep the decode block **after** it.

Replace everything from `WriteSection("Adjacent pairs")` through the end of the old successful-pair `if` with:

```csharp
const int mergeCount = 4;
for (int i = 0; i < mergeCount; i++)
{
    WriteSection($"Merge {i + 1}");
    var pairCounts = CountPairs(tokens);
    foreach (var (pair, count) in pairCounts)
    {
        Console.WriteLine($"({pair.Left}, {pair.Right}): {count}");
    }

    var nextPair = SelectNextPair(pairCounts);
    if (nextPair is not { } selectedPair)
    {
        break;
    }

    Console.WriteLine(
        $"Selected pair: ({selectedPair.Left}, {selectedPair.Right}), " +
        $"count: {pairCounts[selectedPair]}");
    var newTokenId = RegisterMerge(selectedPair, vocabulary, mergeRules);
    Console.WriteLine($"New token {newTokenId}: {Encoding.UTF8.GetString(vocabulary[newTokenId])}");
    Console.WriteLine($"Old token IDs: {string.Join(", ", tokens)}");
    tokens = MergePair(tokens, selectedPair, newTokenId);
    Console.WriteLine($"New token IDs: {string.Join(", ", tokens)}");
}
```

The early `break` replaces the old `if` wrapper: no pair means there is nothing left to merge. Otherwise, the returned sequence becomes the input for the next count. Don't recreate the vocabulary or rules inside the loop; each step builds on the preceding ones.

![Four rounds on banana bandana banana learn an as 256, ban as 257, ana as 258, and space followed by ban as 259. Token counts shrink from 21 to 15, 12, 9 and finally 7. Boxes show the resulting pieces after each round.](images/four-merges.svg)

The second round has a tie: `b,an` and `an,a` each appear three times. `b` has ID 98 and `an` has ID 256, so our lower-left-ID rule chooses `b,an`. The fourth round also ties; space has ID 32, so `space,ban` wins. That's why token 259 includes a leading space. The final IDs are:

```text
257, 258, 259, 100, 258, 259, 258
```

Decoding should still print `True`. We now have seven tokens carrying the original 21 bytes.

I haven't split the sample into words before counting. Spaces and punctuation participate like any other bytes, and a learned piece can cross a word boundary. That keeps this first implementation focused on the merge algorithm. Text-splitting rules will matter when we match a model's tokenizer in the next installment.

## Encode something it didn't train on

The shortened training sequence helped us learn the rules. Now set it aside and use the finished codec on fresh input. Encoding starts from bytes again and applies the learned rules in their original order:

```csharp
private static int[] Encode(
    string text, List<(int Left, int Right, int TokenId)> mergeRules)
{
    ArgumentNullException.ThrowIfNull(text);

    var tokens = Encoding.UTF8.GetBytes(text).Select(value => (int)value).ToArray();
    foreach (var (left, right, tokenId) in mergeRules)
    {
        tokens = MergePair(tokens, (left, right), tokenId);
    }

    return tokens;
}
```

Keep the same `MergePair` helper. During training it updated the sequence whose neighbors we counted. Here it applies an existing rule. There is no call to `CountPairs`, `SelectNextPair`, or `RegisterMerge` in `Encode`.

Replace the decode section after the training loop with:

```csharp
WriteSection("Encode and decode fresh text");
const string input = "bandana";
var encodedTokens = Encode(input, mergeRules);
Console.WriteLine($"Encoded token IDs: {string.Join(", ", encodedTokens)}");

List<byte> decodeBytes = [];
foreach (var token in encodedTokens)
{
    decodeBytes.AddRange(vocabulary[token]);
}

var decodedText = Encoding.UTF8.GetString([.. decodeBytes]);
Console.WriteLine($"Decoded text: {decodedText}");
Console.WriteLine($"Input text: {input}");
Console.WriteLine($"Round trip matches: {decodedText == input}");
```

The first rule joins both occurrences of `an`. The second joins the initial `b` with `an`, and the third joins the remaining `an` with the final `a`. The fourth rule needs a space before `ban`, so it has nothing to do here. You should get `[257, 100, 258]`, which decodes to `bandana`.

The order matters. A rule that uses token 256 must run after the rule that creates 256. We preserve the complete learned order, including the priority between rules that compete for overlapping pieces.

Now try `café` as the input. Most of it stays as single-byte tokens, including the two bytes of `é`, but decoding should still match. Training taught the codec shorter representations for some sequences; the initial byte vocabulary already gave it the coverage for this one.

## Give the codec a home

`Main` has shown us the moving parts. Let's put them behind the operation we actually want to call: train a codec, encode text, decode IDs.

Create `BytePairCodec.cs` in `src/Cradle`, using the same `Cradle` namespace. Start with this class shell:

```csharp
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
}
```

Move `CountPairs`, `SelectNextPair`, `RegisterMerge`, and `MergePair` from `Program` into this class unchanged. They stay private static helpers. Add the factory below the `VocabularySize` property:

```csharp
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
```

The loop is the one we just wrote, with its console output removed. `Train` does the work explicitly; the private constructor only stores the completed vocabulary and rules. The null and negative-count guards reject invalid arguments before building anything. Zero merges is allowed: it leaves us with the initial byte vocabulary.

Move `Encode` from `Program` too, replacing it with this instance method:

```csharp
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
```

It reads the rules stored by the factory. Those lists stay private so callers can use the codec without changing the meaning of its token IDs.

`Main` still contains the old training loop and refers to methods we just moved. To keep the executable building during this extraction, replace the contents of its `try` block with this small use of the new class:

```csharp
var codec = BytePairCodec.Train("banana bandana banana", mergeCount: 4);
var encodedTokens = codec.Encode("bandana");
Console.WriteLine($"Encoded token IDs: {string.Join(", ", encodedTokens)}");
```

Keep `WriteSection` and the `catch`. The detailed output has done its job; the exact-token tests now preserve those answers.

Before adding `Decode`, check that the extraction still produces the IDs we worked out. Create `BytePairCodecTests.cs` under `tests/Cradle.Tests`:

```csharp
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
        Assert.Equal(
            new int[] { 257, 258, 259, 100, 258, 259, 258 },
            codec.Encode("banana bandana banana"));
    }
}
```

Run it:

```sh
dotnet test tests/Cradle.Tests/Cradle.Tests.csproj --filter FullyQualifiedName~BytePairCodecTests
```

That first test should pass. A round trip alone would also pass if encoding left every byte untouched. The exact IDs check that we really learned and applied the four merges, including the tie decisions.

Now add our overlapping-pair check inside the same test class:

```csharp
[Fact]
public void MergingConsumesPairsWithoutReusingTokens()
{
    var codec = BytePairCodec.Train("aaa", mergeCount: 1);

    // "aa" is counted twice in "aaa", but replacing it consumes both characters.
    Assert.Equal(new int[] { 256, 97 }, codec.Encode("aaa"));
    Assert.Equal(new int[] { 256, 256, 97 }, codec.Encode("aaaaa"));
}
```

Run the command again; both tests should pass. The extra `a` in each input forces the final copy path as well as the two-position advance. If a replacement accidentally reuses a token, this example catches it without a paragraph of output to inspect.

## Decode through the codec

Move the byte-reconstruction loop into the class as `Decode`:

```csharp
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
```

Add this assertion to `LearnedRulesProduceKnownTokenIds`, immediately after its `bandana` encoding assertion:

```csharp
Assert.Equal("bandana", codec.Decode([257, 100, 258]));
```

Now check the byte boundary we discussed earlier. Add this third test:

```csharp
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
```

The `é` assertions are deliberately explicit. Neither byte was in the training sample, and neither is a complete UTF-8 character by itself. If we decode each token separately and join the resulting strings, this test fails. Collecting bytes first recovers the character.

The longer input also includes an emoji and unfamiliar words. The vocabulary remains at 260 entries, and the original `bandana` encoding remains the same after encoding fresh text. The codec is being used, not retrained.

Run the focused tests again; all three should pass. Then run the complete suite:

```sh
dotnet test Cradle.slnx -c Release --no-restore
```

There should be 21 passing cases, including the earlier matrix and softmax tests. We have a reusable codec, and its tests distinguish correct merging from merely being able to print the input again.

## Give it a paragraph

Four merges on three words showed us the mechanism. Let's give the same implementation more text to work with.

In `Program`, add a named error message next to `WriteSection`:

```csharp
private const string RoundTripMismatch = "Decoded text does not match the input.";
```

Keep `using System.Text;` for the byte count. Replace `Main` with:

```csharp
private static void Main()
{
    try
    {
        const string trainingText =
            "The cat sat by the window. The cat watched the birds in the garden. " +
            "The birds sang in the morning, and the cat listened. " +
            "In the evening, the cat returned to the window and watched the garden again.";
        const int mergeCount = 40;

        WriteSection("Train the codec");
        Console.WriteLine($"Training text: {trainingText}");
        var codec = BytePairCodec.Train(trainingText, mergeCount);
        Console.WriteLine($"Vocabulary size: {codec.VocabularySize}");

        WriteSection("Encode and decode fresh text");
        const string input =
            "The cat watched a butterfly in the garden. " +
            "At the café, a musician played while the birds sang. 🐈";
        Console.WriteLine($"Input text: {input}");

        var encodedTokens = codec.Encode(input);
        Console.WriteLine($"UTF-8 byte count: {Encoding.UTF8.GetByteCount(input)}");
        Console.WriteLine($"Encoded token count: {encodedTokens.Length}");
        Console.WriteLine($"Encoded token IDs: {string.Join(", ", encodedTokens)}");

        var decodedText = codec.Decode(encodedTokens);
        Console.WriteLine($"Decoded text: {decodedText}");
        Console.WriteLine($"Round trip matches: {decodedText == input}");
        if (decodedText != input)
        {
            throw new InvalidOperationException(RoundTripMismatch);
        }
    }
    catch (InvalidOperationException e)
    {
        Console.Error.WriteLine(e.Message);
        Environment.ExitCode = 1;
    }
}
```

Run the program. With these inputs, it learns 40 merges and has 296 vocabulary entries. The fresh paragraph uses **61 tokens for 101 UTF-8 bytes**, and the round-trip comparison prints `True`.

That is a shorter sequence for the model to process. It is not a claim that our `int[]` takes less memory than the byte array: each `int` occupies four bytes. What matters here is how many positions the transformer will need to work through.

Change the fresh text. Add a name, a different language, or another emoji. The token count will vary depending on how many learned pieces match, but valid Unicode text should still come back intact. Then change the training paragraph or `mergeCount` and see how the resulting token sequence changes. Each call to `Train` builds a new codec; one codec's IDs belong to its own vocabulary.

## Where the words go next

We can now build a vocabulary, encode text it never saw during training, and recover the original bytes. The methods we've written will stay with the cradle. The training loop let us see how the pieces are learned; encoding and decoding are the operations we'll use when running inference.

There is one constraint before we feed a real model: its token IDs already mean particular entries in its learned tables. Our token 257 means `ban`; handing that number to a model with a different vocabulary would look up something else entirely.

Next time we'll load an existing tokenizer's vocabulary and merge rules, add its text-splitting and special-token handling, and check that our encoder produces the expected IDs. Then those integers will be ready to fetch the vectors our GPU kernels have been waiting for.
