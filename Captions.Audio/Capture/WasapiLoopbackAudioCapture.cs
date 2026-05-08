using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Captions.Audio.Capture;

public sealed class CaptureStoppedEventArgs : EventArgs
{
    public Exception? Error { get; init; }
}

public sealed class WasapiLoopbackAudioCapture : IDisposable
{
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(7);

    private WasapiLoopbackCapture? _capture;
    private WaveFileWriter? _writer;
    private TaskCompletionSource? _stopCompletion;
    private int _isActive;

    public bool IsCapturing => Interlocked.CompareExchange(ref _isActive, 0, 0) == 1;

    public event EventHandler<AudioChunkAvailableEventArgs>? AudioChunkAvailable;

    public event EventHandler<CaptureStoppedEventArgs>? CaptureStopped;

    public void Start(string deviceId, string outputPath)
    {
        if (Interlocked.CompareExchange(ref _isActive, 1, 0) != 0)
            throw new InvalidOperationException("Capture is already active.");

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            var device = enumerator.GetDevice(deviceId);

            _capture = new WasapiLoopbackCapture(device);
            _writer = new WaveFileWriter(outputPath, _capture.WaveFormat);

            _capture.DataAvailable += OnDataAvailable;
            _capture.RecordingStopped += OnRecordingStopped;

            _capture.StartRecording();
        }
        catch
        {
            Cleanup();
            Interlocked.Exchange(ref _isActive, 0);
            throw;
        }
    }

    public void Stop()
    {
        StopAsync().GetAwaiter().GetResult();
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        var capture = _capture;
        if (capture == null)
            return;

        var stopCompletion = EnsureStopCompletion();

        if (Interlocked.CompareExchange(ref _isActive, 0, 1) == 1)
        {
            try
            {
                capture.StopRecording();
            }
            catch (Exception ex)
            {
                Cleanup();
                Interlocked.Exchange(ref _isActive, 0);
                stopCompletion.TrySetException(ex);
            }
        }

        await WaitForStopAsync(stopCompletion.Task, cancellationToken).ConfigureAwait(false);
    }

    private TaskCompletionSource EnsureStopCompletion()
    {
        var existingCompletion = _stopCompletion;
        if (existingCompletion != null)
            return existingCompletion;

        var newCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var originalCompletion = Interlocked.CompareExchange(ref _stopCompletion, newCompletion, null);
        return originalCompletion ?? newCompletion;
    }

    private async Task WaitForStopAsync(Task stopTask, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(StopTimeout);
        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        var delayTask = Task.Delay(Timeout.InfiniteTimeSpan, linkedCancellation.Token);
        var completedTask = await Task.WhenAny(stopTask, delayTask).ConfigureAwait(false);

        if (completedTask == stopTask)
        {
            timeout.Cancel();
            await stopTask.ConfigureAwait(false);
            return;
        }

        Cleanup();

        if (cancellationToken.IsCancellationRequested)
            throw new OperationCanceledException(cancellationToken);

        throw new TimeoutException($"Capture stop was not confirmed within {StopTimeout.TotalSeconds:0} seconds.");
    }

    private void CompleteStop(Exception? error)
    {
        var stopCompletion = EnsureStopCompletion();
        if (error == null)
        {
            stopCompletion.TrySetResult();
            return;
        }

        stopCompletion.TrySetException(error);
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (e.BytesRecorded > 0)
        {
            _writer?.Write(e.Buffer, 0, e.BytesRecorded);
            PublishAudioChunk(e);
        }
    }

    private void PublishAudioChunk(WaveInEventArgs e)
    {
        var capture = _capture;
        if (capture == null)
            return;

        var buffer = new byte[e.BytesRecorded];
        Buffer.BlockCopy(e.Buffer, 0, buffer, 0, e.BytesRecorded);

        AudioChunkAvailable?.Invoke(
            this,
            new AudioChunkAvailableEventArgs
            {
                Chunk = new AudioChunk(buffer, e.BytesRecorded, capture.WaveFormat, DateTimeOffset.UtcNow)
            });
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        Cleanup();
        Interlocked.Exchange(ref _isActive, 0);
        CompleteStop(e.Exception);

        CaptureStopped?.Invoke(this, new CaptureStoppedEventArgs { Error = e.Exception });
    }

    private void Cleanup()
    {
        var writer = Interlocked.Exchange(ref _writer, null);
        writer?.Dispose();

        var capture = Interlocked.Exchange(ref _capture, null);
        if (capture != null)
        {
            capture.DataAvailable -= OnDataAvailable;
            capture.RecordingStopped -= OnRecordingStopped;
            capture.Dispose();
        }
    }

    public void Dispose()
    {
        Stop();
        Cleanup();
    }
}
