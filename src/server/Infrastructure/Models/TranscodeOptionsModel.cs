namespace Infrastructure.Models;

public record TranscodeOptionsModel
{
    public required int MaxHeight { get; init; }
    public required int? AudioStreamIndex { get; init; }
}
