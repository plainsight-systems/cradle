using ILGPU;
using ILGPU.Runtime;

namespace Cradle;

internal static class Program
{

    private static bool CheckResults(Matrix result, Matrix expected)
    {
        const float tolerance = 0.00001f;

        if (result.Rows != expected.Rows ||
            result.Columns != expected.Columns)
        {
            Console.Error.WriteLine(
                $"Expected {expected.Rows}x{expected.Columns}, " +
                $"got {result.Rows}x{result.Columns}.");
            return false;
        }

        for (int row = 0; row < expected.Rows; row++)
        {
            for (int column = 0; column < expected.Columns; column++)
            {
                var actualValue = result[row, column];
                var expectedValue = expected[row, column];

                if (!float.IsFinite(actualValue) ||
                    !float.IsFinite(expectedValue) ||
                    MathF.Abs(actualValue - expectedValue) > tolerance)
                {
                    Console.Error.WriteLine(
                        $"Element [{row}, {column}]: " +
                        $"expected {expectedValue}, got {actualValue}.");
                    return false;
                }
            }
        }

        return true;
    }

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


    private static bool RunSoftmaxRows(AcceleratorStream stream, Matrix input)
    {
        var expected = CpuOperations.SoftmaxRows(input);

        using var inputBuffer = stream.Allocate1D((float[])input);
        using var outputBuffer = stream.Allocate1D<float>(expected.Length);

        stream.Launch(
            new Index1D(input.Rows),
            index => Kernels.SoftmaxRows(index, input.Columns, inputBuffer.View, outputBuffer.View)
        );

        stream.Synchronize();

        var actual = Matrix.FromArray(input.Rows, input.Columns, outputBuffer.GetAsArray1D());

        if (!CheckResults(actual, expected))
        {
            return false;
        }

        Console.WriteLine($"Actual:   {string.Join(", ", actual)}");
        Console.WriteLine($"Expected: {string.Join(", ", expected)}");

        return true;

    }

    private static void Main()
    {
        try
        {
            using var gpu = GpuRuntime.Create();
            var accelerator = gpu.Accelerator;

            WriteSection("Selected GPU");
            Console.WriteLine($"GPU: {accelerator.Name} ({GpuRuntime.CompiledBackend})");

            var scores = Matrix.FromArray(2, 3,
            [
                1, 2, 3,
                0, 0, 0
            ]);

            var stream = accelerator.DefaultStream;

            WriteSection("Softmax Rows");

            if (!RunSoftmaxRows(stream, scores))
            {
                Environment.ExitCode = 1;
                return;
            }

            var largeScores = Matrix.FromArray(1, 3,
            [
                1000, 1001, 1002
            ]);

            WriteSection("Softmax Rows Large Scores");

            if (!RunSoftmaxRows(stream, largeScores))
            {
                Environment.ExitCode = 1;
                return;
            }

        }
        catch (InvalidOperationException e)
        {
            Console.Error.WriteLine(e.Message);
            Environment.ExitCode = 1;
        }
    }
}
