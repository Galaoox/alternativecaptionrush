using System.IO;
using Captions.Audio.Capture;
using Captions.Audio.Devices;
using Captions.Audio.Normalization;
using Serilog;

namespace Captions.Pipeline.Capture;

public enum CaptureSessionState
{
    Idle,
    Capturing,
    Stopping,
    Normalizing
}

public sealed record CaptureArtifactPaths(
    string SessionId,
    string RawPath,
    string NormalizedPath);

public interface ICaptureSession
{
    CaptureSessionState State { get; }

    string? LastStatus { get; }

    string? NormalizedOutputPath { get; }

    event EventHandler? StateChanged;

    IReadOnlyList<AudioOutputDevice> GetAvailableDevices();

    void StartCapture(string deviceId, string outputDirectory);

    Task StopCaptureAsync(CancellationToken cancellationToken = default);
}

public interface IAudioDeviceLookup
{
    IReadOnlyList<AudioOutputDevice> GetActiveOutputDevices();
}

    public interface IAudioCaptureRunner : IDisposable
    {
    event EventHandler<AudioChunkAvailableEventArgs>? AudioChunkAvailable;

    event EventHandler<CaptureStoppedEventArgs>? CaptureStopped;

    void Start(string deviceId, string outputPath);

    Task StopAsync(CancellationToken cancellationToken = default);
}

public interface IAudioCaptureFactory
{
    IAudioCaptureRunner Create();
}

public interface IAudioNormalizer
{
    AudioNormalizationResult Normalize(string inputPath, string outputPath);
}

public interface ICaptureArtifactPathFactory
{
    CaptureArtifactPaths Create(string outputDirectory);
}

public sealed class CaptureSession : ICaptureSession, IDisposable
{
    private readonly IAudioDeviceLookup _deviceLookup;
    private readonly IAudioCaptureFactory _captureFactory;
    private readonly IAudioNormalizer _normalizer;
    private readonly ICaptureArtifactPathFactory _artifactPathFactory;
    private readonly Func<string, bool> _fileExists;
    private IAudioCaptureRunner? _capture;
    private int _state = (int)CaptureSessionState.Idle;
    private CaptureArtifactPaths? _currentArtifacts;

    public CaptureSession()
        : this(
            new AudioDeviceLookup(),
            new WasapiLoopbackAudioCaptureFactory(),
            new AudioNormalizerAdapter(),
            new CaptureArtifactPathFactory(),
            File.Exists)
    {
    }

    public CaptureSession(
        IAudioDeviceLookup deviceLookup,
        IAudioCaptureFactory captureFactory,
        IAudioNormalizer normalizer,
        ICaptureArtifactPathFactory artifactPathFactory,
        Func<string, bool> fileExists)
    {
        _deviceLookup = deviceLookup;
        _captureFactory = captureFactory;
        _normalizer = normalizer;
        _artifactPathFactory = artifactPathFactory;
        _fileExists = fileExists;
    }

    public bool IsCapturing => State == CaptureSessionState.Capturing;

    public CaptureSessionState State => (CaptureSessionState)Volatile.Read(ref _state);

    public string? LastStatus { get; private set; }

    public string? NormalizedOutputPath { get; private set; }

    public event EventHandler? StateChanged;

    public IReadOnlyList<AudioOutputDevice> GetAvailableDevices()
    {
        var devices = _deviceLookup.GetActiveOutputDevices();
        Log.Information(
            "Found {DeviceCount} active audio output device(s). Default: {DefaultDevice}",
            devices.Count,
            devices.FirstOrDefault(d => d.IsDefault)?.DisplayName ?? "none");
        return devices;
    }

    public void StartCapture(string deviceId, string outputDirectory)
    {
        if (!TrySetState(CaptureSessionState.Idle, CaptureSessionState.Capturing))
        {
            LastStatus = $"Cannot start while {State.ToString().ToLowerInvariant()}.";
            Log.Warning("StartCapture rejected: session state is {State}.", State);
            return;
        }

        try
        {
            var devices = _deviceLookup.GetActiveOutputDevices();
            var selected = devices.FirstOrDefault(d => d.Id == deviceId);
            if (selected == null)
            {
                LastStatus = "Selected device not found.";
                Log.Warning("StartCapture rejected: device {DeviceId} not found.", deviceId);
                SetState(CaptureSessionState.Idle);
                return;
            }

            var artifacts = _artifactPathFactory.Create(outputDirectory);
            var directory = Path.GetDirectoryName(artifacts.RawPath) ?? outputDirectory;
            Directory.CreateDirectory(directory);

            NormalizedOutputPath = null;
            _currentArtifacts = artifacts;

            _capture = _captureFactory.Create();
            _capture.CaptureStopped += OnCaptureStopped;
            _capture.Start(deviceId, artifacts.RawPath);

            LastStatus = "Capturing";
            Log.Information(
                "Capture started on device '{DeviceName}' (ID: {DeviceId}). Session: {SessionId}, Raw: {RawPath}",
                selected.DisplayName,
                deviceId,
                artifacts.SessionId,
                artifacts.RawPath);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            _capture?.Dispose();
            _capture = null;
            _currentArtifacts = null;
            NormalizedOutputPath = null;
            LastStatus = $"Error: {ex.Message}";
            Log.Error(ex, "Failed to start capture.");
            SetState(CaptureSessionState.Idle);
            throw;
        }
    }

    public void StopCapture()
    {
        StopCaptureAsync().GetAwaiter().GetResult();
    }

    public async Task StopCaptureAsync(CancellationToken cancellationToken = default)
    {
        if (!TrySetState(CaptureSessionState.Capturing, CaptureSessionState.Stopping))
        {
            LastStatus = "Not capturing.";
            Log.Debug("StopCapture ignored: session state is {State}.", State);
            return;
        }

        var artifacts = _currentArtifacts;
        NormalizedOutputPath = null;

        try
        {
            var capture = _capture;
            _capture = null;

            if (capture != null)
            {
                capture.CaptureStopped -= OnCaptureStopped;
                await capture.StopAsync(cancellationToken).ConfigureAwait(false);
                capture.Dispose();
            }

            LastStatus = "Stopped";
            Log.Information("Capture stopped.");

            if (artifacts != null && _fileExists(artifacts.RawPath))
            {
                SetState(CaptureSessionState.Normalizing);
                Log.Information(
                    "Starting normalization. Session: {SessionId}, Raw: {RawPath}, Normalized: {NormalizedPath}",
                    artifacts.SessionId,
                    artifacts.RawPath,
                    artifacts.NormalizedPath);

                try
                {
                    var result = _normalizer.Normalize(artifacts.RawPath, artifacts.NormalizedPath);

                    NormalizedOutputPath = result.OutputPath;
                    LastStatus = $"Stopped. Normalized: {result.OutputPath}";
                    Log.Information("Normalization succeeded. Output: {OutputPath}", result.OutputPath);
                }
                catch (Exception normEx)
                {
                    NormalizedOutputPath = null;
                    LastStatus = $"Stopped. Normalization error: {normEx.Message}";
                    Log.Error(normEx, "Normalization failed for raw file {RawPath}. Raw file preserved.", artifacts.RawPath);
                }
            }
            else
            {
                NormalizedOutputPath = null;
                Log.Warning("Raw output file not found; skipping normalization. Path: {RawPath}", artifacts?.RawPath);
            }
        }
        catch (Exception ex)
        {
            NormalizedOutputPath = null;
            LastStatus = $"Error stopping: {ex.Message}";
            Log.Error(ex, "Failed to stop capture.");
            throw;
        }
        finally
        {
            _currentArtifacts = null;
            SetState(CaptureSessionState.Idle);
        }
    }

    private bool TrySetState(CaptureSessionState expected, CaptureSessionState next)
    {
        var updated = Interlocked.CompareExchange(ref _state, (int)next, (int)expected) == (int)expected;
        if (updated)
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        return updated;
    }

    private void SetState(CaptureSessionState state)
    {
        Interlocked.Exchange(ref _state, (int)state);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnCaptureStopped(object? sender, CaptureStoppedEventArgs e)
    {
        if (e.Error != null)
        {
            LastStatus = $"Capture error: {e.Error.Message}";
            Log.Error(e.Error, "Capture stopped with error.");
        }

        TrySetState(CaptureSessionState.Capturing, CaptureSessionState.Idle);
    }

    public void Dispose()
    {
        if (IsCapturing)
        {
            Log.Information("Application exiting; finalizing active capture.");
        }

        StopCaptureAsync().GetAwaiter().GetResult();
    }

    private sealed class AudioDeviceLookup : IAudioDeviceLookup
    {
        private readonly AudioDeviceService _deviceService = new();

        public IReadOnlyList<AudioOutputDevice> GetActiveOutputDevices() =>
            _deviceService.GetActiveOutputDevices();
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

    private sealed class AudioNormalizerAdapter : IAudioNormalizer
    {
        private readonly AudioNormalizer _normalizer = new();

        public AudioNormalizationResult Normalize(string inputPath, string outputPath) =>
            _normalizer.Normalize(inputPath, outputPath);
    }

    private sealed class CaptureArtifactPathFactory : ICaptureArtifactPathFactory
    {
        public CaptureArtifactPaths Create(string outputDirectory)
        {
            var sessionId = $"{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}";
            var rawPath = Path.Combine(outputDirectory, $"capture-{sessionId}.raw.wav");
            var normalizedPath = Path.Combine(outputDirectory, $"capture-{sessionId}.normalized.wav");
            return new CaptureArtifactPaths(sessionId, rawPath, normalizedPath);
        }
    }
}
