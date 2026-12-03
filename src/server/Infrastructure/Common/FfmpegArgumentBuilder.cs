using System.Globalization;
using Infrastructure.Enums;
using Infrastructure.Models;
using Infrastructure.Settings;

namespace Infrastructure.Common;

public static class FfmpegArgumentBuilder
{
    public static List<string> Build(
        TranscodeSettings settings, TranscodeOptionsModel options, int threadCount, string inputPath, string outputPath)
    {
        CodecProfileSettings profile = Profile(settings);
        string threads = threadCount.ToString(CultureInfo.InvariantCulture);

        return
        [
            "-hide_banner", "-nostdin", "-nostats", "-loglevel", "error", "-progress", "pipe:1", "-y",
            "-threads", threads, "-filter_threads", threads,
            "-i", inputPath,
            // "V" rather than "v" skips cover art, which is a video stream too.
            "-map", "0:V:0",
            .. AudioArguments(settings, options.AudioStreamIndex),
            "-vf", ScaleFilter(options.MaxHeight),
            "-c:v", VideoEncoder(settings.Codec),
            "-preset", profile.Preset,
            "-crf", profile.Crf.ToString(CultureInfo.InvariantCulture),
            .. EncoderThreadArguments(settings.Codec, threads),
            "-pix_fmt", "yuv420p",
            "-movflags", "+faststart",
            outputPath
        ];
    }

    public static string VideoEncoder(TranscodeCodec codec)
    {
        return codec switch
        {
            TranscodeCodec.H264 => "libx264",
            TranscodeCodec.Av1 => "libsvtav1",
            _ => throw new ArgumentOutOfRangeException(nameof(codec), codec, "Unsupported codec.")
        };
    }

    // Browsers only play the first audio track of an MP4, so exactly one is kept: the one the user picked.
    private static string[] AudioArguments(TranscodeSettings settings, int? audioStreamIndex)
    {
        if (audioStreamIndex is null)
        {
            return ["-an"];
        }

        return
        [
            "-map", $"0:{audioStreamIndex.Value.ToString(CultureInfo.InvariantCulture)}",
            "-c:a", "aac",
            "-b:a", $"{settings.AudioBitrateKbps.ToString(CultureInfo.InvariantCulture)}k"
        ];
    }

    // libx264 takes a plain thread count; SVT-AV1 ignores it and wants its own "lp" parameter.
    private static string[] EncoderThreadArguments(TranscodeCodec codec, string threads)
    {
        return codec switch
        {
            TranscodeCodec.H264 => ["-threads", threads],
            TranscodeCodec.Av1 => ["-svtav1-params", $"lp={threads}"],
            _ => throw new ArgumentOutOfRangeException(nameof(codec), codec, "Unsupported codec.")
        };
    }

    private static CodecProfileSettings Profile(TranscodeSettings settings)
    {
        return settings.Codec switch
        {
            TranscodeCodec.H264 => settings.H264,
            TranscodeCodec.Av1 => settings.Av1,
            _ => throw new ArgumentOutOfRangeException(nameof(settings), settings.Codec, "Unsupported codec.")
        };
    }

    // Caps the height without ever upscaling, and keeps both sides even because yuv420p requires it.
    private static string ScaleFilter(int maxHeight)
    {
        return $"scale=-2:'min({maxHeight.ToString(CultureInfo.InvariantCulture)},trunc(ih/2)*2)'";
    }
}
