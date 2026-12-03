namespace Api.Models;

public record TranscodeChoicesResponse
{
    public required int SourceHeight { get; init; }
    public required IReadOnlyList<int> Heights { get; init; }
    public required IReadOnlyList<AudioTrackResponse> AudioTracks { get; init; }
}
