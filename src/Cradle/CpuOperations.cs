
namespace Cradle;

public static class CpuOperations
{
    public static Matrix SoftmaxRows(Matrix scores)
    {
        ArgumentNullException.ThrowIfNull(scores);
        var probabilities = new float[scores.Length];

        // Return a new matrix; normalize each row independently.
        for(var i = 0; i < scores.Rows; i++)
        {
            var row = scores.GetRow(i);
            var maximum = row.Max();
            var values = row.Select(value => MathF.Exp(value - maximum)).ToArray();
            var sum = values.Sum();
            values
                .Select(x=>x/sum)
                .ToArray()
                .CopyTo(probabilities, i * scores.Columns);
        }

        return Matrix.FromArray(scores.Rows, scores.Columns, probabilities);
    }
}