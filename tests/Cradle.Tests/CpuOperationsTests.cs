using Xunit;

namespace Cradle.Tests;

public class CpuOperationsTests
{
    [Fact]
    public void SoftmaxRowsPreservesProbabilitiesForLargeShiftedScores()
    {
        var scores = Matrix.FromArray(2, 3,
        [
            1, 2, 3,
            1000, 1001, 1002
        ]);

        var result = CpuOperations.SoftmaxRows(scores);
        float[] expected = [0.0900306f, 0.2447285f, 0.6652410f];

        // Adding the same amount to every score must preserve the probabilities.
        for (int row = 0; row < result.Rows; row++)
        {
            for (int column = 0; column < result.Columns; column++)
            {
                Assert.True(float.IsFinite(result[row, column]));
                Assert.InRange(
                    MathF.Abs(result[row, column] - expected[column]),
                    0f, 0.00001f);
            }
        }
    }

    [Fact]
    public void SoftmaxRowsNormalizesEachRowWithoutChangingInput()
    {
        var scores = Matrix.FromArray(2, 3,
        [
            1, 2, 3,
            0, 0, 0
        ]);
        var original = scores.ToArray();

        var result = CpuOperations.SoftmaxRows(scores);

        // Unequal scores favor the largest; equal scores share the probability equally.
        var expected = Matrix.FromArray(2, 3,
        [
            0.0900306f, 0.2447285f, 0.6652410f,
            1f / 3, 1f / 3, 1f / 3
        ]);

        Assert.Equal(2, result.Rows);
        Assert.Equal(3, result.Columns);
        for (int row = 0; row < result.Rows; row++)
        {
            for (int column = 0; column < result.Columns; column++)
            {
                Assert.InRange(
                    MathF.Abs(result[row, column] - expected[row, column]),
                    0f, 0.00001f);
            }

            Assert.InRange(result.GetRow(row).Sum(), 0.99999f, 1.00001f);
        }

        Assert.Equal(original, scores.ToArray());
    }
}
