using System.Text;

namespace Cradle;

internal static class Program
{
    private const string RoundTripMismatch = "Decoded text does not match the input.";

    private static void WriteSection(string title)
    {
        Console.WriteLine();
        if (Console.IsOutputRedirected)
        {
            Console.WriteLine($"--- {title} ---");
        }
        else
        {
            var previousColor = Console.ForegroundColor;
            try
            {
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine($"--- {title} ---");
            }
            finally
            {
                Console.ForegroundColor = previousColor;
            }
        }
        Console.WriteLine();
    }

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
}
