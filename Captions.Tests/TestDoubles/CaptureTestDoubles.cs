using Captions.Audio.Capture;
using Captions.Audio.Devices;
using Captions.Audio.Normalization;
using Captions.Pipeline.Capture;
using NAudio.Wave;

namespace Captions.Tests.TestDoubles;

internal sealed class FakeAudioDeviceLookup : IAudioDeviceLookup
{
    public IReadOnlyList<AudioOutputDevice> Devices { get; set; } = [];

    public IReadOnlyList<AudioOutputDevice> GetActiveOutputDevices() => Devices;
}

internal sealed class FakeAudioCaptureFactory : IAudioCaptureFactory
{
    public FakeAudioCaptureRunner Runner { get; } = new();

    public int CreateCount { get; private set; }

    public Exception? CreateException { get; set; }

    public IAudioCaptureRunner Create()
    {
        if (CreateException != null)
            throw CreateException;

        CreateCount++;
        return Runner;
    }
}

internal sealed class FakeAudioCaptureRunner : IAudioCaptureRunner
{
    public event EventHandler<AudioChunkAvailableEventArgs>? AudioChunkAvailable;

    public event EventHandler<CaptureStoppedEventArgs>? CaptureStopped;

    public bool Started { get; private set; }

    public bool Stopped { get; private set; }

    public bool Disposed { get; private set; }

    public string? StartedDeviceId { get; private set; }

    public string? StartedOutputPath { get; private set; }

    public Exception? StartException { get; set; }

    public void Start(string deviceId, string outputPath)
    {
        if (StartException != null)
            throw StartException;

        Started = true;
        StartedDeviceId = deviceId;
        StartedOutputPath = outputPath;
    }

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        Stopped = true;
        CaptureStopped?.Invoke(this, new CaptureStoppedEventArgs());
        return Task.CompletedTask;
    }

    public void Dispose() => Disposed = true;

    public void PublishChunk(AudioChunk chunk) =>
        AudioChunkAvailable?.Invoke(this, new AudioChunkAvailableEventArgs { Chunk = chunk });
}

internal sealed class FakeAudioNormalizer : IAudioNormalizer
{
    public int NormalizeCount { get; private set; }

    public string? InputPath { get; private set; }

    public string? OutputPath { get; private set; }

    public AudioNormalizationResult Normalize(string inputPath, string outputPath)
    {
        NormalizeCount++;
        InputPath = inputPath;
        OutputPath = outputPath;
        return new AudioNormalizationResult(
            inputPath,
            outputPath,
            new WaveFormat(48000, 16, 2),
            new WaveFormat(16000, 16, 1),
            TimeSpan.FromMilliseconds(1));
    }
}

internal sealed class FixedCaptureArtifactPathFactory : ICaptureArtifactPathFactory
{
    private readonly CaptureArtifactPaths _paths;

    public FixedCaptureArtifactPathFactory(CaptureArtifactPaths paths)
    {
        _paths = paths;
    }

    public CaptureArtifactPaths Create(string outputDirectory) => _paths;
}
