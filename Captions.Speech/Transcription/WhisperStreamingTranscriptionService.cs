using System.Diagnostics;
using Serilog;
using Whisper.net;

namespace Captions.Speech.Transcription;

public sealed class WhisperStreamingTranscriptionService : IStreamingTranscriptionService
{
    private readonly WhisperModelPathResolver _modelResolver;
    private readonly WhisperRuntimeResolver _runtimeResolver;
    private readonly WhisperModelProvisioner _modelProvisioner;
    private WhisperFactory? _factory;
    private WhisperProcessor? _processor;
    private string? _runtime;

    public WhisperStreamingTranscriptionService(
        WhisperModelPathResolver modelResolver,
        WhisperRuntimeResolver runtimeResolver,
        WhisperModelProvisioner modelProvisioner)
    {
        _modelResolver = modelResolver;
        _runtimeResolver = runtimeResolver;
        _modelProvisioner = modelProvisioner;
    }

    public async Task InitializeAsync(
        string modelKey,
        string language,
        CancellationToken cancellationToken = default)
    {
        if (_processor != null)
            return;

        await _modelProvisioner.EnsureAvailableAsync(modelKey, cancellationToken)
            .ConfigureAwait(false);

        var modelPath = _modelResolver.Resolve(modelKey);
        _runtime = _runtimeResolver.ResolveAndConfigure();

        _factory = WhisperFactory.FromPath(modelPath);
        var builder = _factory.CreateBuilder();

        if (!string.Equals(language, "auto", StringComparison.OrdinalIgnoreCase))
        {
            builder.WithLanguage(language);
        }

        _processor = builder.Build();
        Log.Information(
            "Live transcription initialized. Model: {Model}, Language: {Language}, Runtime: {Runtime}",
            modelKey,
            language,
            _runtime);
    }

    public async Task<string> TranscribeWindowAsync(
        ReadOnlyMemory<float> mono16kSamples,
        CancellationToken cancellationToken = default)
    {
        var processor = _processor ?? throw new InvalidOperationException("Streaming transcription service is not initialized.");
        var segments = new List<string>();
        var stopwatch = Stopwatch.StartNew();

        await foreach (var segment in processor.ProcessAsync(mono16kSamples, cancellationToken)
            .WithCancellation(cancellationToken)
            .ConfigureAwait(false))
        {
            segments.Add(segment.Text);
        }

        stopwatch.Stop();
        var text = string.Join(" ", segments).Trim();

        Log.Information(
            "Live transcription window completed in {ElapsedMs} ms. Runtime: {Runtime}. Segments: {SegmentCount}",
            stopwatch.ElapsedMilliseconds,
            _runtime ?? "unknown",
            segments.Count);

        return text;
    }

    public async ValueTask DisposeAsync()
    {
        _processor?.Dispose();
        _factory?.Dispose();
        await ValueTask.CompletedTask;
    }
}
