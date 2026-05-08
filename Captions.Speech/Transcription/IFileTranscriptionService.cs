namespace Captions.Speech.Transcription;

public interface IFileTranscriptionService
{
    Task<TranscriptionResult> TranscribeAsync(
        TranscriptionRequest request,
        CancellationToken cancellationToken = default);
}
