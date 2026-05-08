namespace Captions.Pipeline.Live;

public enum LiveSessionState
{
    Idle,
    Running,
    Stopping,
    Error
}

public sealed class LiveCaptionUpdatedEventArgs : EventArgs
{
    public required string Text { get; init; }

    public required LiveSessionState State { get; init; }
}

public sealed class LiveSessionErrorEventArgs : EventArgs
{
    public required string Message { get; init; }

    public Exception? Exception { get; init; }
}

public interface ILiveTranscriptionSession
{
    LiveSessionState State { get; }

    string? LastError { get; }

    event EventHandler<LiveCaptionUpdatedEventArgs>? CaptionUpdated;

    event EventHandler? StateChanged;

    event EventHandler<LiveSessionErrorEventArgs>? ErrorOccurred;

    void Start(string deviceId, string modelKey, string language);

    Task StopAsync(CancellationToken cancellationToken = default);

    Task CancelAsync();
}
