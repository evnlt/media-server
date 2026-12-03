namespace Infrastructure.Models;

public record MediaProbeModel
{
    public required int VideoHeight { get; init; }
    public required IReadOnlyList<AudioStreamModel> AudioStreams { get; init; }
}
