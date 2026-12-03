using Application.Models;
using Infrastructure.Entities;

namespace Application.Extensions;

public static class MediaAudioTrackEntityExtensions
{
    public static AudioTrackModel ToModel(this MediaAudioTrackEntity audioTrack)
    {
        return new AudioTrackModel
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
