using Application.Abstraction.Services;
using Application.Common;
using Application.Exceptions;
using Application.Extensions;
using Application.Models;
using Infrastructure;
using Infrastructure.Abstraction.Services;
using Infrastructure.Entities;
using Infrastructure.Enums;
using Infrastructure.Models;
using Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Application.Services;

public class MediaService : IMediaService
{
    private const int MaxFileNameLength = 500;
    private const string StreamContentType = "video/mp4";
    private const string StreamExtension = ".mp4";

    private readonly AppDbContext _db;
    private readonly IStorageProvider _storage;
    private readonly ITranscodeService _transcodeService;
    private readonly ITranscodeQueue _transcodeQueue;
    private readonly ITranscodeProgressTracker _progressTracker;
    private readonly TranscodeSettings _transcodeSettings;
    private readonly ILogger<MediaService> _logger;

    public MediaService(
        AppDbContext db,
        IStorageProvider storage,
        ITranscodeService transcodeService,
        ITranscodeQueue transcodeQueue,
        ITranscodeProgressTracker progressTracker,
        TranscodeSettings transcodeSettings,
        ILogger<MediaService> logger)
    {
        _db = db;
        _storage = storage;
        _transcodeService = transcodeService;
        _transcodeQueue = transcodeQueue;
        _progressTracker = progressTracker;
        _transcodeSettings = transcodeSettings;
        _logger = logger;
    }

    public async Task<MediaFileModel> UploadAsync(
        string fileName, Stream content, int? height, int? audioTrack, CancellationToken cancellationToken = default)
    {
        // Collapse to just the file name component so a crafted name can't influence
        // the storage path beyond the media id directory we already control.
        fileName = Path.GetFileName(fileName);
        if (fileName.Length == 0 || fileName.Length > MaxFileNameLength)
        {
            throw new BadRequestException("File name is missing or too long.");
        }

        var mediaFile = new MediaFileEntity
        {
            Id = Guid.NewGuid(),
            FileName = fileName,
            StoragePath = "",
            SizeBytes = 0,
            Status = MediaFileStatus.Uploading,
            CreatedAt = DateTimeOffset.UtcNow
        };
        mediaFile.StoragePath = $"{mediaFile.Id}/{fileName}";

        _db.MediaFiles.Add(mediaFile);
        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            await _storage.SaveAsync(mediaFile.StoragePath, content, cancellationToken);

            StorageItemMetadataModel metadata = await _storage.GetMetadataAsync(mediaFile.StoragePath, cancellationToken)
                                                ?? throw new InvalidOperationException("Uploaded file is missing from storage immediately after saving.");

            mediaFile.SizeBytes = metadata.SizeBytes;
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Upload failed for media file {MediaFileId}.", mediaFile.Id);

            mediaFile.Status = MediaFileStatus.Failed;
            mediaFile.FailureReason = "The upload did not complete.";
            await _db.SaveChangesAsync(CancellationToken.None);

            try
            {
                await _storage.DeleteAsync(mediaFile.StoragePath, CancellationToken.None);
            }
            catch (Exception cleanupEx)
            {
                _logger.LogWarning(cleanupEx, "Failed to clean up partial upload for media file {MediaFileId}.", mediaFile.Id);
            }

            throw new MediaUploadException("Upload failed.", ex);
        }

        // The file is complete, so a client that disconnects now must not leave it half-inspected.
        await _transcodeService.PrepareAsync(mediaFile.Id, CancellationToken.None);

        if (mediaFile.Status == MediaFileStatus.AwaitingOptions && height is not null)
        {
            await ApplyUploadChoicesAsync(mediaFile, height.Value, audioTrack);
        }

        return mediaFile.ToModel(null);
    }

    public IReadOnlyList<int> GetOfferedHeights(int sourceHeight)
    {
        if (sourceHeight <= 0)
        {
            throw new BadRequestException("The source height must be positive.");
        }

        return TranscodeHeights.Offered(sourceHeight, _transcodeSettings.MaxHeight);
    }

    public async Task<TranscodeChoicesModel> GetTranscodeChoicesAsync(Guid id, CancellationToken cancellationToken = default)
    {
        MediaFileEntity mediaFile = await FindAwaitingOptionsAsync(id, cancellationToken);

        return new TranscodeChoicesModel
        {
            SourceHeight = mediaFile.SourceHeight!.Value,
            Heights = TranscodeHeights.Offered(mediaFile.SourceHeight.Value, _transcodeSettings.MaxHeight),
            AudioTracks = mediaFile.AudioTracks.OrderBy(x => x.StreamIndex).Select(x => x.ToModel()).ToList()
        };
    }

    public async Task<MediaFileModel> StartTranscodeAsync(
        Guid id, int height, int? audioStreamIndex, CancellationToken cancellationToken = default)
    {
        MediaFileEntity mediaFile = await FindAwaitingOptionsAsync(id, cancellationToken);

        string? problem = ChoiceProblemOf(mediaFile, height, audioStreamIndex);
        if (problem is not null)
        {
            throw new BadRequestException(problem);
        }

        await QueueAsync(mediaFile, height, audioStreamIndex, cancellationToken);

        return mediaFile.ToModel(null);
    }

    public async Task<IReadOnlyList<MediaFileModel>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        List<MediaFileEntity> mediaFiles = await _db.MediaFiles.ToListAsync(cancellationToken);
        await SyncAvailabilityAsync(mediaFiles, cancellationToken);

        // SQLite can't order by DateTimeOffset in SQL.
        return mediaFiles
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => x.ToModel(_progressTracker.GetPercent(x.Id)))
            .ToList();
    }

    public async Task<MediaFileModel> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        MediaFileEntity mediaFile = await _db.MediaFiles.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("Media file not found.");
        await SyncAvailabilityAsync([mediaFile], cancellationToken);

        return mediaFile.ToModel(_progressTracker.GetPercent(mediaFile.Id));
    }

    public async Task<MediaStreamModel> OpenStreamAsync(Guid id, CancellationToken cancellationToken = default)
    {
        MediaFileEntity mediaFile = await _db.MediaFiles.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("Media file not found.");
        await SyncAvailabilityAsync([mediaFile], cancellationToken);

        if (mediaFile.Status == MediaFileStatus.Missing)
        {
            throw new NotFoundException("Media file is missing from storage.");
        }

        if (mediaFile.Status != MediaFileStatus.Ready)
        {
            throw new ConflictException($"Media file is not ready to stream (status: {mediaFile.Status}).");
        }

        StorageItemMetadataModel metadata = await _storage.GetMetadataAsync(mediaFile.StoragePath, cancellationToken)
            ?? throw new NotFoundException("Media file is missing from storage.");
        Stream content = await _storage.OpenReadAsync(mediaFile.StoragePath, cancellationToken);

        // Ready files are always the transcoder's MP4 output.
        return new MediaStreamModel
        {
            Content = content,
            ContentType = StreamContentType,
            LastModified = metadata.LastModifiedUtc,
            // The upload may have been e.g. .mkv, but what we serve is the MP4.
            DownloadFileName = Path.ChangeExtension(mediaFile.FileName, StreamExtension)
        };
    }

    // The browser read the tracks itself before uploading, and its reader may disagree with ffprobe, so choices that
    // don't fit what ffprobe found leave the file waiting for the menu instead of failing the upload.
    private async Task ApplyUploadChoicesAsync(MediaFileEntity mediaFile, int height, int? audioTrack)
    {
        // The browser counts audio tracks by position; ffprobe's stream numbers also count video and subtitles.
        int? audioStreamIndex = audioTrack is null
            ? null
            : mediaFile.AudioTracks.OrderBy(x => x.StreamIndex).ElementAtOrDefault(audioTrack.Value)?.StreamIndex ?? -1;

        string? problem = audioTrack is < 0 ? "The audio track position is negative." : ChoiceProblemOf(mediaFile, height, audioStreamIndex);
        if (problem is not null)
        {
            _logger.LogWarning(
                "Ignoring the choices sent with media file {MediaFileId}, it waits for the options menu instead: {Problem}", mediaFile.Id, problem);
            return;
        }

        await QueueAsync(mediaFile, height, audioStreamIndex, CancellationToken.None);
    }

    private string? ChoiceProblemOf(MediaFileEntity mediaFile, int height, int? audioStreamIndex)
    {
        if (!TranscodeHeights.Offered(mediaFile.SourceHeight!.Value, _transcodeSettings.MaxHeight).Contains(height))
        {
            return $"{height}p is not one of the resolutions offered for this file.";
        }

        if (audioStreamIndex is null && mediaFile.AudioTracks.Count > 0)
        {
            return "Choose one of the file's audio tracks.";
        }

        if (audioStreamIndex is not null && mediaFile.AudioTracks.All(x => x.StreamIndex != audioStreamIndex))
        {
            return "The file has no such audio track.";
        }

        return null;
    }

    private async Task QueueAsync(MediaFileEntity mediaFile, int height, int? audioStreamIndex, CancellationToken cancellationToken)
    {
        mediaFile.TargetHeight = height;
        mediaFile.AudioStreamIndex = audioStreamIndex;
        mediaFile.Status = MediaFileStatus.Queued;
        await _db.SaveChangesAsync(cancellationToken);

        _transcodeQueue.Enqueue(mediaFile.Id);
    }

    private async Task<MediaFileEntity> FindAwaitingOptionsAsync(Guid id, CancellationToken cancellationToken)
    {
        MediaFileEntity mediaFile = await _db.MediaFiles
            .Include(x => x.AudioTracks)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("Media file not found.");

        if (mediaFile.Status != MediaFileStatus.AwaitingOptions || mediaFile.SourceHeight is null)
        {
            throw new ConflictException($"Media file is not waiting for transcode options (status: {mediaFile.Status}).");
        }

        return mediaFile;
    }

    // Files can disappear from (or be put back into) storage behind the app's back, so Ready and Missing follow the disk.
    private async Task SyncAvailabilityAsync(IReadOnlyList<MediaFileEntity> mediaFiles, CancellationToken cancellationToken)
    {
        bool changed = false;

        foreach (MediaFileEntity mediaFile in mediaFiles)
        {
            if (mediaFile.Status is not (MediaFileStatus.Ready or MediaFileStatus.Missing))
            {
                continue;
            }

            bool exists = await _storage.GetMetadataAsync(mediaFile.StoragePath, cancellationToken) is not null;
            MediaFileStatus status = exists ? MediaFileStatus.Ready : MediaFileStatus.Missing;
            if (status == mediaFile.Status)
            {
                continue;
            }

            _logger.LogWarning("Media file {MediaFileId} ({Path}) is now {Status}.", mediaFile.Id, mediaFile.StoragePath, status);
            mediaFile.Status = status;
            changed = true;
        }

        if (changed)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
    }
}
