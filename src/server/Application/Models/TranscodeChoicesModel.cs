namespace Application.Models;

public record TranscodeChoicesModel
{
    public required int SourceHeight { get; init; }
    public required IReadOnlyList<int> Heights { get; init; }
    public required IReadOnlyList<AudioTrackModel> AudioTracks { get; init; }
}
