using System.Globalization;
using System.Text.Json;
using Infrastructure.Models;

namespace Infrastructure.Common;

public static class FfprobeOutputParser
{
    public const string StreamEntries =
        "stream=index,codec_type,codec_name,height,channels:stream_tags:stream_disposition=default,attached_pic";

    private const string UndeterminedLanguage = "und";

    // Null when the container reports no usable duration (ffprobe prints "N/A" or nothing).
    public static double? ParseDuration(string output)
    {
        string text = output.Trim();
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)
            && double.IsFinite(seconds)
            && seconds > 0)
        {
            return seconds;
        }

        return null;
    }

    // Reads "-show_entries StreamEntries -of json" output; null when there is no real video stream.
    public static MediaProbeModel? ParseStreams(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("streams", out JsonElement streams) || streams.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        int? videoHeight = null;
        List<AudioStreamModel> audioStreams = [];

        foreach (JsonElement stream in streams.EnumerateArray())
        {
            string? codecType = StringOf(stream, "codec_type");
            if (codecType == "video" && videoHeight is null && !Disposition(stream, "attached_pic"))
            {
                // Cover art is a video stream with attached_pic set; ffmpeg's "0:V:0" skips it the same way.
                videoHeight = IntOf(stream, "height");
            }
            else if (codecType == "audio" && IntOf(stream, "index") is int index)
            {
                string? language = TagOf(stream, "language");
                audioStreams.Add(new AudioStreamModel
                {
                    Index = index,
                    Language = language == UndeterminedLanguage ? null : language,
                    Title = TagOf(stream, "title"),
                    Codec = StringOf(stream, "codec_name"),
                    Channels = IntOf(stream, "channels"),
                    IsDefault = Disposition(stream, "default")
                });
            }
        }

        if (videoHeight is not > 0)
        {
            return null;
        }

        return new MediaProbeModel { VideoHeight = videoHeight.Value, AudioStreams = audioStreams };
    }

    private static string? StringOf(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String)
        {
            string text = value.GetString()!.Trim();
            return text.Length > 0 ? text : null;
        }

        return null;
    }

    private static int? IntOf(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number))
        {
            return number;
        }

        return null;
    }

    // ffprobe's tag keys keep the container's case (MKV writes "LANGUAGE" in some files).
    private static string? TagOf(JsonElement stream, string name)
    {
        if (!stream.TryGetProperty("tags", out JsonElement tags) || tags.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (JsonProperty tag in tags.EnumerateObject())
        {
            if (string.Equals(tag.Name, name, StringComparison.OrdinalIgnoreCase) && tag.Value.ValueKind == JsonValueKind.String)
            {
                string text = tag.Value.GetString()!.Trim();
                return text.Length > 0 ? text : null;
            }
        }

        return null;
    }

    private static bool Disposition(JsonElement stream, string name)
    {
        return stream.TryGetProperty("disposition", out JsonElement disposition) && IntOf(disposition, name) == 1;
    }
}
