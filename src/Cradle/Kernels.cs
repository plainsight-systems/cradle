using ILGPU;

namespace Cradle;

internal static class Kernels
{
    public static void MultiplyMatrices(
        Index2D index,
        int sharedDimensions,
        int rightColumns,
        ArrayView<float> left,
        ArrayView<float> right,
        ArrayView<float> output)
    {
        float sum = 0;
        for (int i = 0; i < sharedDimensions; i++)
        {
            var leftElement = left[index.X * sharedDimensions + i];
            var rightElement = right[i * rightColumns + index.Y];
            sum += leftElement * rightElement;
        }

        output[index.X * rightColumns + index.Y] = sum;
    }

    public static void SoftmaxRows(
        Index1D row,
        int columns,
        ArrayView<float> input,
        ArrayView<float> output)
    {
        float sum = 0;
        var offset = row * columns;
        var maximum = input[offset];

        for(int i = 1; i < columns; i++)
        {
            maximum = MathF.Max(maximum, input[offset + i]);
        }

        for(int i=0; i < columns; i++)
        {
            var value = MathF.Exp(input[offset + i] - maximum);
            sum += value;
            output[offset + i] = value;
        }

        for(int i = 0; i < columns; i++)
        {
            output[offset + i] /= sum;
        }
    }
}