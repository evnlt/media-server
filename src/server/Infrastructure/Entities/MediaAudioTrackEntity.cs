namespace Infrastructure.Entities;

public class MediaAudioTrackEntity
{
    public const int TextMaxLength = 200;

    public Guid MediaFileId { get; set; }
    public int StreamIndex { get; set; }
    public string? Language { get; set; }
    public string? Title { get; set; }
    public string? Codec { get; set; }
    public int? Channels { get; set; }
    public bool IsDefault { get; set; }
}
