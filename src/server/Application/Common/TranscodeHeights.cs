namespace Application.Common;

public static class TranscodeHeights
{
    private static readonly int[] StandardHeights = [2160, 1440, 1080, 720, 480];

    // Highest first: the source's own height (capped by the configured maximum), then the standard steps below it.
    // Never anything above the source, because upscaling only costs space.
    public static IReadOnlyList<int> Offered(int sourceHeight, int maxHeight)
    {
        int top = Math.Min(sourceHeight, maxHeight);

        return [top, .. StandardHeights.Where(x => x < top)];
    }
}
