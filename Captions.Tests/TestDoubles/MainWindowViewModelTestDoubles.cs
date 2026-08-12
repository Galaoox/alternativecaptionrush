using Captions.App.ViewModels;
using Captions.Audio.Devices;
using Captions.Pipeline.Capture;
using Captions.Pipeline.Live;
using Captions.Speech.Transcription;

namespace Captions.Tests.TestDoubles;

internal sealed class FakeCaptureSession : ICaptureSession
{
    public CaptureSessionState State { get; private set; } = CaptureSessionState.Idle;

    public string? LastStatus { get; private set; }

    public string? NormalizedOutputPath { get; private set; }

    public int StartCount { get; private set; }

    public int StopCount { get; private set; }

    public Exception? StartException { get; set; }

    public IReadOnlyList<AudioOutputDevice> Devices { get; set; } = [];

    public event EventHandler? StateChanged;

    public IReadOnlyList<AudioOutputDevice> GetAvailableDevices() => Devices;

    public void StartCapture(string deviceId, string outputDirectory)
    {
        StartCount++;

        if (StartException != null)
            throw StartException;

        State = CaptureSessionState.Capturing;
        LastStatus = "Capturing";
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public Task StopCaptureAsync(CancellationToken cancellationToken = default)
    {
        StopCount++;
        State = CaptureSessionState.Idle;
        LastStatus = "Stopped";
        StateChanged?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    public void PublishNormalizedOutput(string path)
    {
        State = CaptureSessionState.Idle;
        LastStatus = "Stopped. Normalized";
        NormalizedOutputPath = path;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}

internal sealed class ImmediateUiDispatcher : IUiDispatcher
{
    public int PostCount { get; private set; }

    public void Post(Action action)
    {
        PostCount++;
        action();
    }
}

internal sealed class FakeFileTranscriptionService : IFileTranscriptionService
{
    public TranscriptionRequest? LastRequest { get; private set; }

    public Task<TranscriptionResult> TranscribeAsync(
        TranscriptionRequest request,
        CancellationToken cancellationToken = default)
    {
        LastRequest = request;
        return Task.FromResult(new TranscriptionResult(string.Empty, "fake", TimeSpan.Zero));
    }
}

internal sealed class FakeLiveTranscriptionSession : ILiveTranscriptionSession
{
    public LiveSessionState State { get; private set; } = LiveSessionState.Idle;

    public string? LastError { get; private set; }

    public int StartCount { get; private set; }

    public int StopCount { get; private set; }

    public string? LastModelKey { get; private set; }

    public event EventHandler<LiveCaptionUpdatedEventArgs>? CaptionUpdated;

    public event EventHandler? StateChanged;

    public event EventHandler<LiveSessionErrorEventArgs>? ErrorOccurred;

    public void Start(string deviceId, string modelKey, string language)
    {
        StartCount++;
        LastModelKey = modelKey;
        State = LiveSessionState.Running;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        StopCount++;
        State = LiveSessionState.Idle;
        StateChanged?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    public Task CancelAsync()
    {
        State = LiveSessionState.Idle;
        StateChanged?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    public void PublishCaption(string text)
    {
        CaptionUpdated?.Invoke(
            this,
            new LiveCaptionUpdatedEventArgs
            {
                Text = text,
                State = State
            });
    }

    public void PublishError(string message)
    {
        LastError = message;
        State = LiveSessionState.Error;
        ErrorOccurred?.Invoke(
            this,
            new LiveSessionErrorEventArgs
            {
                Message = message,
                Exception = new InvalidOperationException(message)
            });
        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
