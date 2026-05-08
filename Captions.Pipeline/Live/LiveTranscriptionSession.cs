using Captions.Audio.Capture;
using Captions.Pipeline.Capture;
using Captions.Speech.Transcription;
using NAudio.Wave;
using Serilog;

namespace Captions.Pipeline.Live;

public sealed class LiveTranscriptionSession : ILiveTranscriptionSession, IDisposable
{
    private const int TargetSampleRate = 16000;
    private const int DefaultMaxQueuedChunks = 128;
    private static readonly TimeSpan DefaultWindowDuration = TimeSpan.FromSeconds(2);

    private readonly IAudioCaptureFactory _captureFactory;
    private readonly Func<IStreamingTranscriptionService> _streamingServiceFactory;
    private readonly LiveAudioChunkQueue _queue;
    private readonly int _windowSampleCount;
    private readonly bool _processPartialWindowOnStop;
    private readonly object _gate = new();
    private readonly List<float> _pendingSamples = [];
    private readonly List<string> _acceptedSegments = [];

    private IAudioCaptureRunner? _capture;
    private IStreamingTranscriptionService? _streamingService;
    private CancellationTokenSource? _sessionCancellation;
    private Task? _worker;
    private string? _liveOutputPath;
    private bool _acceptingAudio;
    private int _state = (int)LiveSessionState.Idle;

    public LiveTranscriptionSession(Func<IStreamingTranscriptionService> streamingServiceFactory)
        : this(
            new WasapiLoopbackAudioCaptureFactory(),
            streamingServiceFactory,
            DefaultWindowDuration,
            DefaultMaxQueuedChunks,
            processPartialWindowOnStop: true)
    {
    }

    public LiveTranscriptionSession(
        IAudioCaptureFactory captureFactory,
        Func<IStreamingTranscriptionService> streamingServiceFactory,
        TimeSpan windowDuration,
        int maxQueuedChunks = DefaultMaxQueuedChunks,
        bool processPartialWindowOnStop = true)
    {
        if (windowDuration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(windowDuration), "Window duration must be positive.");

        if (maxQueuedChunks <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxQueuedChunks), "Queue limit must be positive.");

        _captureFactory = captureFactory;
        _streamingServiceFactory = streamingServiceFactory;
        _queue = new LiveAudioChunkQueue(maxQueuedChunks);
        _windowSampleCount = Math.Max(1, (int)(TargetSampleRate * windowDuration.TotalSeconds));
        _processPartialWindowOnStop = processPartialWindowOnStop;
    }

    public LiveSessionState State => (LiveSessionState)Volatile.Read(ref _state);

    public string? LastError { get; private set; }

    public event EventHandler<LiveCaptionUpdatedEventArgs>? CaptionUpdated;

    public event EventHandler? StateChanged;

    public event EventHandler<LiveSessionErrorEventArgs>? ErrorOccurred;

    public void Start(string deviceId, string modelKey, string language)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);

        lock (_gate)
        {
            if (State != LiveSessionState.Idle)
                throw new InvalidOperationException("Live transcription is already running.");

            LastError = null;
            _acceptedSegments.Clear();
            _pendingSamples.Clear();
            _queue.Reset();
            _sessionCancellation = new CancellationTokenSource();

            try
            {
                _streamingService = _streamingServiceFactory();
                _capture = _captureFactory.Create();
                _capture.AudioChunkAvailable += OnAudioChunkAvailable;
                _capture.CaptureStopped += OnCaptureStopped;

                _liveOutputPath = CreateLiveOutputPath();
                _acceptingAudio = true;

                SetState(LiveSessionState.Running);

                _worker = Task.Run(
                    () => RunWorkerAsync(_streamingService, modelKey, language, _sessionCancellation.Token));
                _capture.Start(deviceId, _liveOutputPath);
            }
            catch
            {
                _acceptingAudio = false;
                _queue.Complete();

                if (_capture != null)
                {
                    _capture.AudioChunkAvailable -= OnAudioChunkAvailable;
                    _capture.CaptureStopped -= OnCaptureStopped;
                    _capture.Dispose();
                    _capture = null;
                }

                _sessionCancellation?.Cancel();

                if (_worker != null)
                {
                    try { _worker.GetAwaiter().GetResult(); } catch { }
                }

                var service = _streamingService;
                _streamingService = null;
                if (service != null)
                {
                    service.DisposeAsync().AsTask().GetAwaiter().GetResult();
                }
                SetState(LiveSessionState.Idle);
                throw;
            }
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        IAudioCaptureRunner? capture;
        Task? worker;

        lock (_gate)
        {
            if (State is LiveSessionState.Idle or LiveSessionState.Error)
                return;

            _acceptingAudio = false;
            SetState(LiveSessionState.Stopping);
            capture = _capture;
            worker = _worker;
        }

        try
        {
            if (capture != null)
            {
                await capture.StopAsync(cancellationToken).ConfigureAwait(false);
            }

            _queue.Complete();

            if (worker != null)
            {
                await worker.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            if (State != LiveSessionState.Error)
            {
                SetState(LiveSessionState.Idle);
            }
        }
        catch (OperationCanceledException)
        {
            await CancelAsync().ConfigureAwait(false);
            throw;
        }
        catch (Exception ex)
        {
            await TransitionToErrorAsync(ex).ConfigureAwait(false);
        }
        finally
        {
            await ReleaseSessionResourcesAsync().ConfigureAwait(false);
        }
    }

    public async Task CancelAsync()
    {
        IAudioCaptureRunner? capture;
        Task? worker;

        lock (_gate)
        {
            if (State is LiveSessionState.Idle or LiveSessionState.Error)
                return;

            _acceptingAudio = false;
            _sessionCancellation?.Cancel();
            _queue.ClearAndComplete();
            capture = _capture;
            worker = _worker;
        }

        if (capture != null)
        {
            try
            {
                await capture.StopAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Live capture stop failed during cancellation.");
            }
        }

        if (worker != null)
        {
            try
            {
                await worker.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        await ReleaseSessionResourcesAsync().ConfigureAwait(false);
        SetState(LiveSessionState.Idle);
    }

    private async Task RunWorkerAsync(
        IStreamingTranscriptionService streamingService,
        string modelKey,
        string language,
        CancellationToken cancellationToken)
    {
        try
        {
            await streamingService.InitializeAsync(modelKey, language, cancellationToken)
                .ConfigureAwait(false);

            while (true)
            {
                var chunk = await _queue.DequeueAsync(cancellationToken).ConfigureAwait(false);
                if (chunk == null)
                    break;

                AppendChunkSamples(chunk);

                while (_pendingSamples.Count >= _windowSampleCount)
                {
                    var window = _pendingSamples.Take(_windowSampleCount).ToArray();
                    _pendingSamples.RemoveRange(0, _windowSampleCount);
                    await TranscribeAndPublishAsync(streamingService, window, cancellationToken).ConfigureAwait(false);
                }
            }

            if (_processPartialWindowOnStop && _pendingSamples.Count > 0 && !cancellationToken.IsCancellationRequested)
            {
                var finalWindow = _pendingSamples.ToArray();
                _pendingSamples.Clear();
                await TranscribeAndPublishAsync(streamingService, finalWindow, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            await TransitionToErrorAsync(ex).ConfigureAwait(false);
        }
    }

    private async Task TranscribeAndPublishAsync(
        IStreamingTranscriptionService streamingService,
        float[] window,
        CancellationToken cancellationToken)
    {
        var text = await streamingService.TranscribeWindowAsync(window, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(text) || cancellationToken.IsCancellationRequested)
            return;

        _acceptedSegments.Add(text.Trim());
        CaptionUpdated?.Invoke(
            this,
            new LiveCaptionUpdatedEventArgs
            {
                Text = string.Join(" ", _acceptedSegments),
                State = State
            });
    }

    private void OnAudioChunkAvailable(object? sender, AudioChunkAvailableEventArgs e)
    {
        if (!_acceptingAudio)
            return;

        if (_queue.Enqueue(e.Chunk))
        {
            Log.Warning("Live audio buffer reached limit; dropped oldest chunk to keep capture responsive.");
        }
    }

    private void OnCaptureStopped(object? sender, CaptureStoppedEventArgs e)
    {
        if (e.Error != null && State == LiveSessionState.Running)
        {
            _ = TransitionToErrorAsync(e.Error);
        }
    }

    private async Task TransitionToErrorAsync(Exception ex)
    {
        _acceptingAudio = false;
        _sessionCancellation?.Cancel();
        _queue.ClearAndComplete();
        LastError = ex.Message;
        Log.Error(ex, "Live transcription failed.");
        SetState(LiveSessionState.Error);
        ErrorOccurred?.Invoke(
            this,
            new LiveSessionErrorEventArgs
            {
                Message = ex.Message,
                Exception = ex
            });
        await ReleaseSessionResourcesAsync().ConfigureAwait(false);
    }

    private async Task ReleaseSessionResourcesAsync()
    {
        IAudioCaptureRunner? capture;
        IStreamingTranscriptionService? streamingService;
        CancellationTokenSource? cancellation;

        lock (_gate)
        {
            capture = _capture;
            streamingService = _streamingService;
            cancellation = _sessionCancellation;
            _capture = null;
            _streamingService = null;
            _sessionCancellation = null;
            _worker = null;
            _acceptingAudio = false;
        }

        if (capture != null)
        {
            capture.AudioChunkAvailable -= OnAudioChunkAvailable;
            capture.CaptureStopped -= OnCaptureStopped;
            capture.Dispose();
        }

        if (streamingService != null)
        {
            await streamingService.DisposeAsync().ConfigureAwait(false);
        }

        cancellation?.Dispose();
    }

    private void AppendChunkSamples(AudioChunk chunk)
    {
        var sourceSamples = AudioChunkSampleConverter.ToMonoSamples(chunk);
        var resampled = AudioChunkSampleConverter.ResampleTo16k(sourceSamples, chunk.Format.SampleRate);
        _pendingSamples.AddRange(resampled);
    }

    private void SetState(LiveSessionState state)
    {
        Interlocked.Exchange(ref _state, (int)state);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string CreateLiveOutputPath()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AlternativeCaptionRush",
            "live");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, $"live-{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.raw.wav");
    }

    public void Dispose()
    {
        CancelAsync().GetAwaiter().GetResult();
    }

    private sealed class WasapiLoopbackAudioCaptureFactory : IAudioCaptureFactory
    {
        public IAudioCaptureRunner Create() => new WasapiLoopbackAudioCaptureRunner();
    }

    private sealed class WasapiLoopbackAudioCaptureRunner : IAudioCaptureRunner
    {
        private readonly WasapiLoopbackAudioCapture _capture = new();

        public event EventHandler<AudioChunkAvailableEventArgs>? AudioChunkAvailable
        {
            add => _capture.AudioChunkAvailable += value;
            remove => _capture.AudioChunkAvailable -= value;
        }

        public event EventHandler<CaptureStoppedEventArgs>? CaptureStopped
        {
            add => _capture.CaptureStopped += value;
            remove => _capture.CaptureStopped -= value;
        }

        public void Start(string deviceId, string outputPath) =>
            _capture.Start(deviceId, outputPath);

        public Task StopAsync(CancellationToken cancellationToken = default) =>
            _capture.StopAsync(cancellationToken);

        public void Dispose() => _capture.Dispose();
    }
}

internal static class AudioChunkSampleConverter
{
    public static float[] ToMonoSamples(AudioChunk chunk)
    {
        var format = chunk.Format;
        if (format.Encoding == WaveFormatEncoding.IeeeFloat && format.BitsPerSample == 32)
        {
            return Float32ToMono(chunk.Buffer, chunk.BytesRecorded, format.Channels);
        }

        if (format.Encoding == WaveFormatEncoding.Pcm && format.BitsPerSample == 16)
        {
            return Pcm16ToMono(chunk.Buffer, chunk.BytesRecorded, format.Channels);
        }

        throw new NotSupportedException($"Unsupported live audio format: {format.Encoding}, {format.BitsPerSample} bits.");
    }

    public static float[] ResampleTo16k(float[] samples, int sourceSampleRate)
    {
        if (sourceSampleRate == 16000)
            return samples;

        if (samples.Length == 0)
            return [];

        var outputLength = Math.Max(1, (int)Math.Round(samples.Length * (TargetSampleRate / (double)sourceSampleRate)));
        var output = new float[outputLength];
        var ratio = sourceSampleRate / (double)TargetSampleRate;

        for (var i = 0; i < output.Length; i++)
        {
            var sourceIndex = i * ratio;
            var leftIndex = (int)Math.Floor(sourceIndex);
            var rightIndex = Math.Min(leftIndex + 1, samples.Length - 1);
            var fraction = (float)(sourceIndex - leftIndex);
            output[i] = samples[leftIndex] + ((samples[rightIndex] - samples[leftIndex]) * fraction);
        }

        return output;
    }

    private const int TargetSampleRate = 16000;

    private static float[] Float32ToMono(byte[] buffer, int bytesRecorded, int channels)
    {
        var frameCount = bytesRecorded / (sizeof(float) * channels);
        var samples = new float[frameCount];

        for (var frame = 0; frame < frameCount; frame++)
        {
            var sum = 0f;
            for (var channel = 0; channel < channels; channel++)
            {
                var offset = ((frame * channels) + channel) * sizeof(float);
                sum += BitConverter.ToSingle(buffer, offset);
            }

            samples[frame] = sum / channels;
        }

        return samples;
    }

    private static float[] Pcm16ToMono(byte[] buffer, int bytesRecorded, int channels)
    {
        var frameCount = bytesRecorded / (sizeof(short) * channels);
        var samples = new float[frameCount];

        for (var frame = 0; frame < frameCount; frame++)
        {
            var sum = 0f;
            for (var channel = 0; channel < channels; channel++)
            {
                var offset = ((frame * channels) + channel) * sizeof(short);
                sum += BitConverter.ToInt16(buffer, offset) / 32768f;
            }

            samples[frame] = sum / channels;
        }

        return samples;
    }
}

internal sealed class LiveAudioChunkQueue
{
    private readonly int _capacity;
    private readonly Queue<AudioChunk> _chunks = new();
    private readonly SemaphoreSlim _signal = new(0);
    private readonly object _gate = new();
    private bool _completed;

    public LiveAudioChunkQueue(int capacity)
    {
        _capacity = capacity;
    }

    public void Reset()
    {
        lock (_gate)
        {
            _chunks.Clear();
            _completed = false;
        }
    }

    public bool Enqueue(AudioChunk chunk)
    {
        lock (_gate)
        {
            if (_completed)
                return false;

            var dropped = false;
            if (_chunks.Count >= _capacity)
            {
                _chunks.Dequeue();
                dropped = true;
            }

            _chunks.Enqueue(chunk);
            _signal.Release();
            return dropped;
        }
    }

    public async Task<AudioChunk?> DequeueAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            AudioChunk? chunk = null;
            lock (_gate)
            {
                if (_chunks.Count > 0)
                    chunk = _chunks.Dequeue();
                else if (_completed)
                    return null;
            }

            if (chunk != null)
                return chunk;

            await _signal.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public void Complete()
    {
        lock (_gate)
        {
            _completed = true;
        }

        _signal.Release();
    }

    public void ClearAndComplete()
    {
        lock (_gate)
        {
            _chunks.Clear();
            _completed = true;
        }

        _signal.Release();
    }
}
