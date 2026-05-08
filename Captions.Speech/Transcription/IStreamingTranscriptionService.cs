namespace Captions.Speech.Transcription;

public interface IStreamingTranscriptionService : IAsyncDisposable
{
    Task InitializeAsync(string modelKey, string language, CancellationToken cancellationToken = default);

    Task<string> TranscribeWindowAsync(
        ReadOnlyMemory<float> mono16kSamples,
        CancellationToken cancellationToken = default);
}
