using Captions.Audio.Capture;
using Captions.Pipeline.Capture;
using Captions.Pipeline.Live;
using Captions.Speech.Transcription;
using Captions.Tests.TestDoubles;
using NAudio.Wave;
using Xunit;

namespace Captions.Tests.Pipeline;

public sealed class LiveTranscriptionSessionTests
{
    [Fact]
    public async Task StopAsync_WithCompleteWindows_TranscribesSequentiallyAndPublishesAccumulatedText()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("first", "second");
        var session = CreateSession(captureFactory, streamingService);
        var published = new List<string>();
        session.CaptionUpdated += (_, e) => published.Add(e.Text);

        session.Start("device-1", "tiny.en", "en");
        captureFactory.Runner.PublishChunk(CreatePcm16Chunk(1600, value: 1000));
        captureFactory.Runner.PublishChunk(CreatePcm16Chunk(1600, value: 2000));

        await session.StopAsync();

        Assert.Equal(LiveSessionState.Idle, session.State);
        Assert.Equal(2, streamingService.TranscribeCount);
        Assert.Equal(["first", "first second"], published);
    }

    [Fact]
    public async Task StopAsync_WithPartialFinalWindow_TranscribesPartialWindowOnce()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("partial");
        var session = CreateSession(captureFactory, streamingService);

        session.Start("device-1", "tiny.en", "en");
        captureFactory.Runner.PublishChunk(CreatePcm16Chunk(400, value: 1000));

        await session.StopAsync();

        Assert.Equal(1, streamingService.TranscribeCount);
    }

    [Fact]
    public async Task CancelAsync_WithPendingAudio_ReturnsToIdleWithoutPublishingText()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new BlockingFakeStreamingTranscriptionService();
        var session = new LiveTranscriptionSession(
            captureFactory,
            () => streamingService,
            TimeSpan.FromMilliseconds(100),
            maxQueuedChunks: 4);
        var published = false;
        session.CaptionUpdated += (_, _) => published = true;

        session.Start("device-1", "tiny.en", "en");
        captureFactory.Runner.PublishChunk(CreatePcm16Chunk(1600, value: 1000));

        await streamingService.WaitForTranscriptionEnteredAsync();
        await session.CancelAsync();

        Assert.Equal(LiveSessionState.Idle, session.State);
        Assert.False(published);
    }

    [Fact]
    public async Task StopAsync_WhenTranscriptionFails_PublishesErrorAndMakesFurtherStopSafe()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("unused")
        {
            TranscribeException = new InvalidOperationException("whisper failed")
        };
        var session = CreateSession(captureFactory, streamingService);
        string? error = null;
        session.ErrorOccurred += (_, e) => error = e.Message;

        session.Start("device-1", "tiny.en", "en");
        captureFactory.Runner.PublishChunk(CreatePcm16Chunk(1600, value: 1000));

        await session.StopAsync();
        await session.StopAsync();

        Assert.Equal(LiveSessionState.Error, session.State);
        Assert.Equal("whisper failed", error);
    }

    [Fact]
    public void Start_SetsStateToRunningAndStartsCapture()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("ok");
        var session = CreateSession(captureFactory, streamingService);

        session.Start("device-1", "tiny.en", "en");

        Assert.Equal(LiveSessionState.Running, session.State);
        Assert.True(captureFactory.Runner.Started);
        Assert.Equal("device-1", captureFactory.Runner.StartedDeviceId);
    }

    [Fact]
    public void Start_WhenAlreadyRunning_ThrowsInvalidOperationException()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("ok");
        var session = CreateSession(captureFactory, streamingService);

        session.Start("device-1", "tiny.en", "en");

        var ex = Assert.Throws<InvalidOperationException>(() => session.Start("device-1", "tiny.en", "en"));
        Assert.Contains("already running", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StopAsync_WhenTranscriptionReturnsEmpty_DoesNotAppendDisplayText()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("", "second");
        var session = CreateSession(captureFactory, streamingService);
        var published = new List<string>();
        session.CaptionUpdated += (_, e) => published.Add(e.Text);

        session.Start("device-1", "tiny.en", "en");
        captureFactory.Runner.PublishChunk(CreatePcm16Chunk(1600, value: 1000));
        captureFactory.Runner.PublishChunk(CreatePcm16Chunk(1600, value: 2000));

        await session.StopAsync();

        Assert.Equal(LiveSessionState.Idle, session.State);
        Assert.Equal(2, streamingService.TranscribeCount);
        Assert.Equal(["second"], published);
    }

    private static LiveTranscriptionSession CreateSession(
        FakeAudioCaptureFactory captureFactory,
        FakeStreamingTranscriptionService streamingService) =>
        new(
            captureFactory,
            () => streamingService,
            TimeSpan.FromMilliseconds(100),
            maxQueuedChunks: 4);

    private static AudioChunk CreatePcm16Chunk(int samples, short value)
    {
        var bytes = new byte[samples * sizeof(short)];
        for (var i = 0; i < samples; i++)
        {
            var sampleBytes = BitConverter.GetBytes(value);
            bytes[i * sizeof(short)] = sampleBytes[0];
            bytes[(i * sizeof(short)) + 1] = sampleBytes[1];
        }

        return new AudioChunk(bytes, bytes.Length, new WaveFormat(16000, 16, 1), DateTimeOffset.UtcNow);
    }

    private sealed class BlockingFakeStreamingTranscriptionService : IStreamingTranscriptionService
    {
        private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task WaitForTranscriptionEnteredAsync() => _entered.Task;

        public Task InitializeAsync(
            string modelKey,
            string language,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public async Task<string> TranscribeWindowAsync(
            ReadOnlyMemory<float> mono16kSamples,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _entered.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
            return "should-not-reach";
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeStreamingTranscriptionService : IStreamingTranscriptionService
    {
        private readonly Queue<string> _results;

        public FakeStreamingTranscriptionService(params string[] results)
        {
            _results = new Queue<string>(results);
        }

        public int TranscribeCount { get; private set; }

        public Exception? TranscribeException { get; init; }

        public Task InitializeAsync(
            string modelKey,
            string language,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<string> TranscribeWindowAsync(
            ReadOnlyMemory<float> mono16kSamples,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (TranscribeException != null)
                throw TranscribeException;

            TranscribeCount++;
            return Task.FromResult(_results.Count > 0 ? _results.Dequeue() : string.Empty);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
