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

    [Fact]
    public async Task StopAsync_WhenConsecutiveWindowsReturnSameText_DoesNotAppendDuplicateCaption()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("you", "you");
        var session = CreateSession(captureFactory, streamingService);
        var published = new List<string>();
        session.CaptionUpdated += (_, e) => published.Add(e.Text);

        session.Start("device-1", "tiny.en", "en");
        captureFactory.Runner.PublishChunk(CreatePcm16Chunk(1600, value: 1000));
        captureFactory.Runner.PublishChunk(CreatePcm16Chunk(1600, value: 1000));

        await session.StopAsync();

        Assert.Equal(2, streamingService.TranscribeCount);
        Assert.Equal(["you"], published);
    }

    [Fact]
    public async Task StopAsync_WhenDuplicateHasDifferentWhitespaceAndCasing_SuppressesDuplicateCaption()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("Hello world", "  hello   world  ");
        var session = CreateSession(captureFactory, streamingService);
        var published = new List<string>();
        session.CaptionUpdated += (_, e) => published.Add(e.Text);

        session.Start("device-1", "tiny.en", "en");
        PublishSpeechWindows(captureFactory, count: 2);

        await session.StopAsync();

        Assert.Equal(2, streamingService.TranscribeCount);
        Assert.Equal(["Hello world"], published);
    }

    [Fact]
    public async Task StopAsync_WhenCandidateDiffersByPunctuation_DoesNotSuppressAsDuplicate()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("Hello world", "Hello, world");
        var session = CreateSession(captureFactory, streamingService);
        var published = new List<string>();
        session.CaptionUpdated += (_, e) => published.Add(e.Text);

        session.Start("device-1", "tiny.en", "en");
        PublishSpeechWindows(captureFactory, count: 2);

        await session.StopAsync();

        Assert.Equal(["Hello world", "Hello world Hello, world"], published);
    }

    [Fact]
    public async Task StopAsync_WhenCandidateOverlapsActiveCaption_MergesLongestStrictOverlap()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService(
            "we need to ship this",
            "ship this today");
        var session = CreateSession(captureFactory, streamingService);
        var published = new List<string>();
        session.CaptionUpdated += (_, e) => published.Add(e.Text);

        session.Start("device-1", "tiny.en", "en");
        PublishSpeechWindows(captureFactory, count: 2);

        await session.StopAsync();

        Assert.Equal(
            [
                "we need to ship this",
                "we need to ship this today"
            ],
            published);
    }

    [Fact]
    public async Task StopAsync_WhenCandidateRepeatsActiveSuffix_DoesNotDuplicateRepeatedPrefix()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("the quick brown fox", "brown fox jumps");
        var session = CreateSession(captureFactory, streamingService);
        var published = new List<string>();
        session.CaptionUpdated += (_, e) => published.Add(e.Text);

        session.Start("device-1", "tiny.en", "en");
        PublishSpeechWindows(captureFactory, count: 2);

        await session.StopAsync();

        Assert.Equal(["the quick brown fox", "the quick brown fox jumps"], published);
    }

    [Fact]
    public async Task StopAsync_WhenNoStrictOverlap_AppendsConservatively()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("good morning", "team update");
        var session = CreateSession(captureFactory, streamingService);
        var published = new List<string>();
        session.CaptionUpdated += (_, e) => published.Add(e.Text);

        session.Start("device-1", "tiny.en", "en");
        PublishSpeechWindows(captureFactory, count: 2);

        await session.StopAsync();

        Assert.Equal(["good morning", "good morning team update"], published);
    }

    [Fact]
    public async Task StopAsync_WhenCandidateIsFullyConsumedByOverlap_DoesNotAppendSpaceOrDuplicate()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("hello world", "world");
        var session = CreateSession(captureFactory, streamingService);
        var published = new List<string>();
        session.CaptionUpdated += (_, e) => published.Add(e.Text);

        session.Start("device-1", "tiny.en", "en");
        PublishSpeechWindows(captureFactory, count: 2);

        await session.StopAsync();

        Assert.Equal(["hello world"], published);
    }

    [Fact]
    public async Task StopAsync_WhenSilenceStaysBelowThreshold_KeepsActiveCaptionVisible()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("hello there");
        var session = CreateSession(captureFactory, streamingService);
        var published = new List<string>();
        session.CaptionUpdated += (_, e) => published.Add(e.Text);

        session.Start("device-1", "tiny.en", "en");
        PublishSpeechWindows(captureFactory, count: 1);
        PublishSilentWindows(captureFactory, count: 19);

        await session.StopAsync();

        Assert.Equal(["hello there"], published);
    }

    [Fact]
    public async Task StopAsync_WhenSilenceReachesThreshold_PublishesSingleEmptyCaption()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("hello there");
        var session = CreateSession(captureFactory, streamingService);
        var published = new List<string>();
        session.CaptionUpdated += (_, e) => published.Add(e.Text);

        session.Start("device-1", "tiny.en", "en");
        PublishSpeechWindows(captureFactory, count: 1);
        PublishSilentWindows(captureFactory, count: 25);

        await session.StopAsync();

        Assert.Equal(["hello there", string.Empty], published);
    }

    [Fact]
    public async Task StopAsync_WhenSpeechArrivesAfterSilenceClosure_StartsFreshActiveCaption()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("hello there", "new caption");
        var session = CreateSession(captureFactory, streamingService);
        var published = new List<string>();
        session.CaptionUpdated += (_, e) => published.Add(e.Text);

        session.Start("device-1", "tiny.en", "en");
        PublishSpeechWindows(captureFactory, count: 1);
        PublishSilentWindows(captureFactory, count: 20);
        PublishSpeechWindows(captureFactory, count: 1);

        await session.StopAsync();

        Assert.Equal(["hello there", string.Empty, "new caption"], published);
    }

    [Fact]
    public async Task StopAsync_WithSilentWindow_DoesNotTranscribeOrPublishPhantomCaption()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var streamingService = new FakeStreamingTranscriptionService("you");
        var session = CreateSession(captureFactory, streamingService);
        var published = new List<string>();
        session.CaptionUpdated += (_, e) => published.Add(e.Text);

        session.Start("device-1", "tiny.en", "en");
        captureFactory.Runner.PublishChunk(CreatePcm16Chunk(1600, value: 0));

        await session.StopAsync();

        Assert.Equal(0, streamingService.TranscribeCount);
        Assert.Empty(published);
    }

    private static LiveTranscriptionSession CreateSession(
        FakeAudioCaptureFactory captureFactory,
        FakeStreamingTranscriptionService streamingService) =>
        new(
            captureFactory,
            () => streamingService,
            TimeSpan.FromMilliseconds(100),
            maxQueuedChunks: 64);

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

    private static void PublishSpeechWindows(FakeAudioCaptureFactory captureFactory, int count)
    {
        for (var i = 0; i < count; i++)
        {
            captureFactory.Runner.PublishChunk(CreatePcm16Chunk(1600, value: 1000));
        }
    }

    private static void PublishSilentWindows(FakeAudioCaptureFactory captureFactory, int count)
    {
        for (var i = 0; i < count; i++)
        {
            captureFactory.Runner.PublishChunk(CreatePcm16Chunk(1600, value: 0));
        }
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
