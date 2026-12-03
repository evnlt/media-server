namespace Infrastructure.Models;

public record AudioStreamModel
{
    public required int Index { get; init; }
    public required string? Language { get; init; }
    public required string? Title { get; init; }
    public required string? Codec { get; init; }
    public required int? Channels { get; init; }
    public required bool IsDefault { get; init; }
}
