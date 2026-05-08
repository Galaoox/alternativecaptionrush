using System.Diagnostics;
using System.IO;
using Serilog;
using Whisper.net;

namespace Captions.Speech.Transcription;

public sealed class WhisperNetFileTranscriptionService : IFileTranscriptionService
{
    private readonly WhisperModelPathResolver _modelResolver;
    private readonly WhisperRuntimeResolver _runtimeResolver;
    private readonly WhisperModelProvisioner _modelProvisioner;

    public WhisperNetFileTranscriptionService(
        WhisperModelPathResolver modelResolver,
        WhisperRuntimeResolver runtimeResolver,
        WhisperModelProvisioner modelProvisioner)
    {
        _modelResolver = modelResolver;
        _runtimeResolver = runtimeResolver;
        _modelProvisioner = modelProvisioner;
    }

    public async Task<TranscriptionResult> TranscribeAsync(
        TranscriptionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!File.Exists(request.AudioFilePath))
        {
            throw new FileNotFoundException(
                $"Audio file not found: {request.AudioFilePath}",
                request.AudioFilePath);
        }

        await _modelProvisioner.EnsureAvailableAsync(request.ModelKey, cancellationToken)
            .ConfigureAwait(false);

        var modelPath = _modelResolver.Resolve(request.ModelKey);
        var runtime = _runtimeResolver.ResolveAndConfigure();

        Log.Information(
            "Starting transcription. File: {AudioFile}, Model: {Model}, Language: {Language}, Runtime: {Runtime}",
            request.AudioFilePath,
            request.ModelKey,
            request.Language,
            runtime);

        var stopwatch = Stopwatch.StartNew();

        using var factory = WhisperFactory.FromPath(modelPath);
        var builder = factory.CreateBuilder();

        if (!string.Equals(request.Language, "auto", StringComparison.OrdinalIgnoreCase))
        {
            builder.WithLanguage(request.Language);
        }

        using var processor = builder.Build();

        var segments = new List<string>();
        using var fileStream = File.OpenRead(request.AudioFilePath);

        await foreach (var segment in processor.ProcessAsync(fileStream)
            .WithCancellation(cancellationToken)
            .ConfigureAwait(false))
        {
            segments.Add(segment.Text);
        }

        stopwatch.Stop();

        var text = string.Join(" ", segments).Trim();

        Log.Information(
            "Transcription completed in {ElapsedMs} ms. Runtime: {Runtime}. Segments: {SegmentCount}",
            stopwatch.ElapsedMilliseconds,
            runtime,
            segments.Count);

        return new TranscriptionResult(text, runtime, stopwatch.Elapsed);
    }
}
