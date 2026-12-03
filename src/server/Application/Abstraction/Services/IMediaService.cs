using Application.Models;

namespace Application.Abstraction.Services;

public interface IMediaService
{
    // height and audioTrack (position among the audio tracks) are optional choices made before the upload; when they
    // fit the file it is queued at once, otherwise it waits for the options menu.
    Task<MediaFileModel> UploadAsync(
        string fileName, Stream content, int? height, int? audioTrack, CancellationToken cancellationToken = default);

    IReadOnlyList<int> GetOfferedHeights(int sourceHeight);

    Task<IReadOnlyList<MediaFileModel>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<MediaFileModel> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<TranscodeChoicesModel> GetTranscodeChoicesAsync(Guid id, CancellationToken cancellationToken = default);

    // audioStreamIndex is null only for a source without audio.
    Task<MediaFileModel> StartTranscodeAsync(Guid id, int height, int? audioStreamIndex, CancellationToken cancellationToken = default);

    Task<MediaStreamModel> OpenStreamAsync(Guid id, CancellationToken cancellationToken = default);
}
