namespace Application.Abstraction.Services;

public interface ITranscodeService
{
    // Reads the uploaded source's height and audio tracks, then waits for the user's choices (or fails the file).
    Task PrepareAsync(Guid mediaFileId, CancellationToken cancellationToken = default);

    // A cancelled run (shutdown) leaves the file Transcoding so the next start picks it up.
    Task ProcessAsync(Guid mediaFileId, CancellationToken cancellationToken = default);

    // Startup only: fails interrupted uploads and returns interrupted transcodes to re-queue.
    Task<IReadOnlyList<Guid>> RecoverInterruptedAsync(CancellationToken cancellationToken = default);
}
