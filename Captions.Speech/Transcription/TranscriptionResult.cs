namespace Captions.Speech.Transcription;

public sealed record TranscriptionResult(
    string Text,
    string RuntimeUsed,
    TimeSpan Elapsed);
