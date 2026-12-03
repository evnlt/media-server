using Api.Models;
using Application.Models;

namespace Api.Extensions.Models;

public static class MediaExtensions
{
    public static MediaFileResponse ToResponse(this MediaFileModel mediaFile)
    {
        return new MediaFileResponse
        {
            Id = mediaFile.Id,
            FileName = mediaFile.FileName,
            SizeBytes = mediaFile.SizeBytes,
            DurationSeconds = mediaFile.DurationSeconds,
            Status = mediaFile.Status.ToString(),
            ProgressPercent = mediaFile.ProgressPercent,
            FailureReason = mediaFile.FailureReason,
            CreatedAt = mediaFile.CreatedAt
        };
    }

    public static TranscodeChoicesResponse ToResponse(this TranscodeChoicesModel choices)
    {
        return new TranscodeChoicesResponse
        {
            SourceHeight = choices.SourceHeight,
            Heights = choices.Heights,
            AudioTracks = choices.AudioTracks.Select(x => x.ToResponse()).ToList()
        };
    }

    public static AudioTrackResponse ToResponse(this AudioTrackModel audioTrack)
    {
        return new AudioTrackResponse
        {
            StreamIndex = audioTrack.StreamIndex,
            Language = audioTrack.Language,
            Title = audioTrack.Title,
            Codec = audioTrack.Codec,
            Channels = audioTrack.Channels,
            IsDefault = audioTrack.IsDefault
        };
    }
}
