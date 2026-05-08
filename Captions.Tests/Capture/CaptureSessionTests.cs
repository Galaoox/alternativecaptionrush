using Captions.Audio.Devices;
using Captions.Pipeline.Capture;
using Captions.Tests.TestDoubles;
using Xunit;

namespace Captions.Tests.Capture;

public sealed class CaptureSessionTests
{
    [Fact]
    public void StartCapture_WithValidDevice_StartsRunnerAndSetsCapturingStatus()
    {
        var paths = CreatePaths();
        var deviceLookup = new FakeAudioDeviceLookup
        {
            Devices = [new AudioOutputDevice("device-1", "Speakers", true)]
        };
        var captureFactory = new FakeAudioCaptureFactory();
        var session = CreateSession(paths, deviceLookup, captureFactory);

        session.StartCapture("device-1", Path.GetTempPath());

        Assert.Equal(CaptureSessionState.Capturing, session.State);
        Assert.Equal("Capturing", session.LastStatus);
        Assert.True(captureFactory.Runner.Started);
        Assert.Equal("device-1", captureFactory.Runner.StartedDeviceId);
        Assert.Equal(paths.RawPath, captureFactory.Runner.StartedOutputPath);
    }

    [Fact]
    public void StartCapture_WithMissingDevice_ReturnsToIdleWithoutCreatingRunner()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        var session = CreateSession(
            CreatePaths(),
            new FakeAudioDeviceLookup { Devices = [] },
            captureFactory);

        session.StartCapture("missing", Path.GetTempPath());

        Assert.Equal(CaptureSessionState.Idle, session.State);
        Assert.Equal("Selected device not found.", session.LastStatus);
        Assert.Equal(0, captureFactory.CreateCount);
        Assert.False(captureFactory.Runner.Started);
    }

    [Fact]
    public void StartCapture_WhenRunnerStartFails_DisposesPartialRunnerAndReturnsToIdle()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        captureFactory.Runner.StartException = new InvalidOperationException("capture failed");
        var session = CreateSession(
            CreatePaths(),
            new FakeAudioDeviceLookup
            {
                Devices = [new AudioOutputDevice("device-1", "Speakers", true)]
            },
            captureFactory);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            session.StartCapture("device-1", Path.GetTempPath()));

        Assert.Equal("capture failed", exception.Message);
        Assert.Equal(CaptureSessionState.Idle, session.State);
        Assert.True(captureFactory.Runner.Disposed);
        Assert.Null(session.NormalizedOutputPath);
        Assert.Equal("Error: capture failed", session.LastStatus);
    }

    [Fact]
    public void StartCapture_WhenFactoryCreateFails_ThrowsAndRemainsIdleWithoutPartialRunner()
    {
        var captureFactory = new FakeAudioCaptureFactory();
        captureFactory.CreateException = new InvalidOperationException("factory failed");
        var session = CreateSession(
            CreatePaths(),
            new FakeAudioDeviceLookup
            {
                Devices = [new AudioOutputDevice("device-1", "Speakers", true)]
            },
            captureFactory);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            session.StartCapture("device-1", Path.GetTempPath()));

        Assert.Equal("factory failed", exception.Message);
        Assert.Equal(CaptureSessionState.Idle, session.State);
        Assert.Equal(0, captureFactory.CreateCount);
        Assert.False(captureFactory.Runner.Disposed);
        Assert.Null(session.NormalizedOutputPath);
        Assert.Equal("Error: factory failed", session.LastStatus);
    }

    [Fact]
    public async Task StopCaptureAsync_WhenRawFileExists_ForwardsExpectedPathsToNormalizer()
    {
        var paths = CreatePaths();
        var normalizer = new FakeAudioNormalizer();
        var session = CreateSession(
            paths,
            new FakeAudioDeviceLookup
            {
                Devices = [new AudioOutputDevice("device-1", "Speakers", true)]
            },
            new FakeAudioCaptureFactory(),
            normalizer,
            fileExists: path => path == paths.RawPath);

        session.StartCapture("device-1", Path.GetTempPath());

        await session.StopCaptureAsync();

        Assert.Equal(CaptureSessionState.Idle, session.State);
        Assert.Equal(1, normalizer.NormalizeCount);
        Assert.Equal(paths.RawPath, normalizer.InputPath);
        Assert.Equal(paths.NormalizedPath, normalizer.OutputPath);
        Assert.Equal(paths.NormalizedPath, session.NormalizedOutputPath);
        Assert.Equal($"Stopped. Normalized: {paths.NormalizedPath}", session.LastStatus);
    }

    private static CaptureSession CreateSession(
        CaptureArtifactPaths paths,
        FakeAudioDeviceLookup deviceLookup,
        FakeAudioCaptureFactory captureFactory,
        FakeAudioNormalizer? normalizer = null,
        Func<string, bool>? fileExists = null) =>
        new(
            deviceLookup,
            captureFactory,
            normalizer ?? new FakeAudioNormalizer(),
            new FixedCaptureArtifactPathFactory(paths),
            fileExists ?? (_ => false));

    private static CaptureArtifactPaths CreatePaths()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        return new CaptureArtifactPaths(
            "session-1",
            Path.Combine(root, "capture.raw.wav"),
            Path.Combine(root, "capture.normalized.wav"));
    }
}
