namespace Api.Models;

public sealed record StartTranscodeRequest
{
    public required int Height { get; init; }
    // Null only for a source without audio.
    public required int? AudioStreamIndex { get; init; }
}
