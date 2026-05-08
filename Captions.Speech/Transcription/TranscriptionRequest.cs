namespace Captions.Speech.Transcription;

public sealed record TranscriptionRequest(
    string AudioFilePath,
    string ModelKey,
    string Language);
